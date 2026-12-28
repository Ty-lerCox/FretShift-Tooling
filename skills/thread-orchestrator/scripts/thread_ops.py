#!/usr/bin/env python3
"""Antigravity Thread Orchestrator helper CLI.

Standard-library-only wrapper around the documented ConversationService RPCs,
the local `agentapi` CLI, Main's persistent orchestrator ledger, and read-only
transcript/artifact lookup for predecessor threads.
"""

from __future__ import annotations

import argparse
import datetime as dt
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import urllib.error
import urllib.request
from typing import Any

SCRIPT_PATH = str(pathlib.Path(__file__).resolve())
DEFAULT_MODEL = "gemini-pro-orchestrator"


def utc_now_iso() -> str:
    return dt.datetime.now(dt.timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z")


def get_app_data_dir() -> pathlib.Path:
    env_dir = os.environ.get("ANTIGRAVITY_APP_DATA_DIR")
    if env_dir:
        return pathlib.Path(env_dir)
    return pathlib.Path.home() / ".gemini" / "antigravity"


def get_main_id() -> str:
    cid = os.environ.get("ANTIGRAVITY_CONVERSATION_ID", "").strip()
    if not cid:
        raise SystemExit("ANTIGRAVITY_CONVERSATION_ID is not set in the environment.")
    return cid


def get_project_id(override: str | None = None) -> str:
    if override is not None:
        return override
    return os.environ.get("ANTIGRAVITY_PROJECT_ID", "").strip()


def get_ledger_path(override: str | None = None) -> pathlib.Path:
    if override:
        return pathlib.Path(override)
    main_id = os.environ.get("ANTIGRAVITY_CONVERSATION_ID", "").strip()
    if main_id:
        return get_app_data_dir() / "brain" / main_id / "orchestrator_state.json"
    return pathlib.Path.cwd() / "orchestrator_state.json"


def load_ledger(path: pathlib.Path) -> dict[str, Any]:
    if path.exists():
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
            if isinstance(data, dict) and isinstance(data.get("threads"), dict):
                return data
        except Exception:
            pass
    return {
        "main_conversation_id": os.environ.get("ANTIGRAVITY_CONVERSATION_ID", ""),
        "project_id": os.environ.get("ANTIGRAVITY_PROJECT_ID", ""),
        "updated_at": utc_now_iso(),
        "threads": {},
    }


def save_ledger(path: pathlib.Path, data: dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    data["updated_at"] = utc_now_iso()
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")


def call_conversation_service(method: str, payload: dict[str, Any]) -> dict[str, Any]:
    addr = os.environ.get("ANTIGRAVITY_LS_ADDRESS", "").strip()
    csrf = os.environ.get("ANTIGRAVITY_CSRF_TOKEN", "").strip()
    if not addr or not csrf:
        raise SystemExit("ANTIGRAVITY_LS_ADDRESS and ANTIGRAVITY_CSRF_TOKEN must be set.")
    url = f"http://{addr}/product.v1.ConversationService/{method}"
    body = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(
        url,
        data=body,
        headers={
            "Content-Type": "application/json",
            "Connect-Protocol-Version": "1",
            "x-antigravity-csrf-token": csrf,
        },
        method="POST",
    )
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    try:
        with opener.open(req, timeout=20) as resp:
            raw = resp.read().decode("utf-8", errors="replace")
            return json.loads(raw) if raw.strip() else {}
    except urllib.error.HTTPError as exc:
        detail = exc.read().decode("utf-8", errors="replace")
        raise SystemExit(f"ConversationService/{method} HTTP {exc.code}: {detail}") from exc
    except Exception as exc:
        raise SystemExit(f"ConversationService/{method} failed: {exc}") from exc


def run_agentapi(args: list[str]) -> str:
    exe = os.environ.get("ANTIGRAVITY_AGENTAPI_EXE", "").strip()
    if exe and pathlib.Path(exe).exists():
        cmd = [exe, "agentapi", *args]
    else:
        bat = shutil.which("agentapi")
        if not bat:
            raise SystemExit("Neither ANTIGRAVITY_AGENTAPI_EXE nor `agentapi` on PATH was found.")
        cmd = [bat, *args]
    proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if proc.returncode != 0:
        raise SystemExit(
            f"agentapi {' '.join(args[:2])} failed (exit {proc.returncode}):\n"
            f"STDOUT: {proc.stdout.strip()}\nSTDERR: {proc.stderr.strip()}"
        )
    return proc.stdout.strip()


def read_prompt_arg(prompt: str | None, prompt_file: str | None) -> str:
    if prompt_file:
        return pathlib.Path(prompt_file).read_text(encoding="utf-8").strip()
    if prompt:
        return prompt.strip()
    return ""


def build_predecessor_block(predecessors: list[str]) -> str:
    if not predecessors:
        return ""
    brain_root = get_app_data_dir() / "brain"
    lines = [
        "### Predecessor Context (Read-Only, On Demand)",
        "This thread supersedes the prior conversation(s) below. Do NOT wake or mutate archived predecessor threads.",
        "Whenever you need deeper history, exact prior decisions, or artifacts from them, query them read-only:",
    ]
    for cid in predecessors:
        lines.append(f"- Predecessor `{cid}` (artifacts: `{brain_root / cid}`):")
        lines.append(f'  - Digest: `python "{SCRIPT_PATH}" digest {cid} --last 10`')
        lines.append(f'  - Search: `python "{SCRIPT_PATH}" search {cid} --query "<keyword>"`')
        lines.append(
            f"  - Deep read: spawn a read-only `research` subagent on "
            f"`{brain_root / cid / '.system_generated' / 'logs' / 'transcript.jsonl'}`"
        )
    return "\n".join(lines)


def build_callback_block(main_id: str, workstream: str, title: str) -> str:
    short_title = title[:60]
    return f"""### Mandatory Callback to Main
When you complete this request, reach a ready/waiting state, hit a blocker, or need user input/approval, immediately notify the Main Thread (`{main_id}`) by running `thread_ops.py report` (which bypasses Windows `.bat` newline truncation):

```powershell
python "{SCRIPT_PATH}" report `
  --to "{main_id}" `
  --status DONE `
  --workstream "{workstream}" `
  --title "{short_title}" `
  --summary "<concise summary of results>" `
  --artifacts "<paths, commit hashes, or None>" `
  --action "<exact question for the user, or None>" `
  --archive-ready no
```
Valid `--status` values: `DONE`, `READY`, `NEEDS_USER_INPUT`, `BLOCKED`, `PROGRESS`.
(You may also pass `--body-file <path>` for longer structured reports, or fall back to `send_message(Recipient="{main_id}", Message="...")` if Python is unavailable.)"""


def build_delegation_prompt(
    mission: str,
    *,
    main_id: str,
    workstream: str,
    title: str,
    boundary: str,
    predecessors: list[str],
    queued_behind: str | None = None,
) -> str:
    sections: list[str] = []
    if queued_behind:
        sections.append(
            f"[QUEUED FOLLOW-UP FROM MAIN THREAD {main_id}]\n"
            f"Do NOT interrupt or interleave with your currently running work.\n"
            f"Finish and verify this active work first: {queued_behind}\n"
            f"Send its completion callback to Main, and ONLY THEN start the request below."
        )
    else:
        sections.append(
            f"[ORCHESTRATED WORKER THREAD]\n"
            f"- Main Thread ID: {main_id}\n"
            f"- Workstream: {workstream}\n"
            f"- Authorization Boundary: {boundary}"
        )

    sections.append(f"### Mission\n{mission}")
    sections.append(
        "### Operating Rules\n"
        "1. You are the dedicated Orchestrator for this workstream. You may use "
        "`invoke_subagent` or `run_workflow` to delegate parallel research, coding, "
        "or verification subtasks.\n"
        "2. Verify live repository/on-disk state before making decisions.\n"
        "3. Strictly honor the Authorization Boundary above. If an action exceeds it "
        "or needs a user choice, stop and send `STATUS: NEEDS_USER_INPUT` or `STATUS: BLOCKED` to Main."
    )
    pred_block = build_predecessor_block(predecessors)
    if pred_block:
        sections.append(pred_block)
    sections.append(build_callback_block(main_id, workstream, title))
    return "\n\n".join(sections)


def inspect_transcript(cid: str, tail_chars: int = 800) -> dict[str, Any]:
    brain_dir = get_app_data_dir() / "brain" / cid
    transcript = brain_dir / ".system_generated" / "logs" / "transcript.jsonl"
    info: dict[str, Any] = {
        "exists": transcript.exists(),
        "step_count": 0,
        "model_used": None,
        "last_step_at": None,
        "last_reply_preview": "",
        "artifacts": [],
    }
    if brain_dir.exists():
        info["artifacts"] = sorted(
            x.name for x in brain_dir.iterdir() if not x.name.startswith(".") and not x.name.endswith(".metadata.json")
        )
    if not transcript.exists():
        return info

    lines = transcript.read_text(encoding="utf-8", errors="replace").splitlines()
    info["step_count"] = len(lines)
    for line in reversed(lines):
        try:
            obj = json.loads(line)
        except Exception:
            continue
        if info["last_step_at"] is None and obj.get("created_at"):
            info["last_step_at"] = obj.get("created_at")
        if info["model_used"] is None and obj.get("model"):
            info["model_used"] = obj.get("model")
        if not info["last_reply_preview"] and obj.get("type") == "PLANNER_RESPONSE":
            txt = (obj.get("content") or obj.get("text") or "").strip()
            if txt:
                info["last_reply_preview"] = txt[:tail_chars]
        if info["last_step_at"] and info["model_used"] and info["last_reply_preview"]:
            break
    return info


def cmd_list(args: argparse.Namespace) -> None:
    project_id = get_project_id(args.project_id)
    payload: dict[str, Any] = {"pageSize": args.page_size, "includeArchived": args.include_archived}
    if project_id:
        payload["projectId"] = project_id
    if args.tags:
        payload["tags"] = [t.strip() for t in args.tags.split(",") if t.strip()]
    resp = call_conversation_service("ListConversations", payload)
    convs = resp.get("conversations", [])
    ledger = load_ledger(get_ledger_path(args.ledger))
    tracked = ledger.get("threads", {})

    rows = []
    for c in convs:
        cid = c.get("id", "")
        ann = c.get("annotations") or {}
        meta = c.get("metadata") or {}
        state = c.get("state") or {}
        tags = list(meta.get("tags") or []) + list(ann.get("tags") or [])
        is_managed = cid in tracked or "orchestrated" in tags
        if args.managed_only and not is_managed:
            continue
        rows.append(
            {
                "id": cid,
                "title": ann.get("title") or "(untitled)",
                "runState": state.get("runState") or "",
                "archived": bool(ann.get("archived")),
                "managed": is_managed,
                "workstream": (tracked.get(cid) or {}).get("workstream", ""),
                "ledger_status": (tracked.get(cid) or {}).get("status", ""),
                "updated": state.get("updateTime") or "",
                "tags": sorted(set(tags)),
            }
        )

    if args.json:
        print(json.dumps({"projectId": project_id, "conversations": rows}, indent=2))
        return

    if not rows:
        print("No matching conversations found.")
        return
    for r in rows:
        arch = " [ARCHIVED]" if r["archived"] else ""
        ws = f" ws={r['workstream']}" if r["workstream"] else ""
        ls = f" ledger={r['ledger_status']}" if r["ledger_status"] else ""
        print(f"- {r['id']} | {r['title']}{arch} | {r['runState']}{ws}{ls} | updated={r['updated']}")


def cmd_create(args: argparse.Namespace) -> None:
    main_id = get_main_id()
    project_id = get_project_id(args.project_id)
    mission = read_prompt_arg(args.prompt, args.prompt_file)
    predecessors = [p.strip() for p in (args.predecessor or []) if p.strip()]
    tags = ["orchestrated", f"main:{main_id}", f"ws:{args.workstream}"]
    if args.tags:
        for t in args.tags.split(","):
            t = t.strip()
            if t and t not in tags:
                tags.append(t)

    payload: dict[str, Any] = {
        "title": args.title,
        "tags": tags,
        "model": args.model,
    }
    if project_id:
        payload["projectId"] = project_id

    if not args.idle:
        if not mission:
            raise SystemExit("Provide --prompt or --prompt-file (or pass --idle to create an empty conversation).")
        final_prompt = (
            mission
            if args.raw_prompt
            else build_delegation_prompt(
                mission,
                main_id=main_id,
                workstream=args.workstream,
                title=args.title,
                boundary=args.boundary,
                predecessors=predecessors,
            )
        )
        payload["prompt"] = [{"text": final_prompt}]

    resp = call_conversation_service("CreateConversation", payload)
    conv = resp.get("conversation") or resp
    cid = conv.get("id", "")
    if not cid:
        raise SystemExit(f"Unexpected CreateConversation response: {json.dumps(resp)}")

    ledger_path = get_ledger_path(args.ledger)
    ledger = load_ledger(ledger_path)
    ledger["threads"][cid] = {
        "id": cid,
        "title": args.title,
        "workstream": args.workstream,
        "project_id": project_id,
        "requested_model": args.model,
        "predecessors": predecessors,
        "status": "IDLE" if args.idle else "RUNNING",
        "created_at": utc_now_iso(),
        "last_dispatched_at": None if args.idle else utc_now_iso(),
        "last_task_summary": mission[:300] if mission else "",
        "last_report": "",
        "archived": False,
    }
    save_ledger(ledger_path, ledger)

    result = {
        "id": cid,
        "title": args.title,
        "workstream": args.workstream,
        "project_id": project_id,
        "requested_model": args.model,
        "status": ledger["threads"][cid]["status"],
        "link": f"[{args.title}](conversation://{cid})",
        "ledger": str(ledger_path),
    }
    print(json.dumps(result, indent=2))


def cmd_dispatch(args: argparse.Namespace) -> None:
    main_id = get_main_id()
    mission = read_prompt_arg(args.prompt, args.prompt_file)
    if not mission:
        raise SystemExit("Provide --prompt or --prompt-file.")

    conv = call_conversation_service("GetConversation", {"conversationId": args.target})
    ann = conv.get("annotations") or {}
    state = conv.get("state") or {}
    title = ann.get("title") or args.title or args.target
    run_state = state.get("runState") or "RUN_STATE_IDLE"
    was_archived = bool(ann.get("archived"))

    if was_archived and not args.no_unarchive:
        call_conversation_service(
            "UpdateConversation",
            {"conversationId": args.target, "annotations": {"archived": False}},
        )

    ledger_path = get_ledger_path(args.ledger)
    ledger = load_ledger(ledger_path)
    entry = ledger["threads"].get(args.target, {})
    workstream = args.workstream or entry.get("workstream") or "general"
    predecessors = [p.strip() for p in (args.predecessor or []) if p.strip()] or entry.get("predecessors") or []

    queued_behind = args.queue_behind
    if run_state == "RUN_STATE_RUNNING" and not queued_behind:
        queued_behind = entry.get("last_task_summary") or "your currently executing task"

    final_msg = (
        mission
        if args.raw_prompt
        else build_delegation_prompt(
            mission,
            main_id=main_id,
            workstream=workstream,
            title=title,
            boundary=args.boundary,
            predecessors=predecessors,
            queued_behind=queued_behind if run_state == "RUN_STATE_RUNNING" else None,
        )
    )

    msg_title = args.msg_title or (f"Queued follow-up: {title}" if run_state == "RUN_STATE_RUNNING" else f"Task from Main: {title}")
    out = run_agentapi(["send-message", f"--title={msg_title}", args.target, final_msg])

    entry.update(
        {
            "id": args.target,
            "title": title,
            "workstream": workstream,
            "project_id": (conv.get("metadata") or {}).get("projectId", get_project_id()),
            "predecessors": predecessors,
            "status": "QUEUED" if run_state == "RUN_STATE_RUNNING" else "RUNNING",
            "last_dispatched_at": utc_now_iso(),
            "last_task_summary": mission[:300],
            "archived": False,
        }
    )
    ledger["threads"][args.target] = entry
    save_ledger(ledger_path, ledger)

    print(
        json.dumps(
            {
                "id": args.target,
                "title": title,
                "previous_run_state": run_state,
                "unarchived": was_archived and not args.no_unarchive,
                "dispatch_mode": "queued" if run_state == "RUN_STATE_RUNNING" else "active",
                "link": f"[{title}](conversation://{args.target})",
                "agentapi_output": out,
            },
            indent=2,
        )
    )


def cmd_status(args: argparse.Namespace) -> None:
    ledger_path = get_ledger_path(args.ledger)
    ledger = load_ledger(ledger_path)
    tracked = ledger.get("threads", {})

    if args.ids:
        target_ids = [i.strip() for i in args.ids.split(",") if i.strip()]
    else:
        target_ids = list(tracked.keys())

    report = []
    for cid in target_ids:
        entry = tracked.get(cid, {})
        try:
            conv = call_conversation_service("GetConversation", {"conversationId": cid})
            ann = conv.get("annotations") or {}
            state = conv.get("state") or {}
            run_state = state.get("runState") or "UNKNOWN"
            archived = bool(ann.get("archived"))
            title = ann.get("title") or entry.get("title") or "(untitled)"
            update_time = state.get("updateTime") or ""
            error = None
        except SystemExit as exc:
            run_state = "ERROR"
            archived = bool(entry.get("archived"))
            title = entry.get("title") or cid
            update_time = ""
            error = str(exc)

        tinfo = inspect_transcript(cid, tail_chars=args.tail_chars)
        ledger_status = entry.get("status", "")
        silent_completion = ledger_status in ("RUNNING", "QUEUED") and run_state == "RUN_STATE_IDLE"

        report.append(
            {
                "id": cid,
                "title": title,
                "workstream": entry.get("workstream", ""),
                "ledger_status": ledger_status,
                "runState": run_state,
                "archived": archived,
                "silent_completion": silent_completion,
                "model_used": tinfo["model_used"],
                "step_count": tinfo["step_count"],
                "last_step_at": tinfo["last_step_at"],
                "updateTime": update_time,
                "last_reply_preview": tinfo["last_reply_preview"] if (args.include_replies or silent_completion) else "",
                "error": error,
                "link": f"[{title}](conversation://{cid})",
            }
        )

    if args.json:
        print(json.dumps({"ledger": str(ledger_path), "threads": report}, indent=2))
        return

    if not report:
        print("No tracked threads in ledger.")
        return
    for r in report:
        flags = []
        if r["archived"]:
            flags.append("ARCHIVED")
        if r["silent_completion"]:
            flags.append("SILENT_COMPLETION")
        flag_str = f" [{' '.join(flags)}]" if flags else ""
        print(
            f"- {r['title']} ({r['id']}){flag_str} | live={r['runState']} ledger={r['ledger_status']} "
            f"| model={r['model_used']} steps={r['step_count']} last={r['last_step_at']}"
        )
        if r["last_reply_preview"]:
            one_line = r["last_reply_preview"].replace("\n", " ")
            print(f"    Last reply: {one_line[:400]}")


def cmd_set_archive(args: argparse.Namespace, archived: bool) -> None:
    ids = [i.strip() for i in args.ids.split(",") if i.strip()]
    ledger_path = get_ledger_path(args.ledger)
    ledger = load_ledger(ledger_path)
    results = []
    for cid in ids:
        conv = call_conversation_service(
            "UpdateConversation",
            {"conversationId": cid, "annotations": {"archived": archived}},
        )
        title = (conv.get("annotations") or {}).get("title") or cid
        if cid in ledger["threads"]:
            ledger["threads"][cid]["archived"] = archived
            if archived:
                ledger["threads"][cid]["status"] = "ARCHIVED"
        results.append({"id": cid, "title": title, "archived": archived, "link": f"[{title}](conversation://{cid})"})
    save_ledger(ledger_path, ledger)
    print(json.dumps({"updated": results}, indent=2))


def cmd_rename(args: argparse.Namespace) -> None:
    conv = call_conversation_service(
        "UpdateConversation",
        {"conversationId": args.id, "annotations": {"title": args.title}},
    )
    ledger_path = get_ledger_path(args.ledger)
    ledger = load_ledger(ledger_path)
    if args.id in ledger["threads"]:
        ledger["threads"][args.id]["title"] = args.title
        save_ledger(ledger_path, ledger)
    print(json.dumps({"id": args.id, "title": (conv.get("annotations") or {}).get("title", args.title)}, indent=2))


def cmd_report(args: argparse.Namespace) -> None:
    worker_id = os.environ.get("ANTIGRAVITY_CONVERSATION_ID", "").strip() or args.thread_id or "(unknown)"
    if args.body_file:
        body = pathlib.Path(args.body_file).read_text(encoding="utf-8").strip()
    else:
        lines = [
            f"STATUS: {args.status}",
            f"THREAD_ID: {worker_id}",
            f"WORKSTREAM: {args.workstream}",
            f"SUMMARY: {args.summary}",
            f"ARTIFACTS_OR_COMMITS: {args.artifacts}",
            f"ACTION_NEEDED: {args.action}",
            f"ARCHIVE_READY: {args.archive_ready}",
        ]
        body = "\n".join(lines)
    msg_title = f"Worker update ({args.status}): {args.title or args.workstream}"
    out = run_agentapi(["send-message", f"--title={msg_title}", args.to, body])
    print(json.dumps({"sent_to": args.to, "status": args.status, "thread_id": worker_id, "output": out}, indent=2))


def cmd_ledger(args: argparse.Namespace) -> None:
    ledger_path = get_ledger_path(args.ledger)
    ledger = load_ledger(ledger_path)
    changed = False
    if args.mark_id:
        entry = ledger["threads"].setdefault(args.mark_id, {"id": args.mark_id})
        if args.status:
            entry["status"] = args.status
        if args.summary is not None:
            entry["last_report"] = args.summary
        entry["last_update_at"] = utc_now_iso()
        changed = True
    if args.remove_id and args.remove_id in ledger["threads"]:
        del ledger["threads"][args.remove_id]
        changed = True
    if changed:
        save_ledger(ledger_path, ledger)
    print(json.dumps(ledger, indent=2))


def load_turns(cid: str, use_full: bool = False) -> list[dict[str, Any]]:
    brain_dir = get_app_data_dir() / "brain" / cid
    fname = "transcript_full.jsonl" if use_full else "transcript.jsonl"
    path = brain_dir / ".system_generated" / "logs" / fname
    if not path.exists() and use_full:
        path = brain_dir / ".system_generated" / "logs" / "transcript.jsonl"
    if not path.exists():
        raise SystemExit(f"Transcript not found: {path}")
    turns = []
    for idx, line in enumerate(path.read_text(encoding="utf-8", errors="replace").splitlines()):
        try:
            obj = json.loads(line)
        except Exception:
            continue
        turns.append((idx, obj))
    return turns


def cmd_digest(args: argparse.Namespace) -> None:
    cid = args.conversation_id
    brain_dir = get_app_data_dir() / "brain" / cid
    print(f"=== Conversation Digest: {cid} ===")
    try:
        conv = call_conversation_service("GetConversation", {"conversationId": cid})
        ann = conv.get("annotations") or {}
        meta = conv.get("metadata") or {}
        state = conv.get("state") or {}
        print(
            f"Title: {ann.get('title') or '(untitled)'} | Project: {meta.get('projectId')} "
            f"| State: {state.get('runState')} | Archived: {bool(ann.get('archived'))} | Updated: {state.get('updateTime')}"
        )
    except SystemExit:
        print("(Metadata RPC unavailable; showing local transcript/artifacts only.)")

    if brain_dir.exists():
        arts = sorted(
            x.name for x in brain_dir.iterdir() if not x.name.startswith(".") and not x.name.endswith(".metadata.json")
        )
        print(f"Brain dir: {brain_dir}")
        print(f"Artifacts: {', '.join(arts) if arts else '(none)'}")

    raw_turns = load_turns(cid, use_full=args.full)
    dialogue = []
    for idx, obj in raw_turns:
        t = obj.get("type")
        txt = (obj.get("content") or obj.get("text") or "").strip()
        if t in ("USER_INPUT", "PLANNER_RESPONSE") and txt:
            dialogue.append((idx, t, obj.get("created_at", ""), txt))

    print(f"Total steps: {len(raw_turns)} | Non-empty user/assistant turns: {len(dialogue)}")
    if not dialogue:
        return

    print("\n--- First User Request ---")
    first_user = next((d for d in dialogue if d[1] == "USER_INPUT"), dialogue[0])
    print(f"[L{first_user[0]} {first_user[2]}]\n{first_user[3][:args.max_chars]}")

    print(f"\n--- Last {args.last} Turns ---")
    for idx, t, ts, txt in dialogue[-args.last :]:
        print(f"\n[L{idx} {t} {ts}]")
        print(txt[: args.max_chars])
        if len(txt) > args.max_chars:
            print(f"... <truncated {len(txt) - args.max_chars} chars>")


def cmd_search(args: argparse.Namespace) -> None:
    cid = args.conversation_id
    raw_turns = load_turns(cid, use_full=args.full)
    flags = 0 if args.case_sensitive else re.IGNORECASE
    pattern = re.compile(args.query, flags)

    hits = []
    for idx, obj in raw_turns:
        t = obj.get("type", "")
        txt = str(obj.get("content") or obj.get("text") or "")
        if not txt:
            continue
        m = pattern.search(txt)
        if m:
            start = max(0, m.start() - 250)
            end = min(len(txt), m.end() + 550)
            hits.append((idx, t, obj.get("created_at", ""), txt[start:end]))

    print(f"Search `{args.query}` in {cid}: {len(hits)} hit(s) (showing up to {args.max_hits})")
    for idx, t, ts, snippet in hits[-args.max_hits :]:
        print(f"\n[L{idx} {t} {ts}]")
        print(snippet.strip())


def build_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(description="Antigravity Thread Orchestrator CLI")
    sub = p.add_subparsers(dest="cmd", required=True)

    p_list = sub.add_parser("list", help="List conversations in the project")
    p_list.add_argument("--project-id", default=None)
    p_list.add_argument("--include-archived", action="store_true")
    p_list.add_argument("--managed-only", action="store_true")
    p_list.add_argument("--tags", default=None)
    p_list.add_argument("--page-size", type=int, default=30)
    p_list.add_argument("--ledger", default=None)
    p_list.add_argument("--json", action="store_true")

    p_create = sub.add_parser("create", help="Create a new worker thread in the current project")
    p_create.add_argument("--title", required=True)
    p_create.add_argument("--workstream", required=True)
    p_create.add_argument("--prompt", default=None)
    p_create.add_argument("--prompt-file", default=None)
    p_create.add_argument("--model", default=DEFAULT_MODEL)
    p_create.add_argument("--boundary", default="Implement requested changes and verify locally; pause before destructive or external production actions.")
    p_create.add_argument("--predecessor", action="append", default=[])
    p_create.add_argument("--tags", default=None)
    p_create.add_argument("--project-id", default=None)
    p_create.add_argument("--idle", action="store_true")
    p_create.add_argument("--raw-prompt", action="store_true")
    p_create.add_argument("--ledger", default=None)

    p_disp = sub.add_parser("dispatch", help="Send a task or follow-up to an existing worker thread")
    p_disp.add_argument("--target", required=True)
    p_disp.add_argument("--prompt", default=None)
    p_disp.add_argument("--prompt-file", default=None)
    p_disp.add_argument("--title", default=None)
    p_disp.add_argument("--msg-title", default=None)
    p_disp.add_argument("--workstream", default=None)
    p_disp.add_argument("--boundary", default="Carry out the requested follow-up within the stated scope and report back to Main.")
    p_disp.add_argument("--predecessor", action="append", default=[])
    p_disp.add_argument("--queue-behind", default=None)
    p_disp.add_argument("--no-unarchive", action="store_true")
    p_disp.add_argument("--raw-prompt", action="store_true")
    p_disp.add_argument("--ledger", default=None)

    p_stat = sub.add_parser("status", help="Inspect live runState and transcript tails of tracked threads")
    p_stat.add_argument("--ids", default=None, help="Comma-separated conversation IDs (defaults to all ledger threads)")
    p_stat.add_argument("--tail-chars", type=int, default=800)
    p_stat.add_argument("--include-replies", action="store_true")
    p_stat.add_argument("--ledger", default=None)
    p_stat.add_argument("--json", action="store_true")

    p_arch = sub.add_parser("archive", help="Archive one or more conversations (non-destructive)")
    p_arch.add_argument("--ids", required=True, help="Comma-separated conversation IDs")
    p_arch.add_argument("--ledger", default=None)

    p_unarch = sub.add_parser("unarchive", help="Unarchive one or more conversations")
    p_unarch.add_argument("--ids", required=True, help="Comma-separated conversation IDs")
    p_unarch.add_argument("--ledger", default=None)

    p_ren = sub.add_parser("rename", help="Rename a conversation")
    p_ren.add_argument("--id", required=True)
    p_ren.add_argument("--title", required=True)
    p_ren.add_argument("--ledger", default=None)

    p_rep = sub.add_parser("report", help="Send a structured worker callback back to Main (newline-safe on Windows)")
    p_rep.add_argument("--to", required=True, help="Main conversation ID")
    p_rep.add_argument("--status", default="DONE", choices=["DONE", "READY", "NEEDS_USER_INPUT", "BLOCKED", "PROGRESS"])
    p_rep.add_argument("--workstream", default="general")
    p_rep.add_argument("--title", default=None)
    p_rep.add_argument("--summary", default="")
    p_rep.add_argument("--artifacts", default="None")
    p_rep.add_argument("--action", default="None")
    p_rep.add_argument("--archive-ready", default="no", choices=["yes", "no"])
    p_rep.add_argument("--body-file", default=None)
    p_rep.add_argument("--thread-id", default=None)

    p_led = sub.add_parser("ledger", help="Inspect or update Main's orchestrator_state.json")
    p_led.add_argument("--mark-id", default=None)
    p_led.add_argument("--status", default=None)
    p_led.add_argument("--summary", default=None)
    p_led.add_argument("--remove-id", default=None)
    p_led.add_argument("--ledger", default=None)

    p_dig = sub.add_parser("digest", help="Read-only digest of a predecessor or target conversation")
    p_dig.add_argument("conversation_id")
    p_dig.add_argument("--last", type=int, default=8)
    p_dig.add_argument("--max-chars", type=int, default=1200)
    p_dig.add_argument("--full", action="store_true")

    p_srch = sub.add_parser("search", help="Read-only regex/keyword search inside a conversation transcript")
    p_srch.add_argument("conversation_id")
    p_srch.add_argument("--query", required=True)
    p_srch.add_argument("--max-hits", type=int, default=12)
    p_srch.add_argument("--case-sensitive", action="store_true")
    p_srch.add_argument("--full", action="store_true")

    return p


def main() -> None:
    parser = build_parser()
    args = parser.parse_args()
    if args.cmd == "list":
        cmd_list(args)
    elif args.cmd == "create":
        cmd_create(args)
    elif args.cmd == "dispatch":
        cmd_dispatch(args)
    elif args.cmd == "status":
        cmd_status(args)
    elif args.cmd == "archive":
        cmd_set_archive(args, archived=True)
    elif args.cmd == "unarchive":
        cmd_set_archive(args, archived=False)
    elif args.cmd == "rename":
        cmd_rename(args)
    elif args.cmd == "report":
        cmd_report(args)
    elif args.cmd == "ledger":
        cmd_ledger(args)
    elif args.cmd == "digest":
        cmd_digest(args)
    elif args.cmd == "search":
        cmd_search(args)


if __name__ == "__main__":
    main()
