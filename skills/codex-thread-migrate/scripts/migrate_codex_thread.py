#!/usr/bin/env python3
"""
Codex -> Antigravity Thread Migration & Continuation Extractor

Given a Codex thread ID or `codex://threads/<id>` URL, locates all local Codex
state for that thread (SQLite metadata, active + archived `.jsonl` and
`.jsonl.zst` rollouts, memories, goals, queued items, attachments, child
threads, and visualizations), audits for any storage outside the target
workspace repository, checks Codex-to-Antigravity plugin parity, and emits:
  1. A concise Continuation Digest on stdout for immediate context loading.
  2. An optional complete Markdown transcript (`--export-md <path>`).

Zero third-party Python packages required (uses Git's `libzstd.dll` via ctypes
for `.jsonl.zst` decompression when `zstandard` is not installed).
"""

from __future__ import annotations

import argparse
import ctypes
import datetime as dt
import glob
import json
import os
import pathlib
import re
import shutil
import sqlite3
import subprocess
import sys
from typing import Any

USER_HOME = pathlib.Path(os.environ.get("USERPROFILE") or os.path.expanduser("~"))
CODEX_DIR = USER_HOME / ".codex"
GEMINI_PLUGINS_DIR = USER_HOME / ".gemini" / "config" / "plugins"

UUID_RE = re.compile(
    r"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"
)
CODEX_LINK_RE = re.compile(r"codex://threads/([0-9a-fA-F-]{36})")
WIN_PATH_RE = re.compile(r"(?<![A-Za-z0-9_])[A-Za-z]:(?:\\\\|/)[^\s\"'<>|`\r\n\]]+")
URL_RE = re.compile(r"https?://[^\s\"'<>)\]`]+")
CODEX_PLUGIN_RE = re.compile(
    r"\.codex[\\/]plugins[\\/]cache[\\/][^\\/]+[\\/][^\\/]+[\\/][^\\/]+[\\/]skills[\\/]([a-zA-Z0-9_-]+)",
    re.I,
)

# Map Codex plugin/skill names to Antigravity plugin folder hints
CODEX_TO_AGY_PLUGIN_MAP = {
    "google-sheets": ("gsheets", "antigravity-plugins-official/plugin/gsheets"),
    "google-drive": ("gdrive", "antigravity-plugins-official/plugin/gdrive"),
    "google-docs": ("gdocs", "antigravity-plugins-official/plugin/gdocs"),
    "gmail": ("gmail", None),
    "google-calendar": ("gcalendar", None),
}

BOILERPLATE_PREFIXES = (
    "<environment_context>",
    "# AGENTS.md",
    "<permissions",
    "<collaboration_mode>",
    "<external_codex_apps_open_page>",
)


def clean_win_path(p: str | None) -> str:
    if not p:
        return ""
    s = p.strip()
    if s.startswith("\\\\?\\"):
        s = s[4:]
    return os.path.normpath(s)


def fmt_ts(ts: int | float | str | None) -> str:
    if not ts:
        return "unknown"
    if isinstance(ts, str):
        return ts[:19].replace("T", " ")
    val = float(ts)
    if val > 1e11:
        val /= 1000.0
    return dt.datetime.fromtimestamp(val).strftime("%Y-%m-%d %H:%M:%S")


def extract_thread_id(raw: str) -> str:
    m = UUID_RE.search(raw or "")
    if not m:
        raise ValueError(f"Could not find a valid thread UUID in: {raw!r}")
    return m.group(0).lower()


