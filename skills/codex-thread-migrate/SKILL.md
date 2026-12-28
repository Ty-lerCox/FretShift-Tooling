---
name: codex-thread-migrate
description: >-
  Locate any local Codex thread by UUID or `codex://threads/<id>` link, audit
  external Codex-only storage (memories, goals, visualizations, attachments,
  worktrees, plugin gaps), export the full transcript, and establish seamless
  continuation inside the current Antigravity conversation. Use whenever the
  user provides a Codex thread ID/URL or asks to migrate, import, or continue
  a Codex thread in Antigravity.
---

# Migrate & Continue a Codex Thread in Antigravity

Use this skill whenever the user hands you a `codex://threads/<id>` link or bare Codex thread UUID and wants to continue that work inside Antigravity without losing history, decisions, or stray files stored outside the workspace repository.

## Procedure

### 1. Extract the Thread & Audit External Storage
Run the bundled extractor script (read-only against `C:\Users\tycox\.codex`), saving the full searchable Markdown transcript into the current conversation's artifact directory (never polluting the workspace repository unless the user asks):

```powershell
python "C:\Users\tycox\.gemini\config\skills\codex-thread-migrate\scripts\migrate_codex_thread.py" "<thread-id-or-url>" --export-md "<artifact-dir>\codex-migration-<short-id>.md" --recent 6
```

The script automatically:
- Reads `state_5.sqlite` for thread metadata (`name`, `title`, `cwd`, `git_branch`, timestamps, archived status).
- Decompresses and merges **all** rollout segments (`.jsonl` and `.jsonl.zst` across `sessions/` and `archived_sessions/`), avoiding stale/truncated `thread_history_1.sqlite` projections.
- Audits Codex-only external storage: `memories_1.sqlite`, `goals_1.sqlite`, `queue_1.sqlite`, `thread_attachments`, `thread_spawn_edges`, `visualizations/`, and non-repo file paths referenced by tool calls.
- Detects linked `codex://threads/<id>` references, key external URLs (Google Sheets/Docs/GitHub), and Codex-to-Antigravity plugin parity gaps.

### 2. Inspect Deeper History If Needed
- The stdout digest includes the complete chronological user-turn timeline plus the most recent messages verbatim.
- If earlier turns contain specific rules, numbers, or decisions needed for the user's follow-up, read the relevant sections of the exported Markdown transcript (`<artifact-dir>\codex-migration-<short-id>.md`).
- If the thread references another `codex://threads/<other-id>` whose context is required right now, run the script on that linked ID too (read-only).

### 3. Verify Workspace & Repo Grounding
- Confirm the active Antigravity workspace matches the Codex thread's `cwd` (and warn if the Codex thread was on a different repo, branch, or `.codex\worktrees\...` directory).
- Check any active repo state files referenced near the end of the thread (e.g., `AGENTS.md`, `plans/`, `sources/`, or recent git commits) so continuation reflects the latest on-disk truth—not stale chat snapshots.

### 4. Report the Handoff & External-Storage Audit
Give the user a concise continuation brief covering:
1. **Identity & Workspace Check:** Thread name, workspace/branch match, and date of the last turn.
2. **External-Storage Audit:** Explicitly state whether any durable data lives outside the workspace repo (Codex memories, goals, attachments, visualizations, worktrees) or confirm that all durable data is already inside the repository. Do **not** copy disposable Codex cache/chart files into the repo unless asked.
3. **Plugin / Tool Parity:** Flag any Codex plugin used in the thread (e.g., Google Sheets) that does not yet have an installed Antigravity equivalent, and suggest the Marketplace card if relevant.
4. **Where Things Left Off:** Key decisions/rules established in the thread and active open items, then immediately continue with the user's next instruction.

### 5. Optional Sidebar Consistency
If the user wants the current Antigravity conversation renamed to match the migrated Codex thread name, use the `conversations` skill to rename the current conversation.