def decompress_zst_bytes(path: pathlib.Path) -> bytes:
    """Decompress a .zst file using zstandard, zstd CLI, or Git's libzstd.dll."""
    try:
        import zstandard as zstd_mod  # type: ignore

        with path.open("rb") as f:
            return zstd_mod.ZstdDecompressor().stream_reader(f).read()
    except ImportError:
        pass

    zstd_cli = shutil.which("zstd")
    if zstd_cli:
        res = subprocess.run(
            [zstd_cli, "-dc", str(path)], capture_output=True, check=True
        )
        return res.stdout

    dll_candidates = [
        r"C:\Program Files\Git\mingw64\bin\libzstd.dll",
        r"C:\Program Files (x86)\Git\mingw64\bin\libzstd.dll",
    ]
    dll_path = next((p for p in dll_candidates if os.path.isfile(p)), None)
    if not dll_path:
        raise RuntimeError(
            f"Cannot decompress {path.name}: install 'zstandard' or 'zstd', or ensure Git libzstd.dll exists."
        )

    lib = ctypes.CDLL(dll_path)

    class ZSTDInBuffer(ctypes.Structure):
        _fields_ = [
            ("src", ctypes.c_void_p),
            ("size", ctypes.c_size_t),
            ("pos", ctypes.c_size_t),
        ]

    class ZSTDOutBuffer(ctypes.Structure):
        _fields_ = [
            ("dst", ctypes.c_void_p),
            ("size", ctypes.c_size_t),
            ("pos", ctypes.c_size_t),
        ]

    lib.ZSTD_createDStream.restype = ctypes.c_void_p
    lib.ZSTD_freeDStream.argtypes = [ctypes.c_void_p]
    lib.ZSTD_initDStream.argtypes = [ctypes.c_void_p]
    lib.ZSTD_initDStream.restype = ctypes.c_size_t
    lib.ZSTD_decompressStream.argtypes = [
        ctypes.c_void_p,
        ctypes.POINTER(ZSTDOutBuffer),
        ctypes.POINTER(ZSTDInBuffer),
    ]
    lib.ZSTD_decompressStream.restype = ctypes.c_size_t
    lib.ZSTD_isError.argtypes = [ctypes.c_size_t]
    lib.ZSTD_isError.restype = ctypes.c_uint

    raw = path.read_bytes()
    dstream = lib.ZSTD_createDStream()
    try:
        lib.ZSTD_initDStream(dstream)
        in_arr = ctypes.create_string_buffer(raw, len(raw))
        in_buf = ZSTDInBuffer(ctypes.addressof(in_arr), len(raw), 0)
        out_chunk = ctypes.create_string_buffer(1024 * 1024)
        chunks: list[bytes] = []
        while in_buf.pos < in_buf.size:
            out_buf = ZSTDOutBuffer(ctypes.addressof(out_chunk), len(out_chunk), 0)
            ret = lib.ZSTD_decompressStream(
                dstream, ctypes.byref(out_buf), ctypes.byref(in_buf)
            )
            if lib.ZSTD_isError(ret):
                raise RuntimeError(f"libzstd error code {ret} reading {path.name}")
            if out_buf.pos > 0:
                chunks.append(out_chunk.raw[: out_buf.pos])
        return b"".join(chunks)
    finally:
        lib.ZSTD_freeDStream(dstream)


def query_sqlite_ro(db_path: pathlib.Path, sql: str, params: tuple[Any, ...]) -> list[dict[str, Any]]:
    if not db_path.exists():
        return []
    try:
        con = sqlite3.connect(f"file:{db_path}?mode=ro", uri=True)
        cur = con.cursor()
        rows = cur.execute(sql, params).fetchall()
        cols = [d[0] for d in cur.description] if cur.description else []
        con.close()
        return [dict(zip(cols, r)) for r in rows]
    except Exception:
        return []


def find_rollout_files(tid: str, primary_rollout: str) -> list[pathlib.Path]:
    found: dict[str, pathlib.Path] = {}
    for sub in ("sessions", "archived_sessions"):
        base = CODEX_DIR / sub
        if not base.exists():
            continue
        for p in base.rglob(f"*{tid}*"):
            if p.is_file() and (p.name.endswith(".jsonl") or p.name.endswith(".jsonl.zst")):
                found[str(p.resolve()).lower()] = p
    if primary_rollout:
        pr = pathlib.Path(primary_rollout)
        for cand in (pr, pr.with_suffix(pr.suffix + ".zst")):
            if cand.is_file():
                found[str(cand.resolve()).lower()] = cand
    return sorted(found.values(), key=lambda p: p.name)


def find_visualizations(tid: str) -> list[pathlib.Path]:
    vbase = CODEX_DIR / "visualizations"
    if not vbase.exists():
        return []
    out: list[pathlib.Path] = []
    for p in vbase.rglob(f"*{tid}*"):
        if p.is_dir():
            for child in p.rglob("*"):
                if child.is_file():
                    out.append(child)
        elif p.is_file():
            out.append(p)
    return sorted(set(out))


def format_question_reply(text: str) -> str:
    """Make Codex <send_user_message_question_reply> blocks human-readable."""
    if not text.startswith("<send_user_message_question_reply>"):
        return text
    body = text[len("<send_user_message_question_reply>") :].strip()
    try:
        items = json.loads(body)
        if isinstance(items, list):
            parts = []
            for it in items:
                q = (it.get("question") or "").strip()
                ans = it.get("answer") or it.get("selectedOptions") or it.get("freeformText") or it
                parts.append(f"[Q&A Reply] Q: {q[:140]} -> A: {ans}")
            return "\n".join(parts)
    except Exception:
        pass
    return text


def classify_external_path(raw_path: str, repo_root_low: str) -> str | None:
    norm = re.sub(r"\\+", r"\\", raw_path.replace("/", "\\")).rstrip("\\.,;:")
    low = norm.lower()
    if len(norm) < 5 or not re.match(r"^[a-z]:\\", low):
        return None
    if low in ("c:\\program", "c:\\users"):
        return None
    if repo_root_low and (low == repo_root_low or low.startswith(repo_root_low + "\\")):
        return None
    # Skip standard OS/runtime/cache binaries, escaped newlines, & visualizations (audited separately)
    if "\\n" in raw_path[:6] or norm.endswith("\\n") or norm.endswith("\\r"):
        return None
    home_low = str(USER_HOME).lower()
    skip_prefixes = (
        "c:\\windows\\",
        "c:\\program files\\",
        "c:\\program files (x86)\\",
        "c:\\programdata\\",
        home_low + "\\.cache\\codex-runtimes\\",
        home_low + "\\appdata\\local\\programs\\",
        home_low + "\\.codex\\plugins\\cache\\",
        home_low + "\\.codex\\visualizations\\",
        home_low + "\\.codex\\skills\\",
    )
    if any(low.startswith(sp) for sp in skip_prefixes) or low == home_low + "\\.codex\\visualizations":
        return None
    return norm


def parse_rollout_lines(
    lines: list[str], repo_root: str
) -> dict[str, Any]:
    repo_root_low = clean_win_path(repo_root).lower() if repo_root else ""
    messages: list[dict[str, str]] = []
    files_modified: set[str] = set()
    external_paths: set[str] = set()
    codex_plugins_used: set[str] = set()
    linked_threads: set[str] = set()
    external_urls: set[str] = set()

    for line in lines:
        if not line.strip():
            continue
        try:
            obj = json.loads(line)
        except Exception:
            continue

        t = obj.get("type")
        ts = fmt_ts(obj.get("timestamp"))
        p = obj.get("payload")
        if not isinstance(p, dict):
            continue
        pt = p.get("type")
        role = p.get("role")

        if t == "response_item" and pt == "message" and role in ("user", "assistant"):
            content = p.get("content") or []
            texts = [
                c.get("text", "")
                for c in content
                if isinstance(c, dict) and isinstance(c.get("text"), str)
            ]
            full = "\n".join(texts).strip()
            if not full:
                continue
            if role == "user" and any(full.startswith(pref) for pref in BOILERPLATE_PREFIXES):
                continue
            if role == "user":
                full = format_question_reply(full)
            for lt in CODEX_LINK_RE.findall(full):
                linked_threads.add(lt.lower())
            for u in URL_RE.findall(full):
                if "docs.google.com" in u or "drive.google.com" in u or "github.com" in u:
                    external_urls.add(u.rstrip(").,;"))
            messages.append({"ts": ts, "role": role, "text": full})

        elif t == "response_item" and pt in ("custom_tool_call", "function_call"):
            name = p.get("name", "")
            raw = json.dumps(p)
            if name == "apply_patch":
                inp = p.get("input") or ""
                for m in re.findall(r"\*\*\* (?:Add|Update|Delete) File: (.+)", inp):
                    files_modified.add(m.strip())
            raw_norm = re.sub(r"\\+", r"\\", raw)
            for pm in CODEX_PLUGIN_RE.findall(raw_norm):
                codex_plugins_used.add(pm.lower())
            for wp in WIN_PATH_RE.findall(raw_norm):
                ext = classify_external_path(wp, repo_root_low)
                if ext:
                    external_paths.add(ext)

    return {
        "messages": messages,
        "files_modified": sorted(files_modified),
        "external_paths": sorted(external_paths),
        "codex_plugins_used": sorted(codex_plugins_used),
        "linked_threads": sorted(linked_threads),
        "external_urls": sorted(external_urls),
    }


def load_sqlite_history_fallback(tid: str) -> list[dict[str, str]]:
    rows = query_sqlite_ro(
        CODEX_DIR / "thread_history_1.sqlite",
        """
        SELECT item_type, item_json, created_at_ms
        FROM thread_items
        WHERE thread_id = ? AND item_type IN ('userMessage', 'agentMessage')
        ORDER BY rollout_ordinal ASC
        """,
        (tid,),
    )
    out: list[dict[str, str]] = []
    for r in rows:
        try:
            j = json.loads(r["item_json"])
        except Exception:
            continue
        if r["item_type"] == "userMessage":
            parts = [
                c.get("text", "").strip()
                for c in (j.get("content") or [])
                if isinstance(c, dict) and c.get("text")
            ]
            txt = "\n\n".join(p for p in parts if p)
            if txt:
                out.append({"ts": fmt_ts(r["created_at_ms"]), "role": "user", "text": txt})
        elif r["item_type"] == "agentMessage":
            txt = (j.get("text") or "").strip()
            if txt:
                out.append({"ts": fmt_ts(r["created_at_ms"]), "role": "assistant", "text": txt})
    return out


def check_plugin_parity(codex_skills: list[str]) -> list[str]:
    installed = set()
    if GEMINI_PLUGINS_DIR.exists():
        installed = {p.name.lower() for p in GEMINI_PLUGINS_DIR.iterdir() if p.is_dir()}
    notes: list[str] = []
    for sk in codex_skills:
        if sk in CODEX_TO_AGY_PLUGIN_MAP:
            agy_name, catalog_id = CODEX_TO_AGY_PLUGIN_MAP[sk]
            if agy_name not in installed:
                hint = f" (marketplace: `{catalog_id}`)" if catalog_id else ""
                notes.append(f"Codex used `{sk}`, but Antigravity plugin `{agy_name}` is not installed{hint}.")
    return notes


def build_transcript_markdown(meta: dict[str, Any], audit: dict[str, Any], messages: list[dict[str, str]]) -> str:
    lines: list[str] = []
    title = meta.get("name") or meta.get("title") or meta.get("id")
    lines.append(f"# Codex Thread Transcript: {title}")
    lines.append("")
    lines.append("| Field | Value |")
    lines.append("| :--- | :--- |")
    lines.append(f"| **Thread ID** | `{meta['id']}` |")
    if meta.get("name"):
        lines.append(f"| **Codex Name** | {meta['name']} |")
    if meta.get("title"):
        lines.append(f"| **Original Title** | {meta['title'].splitlines()[0][:140]} |")
    lines.append(f"| **Workspace (`cwd`)** | `{meta.get('cwd') or 'unknown'}` |")
    if meta.get("git_branch"):
        lines.append(f"| **Git Branch** | `{meta['git_branch']}` |")
    lines.append(f"| **Status** | {'Archived' if meta.get('archived') else 'Active'} |")
    lines.append(f"| **Created** | {fmt_ts(meta.get('created_at'))} |")
    lines.append(f"| **Last Updated** | {fmt_ts(meta.get('updated_at'))} |")
    lines.append(f"| **Messages Extracted** | {len(messages)} |")
    lines.append("")

    lines.append("## External Storage & Migration Audit")
    lines.append("")
    lines.append(f"- **Codex Memories (`stage1_outputs`):** {len(audit['memories'])}")
    lines.append(f"- **Codex Goals (`thread_goals`):** {len(audit['goals'])}")
    lines.append(f"- **Codex Queued Items:** {len(audit['queued_items'])}")
    lines.append(f"- **Codex Attachments:** {len(audit['attachments'])}")
    lines.append(f"- **Child / Spawned Threads:** {len(audit['spawn_edges'])}")
    lines.append(f"- **Codex Visualizations:** {len(audit['visualizations'])}")
    for v in audit["visualizations"]:
        lines.append(f"  - `{v}`")
    if audit["external_paths"]:
        lines.append("- **Other External Paths Referenced in Tool Calls:**")
        for ep in audit["external_paths"]:
            lines.append(f"  - `{ep}`")
    if audit["linked_threads"]:
        lines.append("- **Linked Codex Threads:** " + ", ".join(f"`codex://threads/{t}`" for t in audit["linked_threads"]))
    if audit["external_urls"]:
        lines.append("- **External URLs Referenced:**")
        for u in audit["external_urls"]:
            lines.append(f"  - {u}")
    if audit["plugin_parity_notes"]:
        lines.append("- **Plugin Parity Notes:**")
        for n in audit["plugin_parity_notes"]:
            lines.append(f"  - {n}")
    lines.append("")
    lines.append("---")
    lines.append("")
    lines.append("## Full Conversation Transcript")
    lines.append("")

    for idx, m in enumerate(messages, 1):
        speaker = "User" if m["role"] == "user" else "Codex"
        lines.append(f"### {idx}. {speaker} ({m['ts']})")
        lines.append("")
        lines.append(m["text"])
        lines.append("")

    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description="Find and migrate a Codex thread into Antigravity.")
    parser.add_argument("thread", help="Codex thread UUID or codex://threads/<uuid> link")
    parser.add_argument("--export-md", help="Optional path to write the full Markdown transcript")
    parser.add_argument("--recent", type=int, default=6, help="Number of recent messages to print verbatim in digest")
    args = parser.parse_args()

    tid = extract_thread_id(args.thread)

    # 1. Load metadata from state_5.sqlite
    meta_rows = query_sqlite_ro(
        CODEX_DIR / "state_5.sqlite",
        """
        SELECT id, name, title, cwd, git_branch, git_sha, created_at, updated_at,
               recency_at, archived, is_pinned, model, tokens_used, rollout_path,
               attached_thread_parent_id
        FROM threads WHERE id = ?
        """,
        (tid,),
    )
    meta = meta_rows[0] if meta_rows else {"id": tid}
    meta["cwd"] = clean_win_path(meta.get("cwd"))
    meta["rollout_path"] = clean_win_path(meta.get("rollout_path"))

    # 2. Load external Codex DB state for this thread
    memories = query_sqlite_ro(
        CODEX_DIR / "memories_1.sqlite",
        "SELECT * FROM stage1_outputs WHERE thread_id = ?",
        (tid,),
    )
    goals = query_sqlite_ro(
        CODEX_DIR / "goals_1.sqlite",
        "SELECT * FROM thread_goals WHERE thread_id = ?",
        (tid,),
    )
    queued_items = query_sqlite_ro(
        CODEX_DIR / "queue_1.sqlite",
        "SELECT * FROM queued_items WHERE thread_id = ?",
        (tid,),
    )
    attachments = query_sqlite_ro(
        CODEX_DIR / "state_5.sqlite",
        "SELECT * FROM thread_attachments WHERE thread_id = ?",
        (tid,),
    )
    spawn_edges = query_sqlite_ro(
        CODEX_DIR / "state_5.sqlite",
        "SELECT * FROM thread_spawn_edges WHERE parent_thread_id = ? OR child_thread_id = ?",
        (tid, tid),
    )

    # 3. Find and parse all rollout files (chronological)
    rollouts = find_rollout_files(tid, meta.get("rollout_path", ""))
    visualizations = find_visualizations(tid)

    all_messages: list[dict[str, str]] = []
    files_modified: set[str] = set()
    external_paths: set[str] = set()
    codex_plugins_used: set[str] = set()
    linked_threads: set[str] = set()
    external_urls: set[str] = set()
    parse_warnings: list[str] = []

    for rp in rollouts:
        try:
            if rp.name.endswith(".zst"):
                raw_text = decompress_zst_bytes(rp).decode("utf-8", errors="replace")
                lines = raw_text.splitlines()
            else:
                lines = rp.read_text(encoding="utf-8", errors="replace").splitlines()
            parsed = parse_rollout_lines(lines, meta.get("cwd", ""))
            all_messages.extend(parsed["messages"])
            files_modified.update(parsed["files_modified"])
            external_paths.update(parsed["external_paths"])
            codex_plugins_used.update(parsed["codex_plugins_used"])
            linked_threads.update(parsed["linked_threads"])
            external_urls.update(parsed["external_urls"])
        except Exception as exc:
            parse_warnings.append(f"Failed to parse {rp.name}: {exc}")

    # Deduplicate consecutive identical messages (can happen across rollout forks)
    deduped_messages: list[dict[str, str]] = []
    for m in all_messages:
        if deduped_messages and deduped_messages[-1]["role"] == m["role"] and deduped_messages[-1]["text"] == m["text"]:
            continue
        deduped_messages.append(m)

    # Fallback to thread_history_1.sqlite if rollouts produced no messages
    if not deduped_messages:
        deduped_messages = load_sqlite_history_fallback(tid)

    linked_threads.discard(tid)
    plugin_parity_notes = check_plugin_parity(sorted(codex_plugins_used))

    audit = {
        "rollouts": [str(p) for p in rollouts],
        "memories": memories,
        "goals": goals,
        "queued_items": queued_items,
        "attachments": attachments,
        "spawn_edges": spawn_edges,
        "visualizations": [str(p) for p in visualizations],
        "files_modified": sorted(files_modified),
        "external_paths": sorted(external_paths),
        "codex_plugins_used": sorted(codex_plugins_used),
        "linked_threads": sorted(linked_threads),
        "external_urls": sorted(external_urls),
        "plugin_parity_notes": plugin_parity_notes,
        "parse_warnings": parse_warnings,
    }

    if args.export_md:
        out_path = pathlib.Path(args.export_md)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        md = build_transcript_markdown(meta, audit, deduped_messages)
        out_path.write_text(md, encoding="utf-8")

    # Emit concise Continuation Digest to stdout
    print(f"=== CODEX THREAD CONTINUATION DIGEST ===")
    print(f"Thread ID:    {tid}")
    print(f"Name:         {meta.get('name') or '(unnamed)'}")
    print(f"Title:        {(meta.get('title') or '').splitlines()[0][:140]}")
    print(f"Workspace:    {meta.get('cwd') or '(unknown)'}")
    print(f"Git Branch:   {meta.get('git_branch') or '(unknown)'}")
    print(f"Status:       {'Archived' if meta.get('archived') else 'Active'}")
    print(f"Created:      {fmt_ts(meta.get('created_at'))}")
    print(f"Last Updated: {fmt_ts(meta.get('updated_at'))}")
    print(f"Rollouts:     {len(rollouts)}")
    for rp in rollouts:
        print(f"  - {rp} ({rp.stat().st_size:,} bytes)")
    print(f"Messages:     {len(deduped_messages)} total ({sum(1 for m in deduped_messages if m['role']=='user')} user, {sum(1 for m in deduped_messages if m['role']=='assistant')} assistant)")
    if args.export_md:
        print(f"Exported MD:  {args.export_md}")

    print("\n=== EXTERNAL STORAGE AUDIT (OUTSIDE WORKSPACE) ===")
    print(f"Codex memories:       {len(memories)}")
    print(f"Codex goals:          {len(goals)}")
    print(f"Codex queued items:   {len(queued_items)}")
    print(f"Codex attachments:    {len(attachments)}")
    print(f"Child/parent threads: {len(spawn_edges)}")
    print(f"Codex visualizations: {len(visualizations)}")
    for v in visualizations:
        print(f"  - {v}")
    if audit["external_paths"]:
        print(f"Other external paths ({len(audit['external_paths'])}):")
        for ep in audit["external_paths"][:20]:
            print(f"  - {ep}")
    if memories:
        print("Memory snippets:")
        for mem in memories[:5]:
            print("  -", json.dumps(mem, default=str)[:300])
    if goals:
        print("Goal records:")
        for g in goals[:5]:
            print("  -", json.dumps(g, default=str)[:300])
    if parse_warnings:
        print("Warnings:")
        for w in parse_warnings:
            print(f"  - {w}")

    if linked_threads or external_urls or plugin_parity_notes:
        print("\n=== LINKS & PLUGIN PARITY ===")
        for lt in sorted(linked_threads):
            print(f"Linked thread: codex://threads/{lt}")
        for u in sorted(external_urls):
            print(f"External URL:  {u}")
        for note in plugin_parity_notes:
            print(f"Parity note:   {note}")

    user_msgs = [m for m in deduped_messages if m["role"] == "user"]
    print(f"\n=== USER TURN TIMELINE ({len(user_msgs)} turns) ===")
    for i, m in enumerate(user_msgs, 1):
        preview = " ".join(m["text"].split())[:180]
        print(f"{i:2d}. [{m['ts']}] {preview}")

    print(f"\n=== RECENT MESSAGES (last {args.recent}) ===")
    for m in deduped_messages[-args.recent :]:
        speaker = "USER" if m["role"] == "user" else "CODEX"
        print(f"\n--- [{m['ts']}] {speaker} ---")
        print(m["text"][:2500])

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
