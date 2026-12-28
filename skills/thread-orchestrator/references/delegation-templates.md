# Delegation Prompt Templates

`scripts/thread_ops.py` automatically wraps prompts for `create` and `dispatch`
using these patterns. Keep prompts concise, grounded in current on-disk state,
and explicit about boundaries.

## 1. New Worker Thread Envelope (`create`)

```markdown
[ORCHESTRATED WORKER THREAD]
- Main Thread ID: <MAIN_CONVERSATION_ID>
- Workstream: <workstream>
- Authorization Boundary: <e.g., Read-only onboarding & verification | Implement + run tests | Full build + swap>

### Mission
<user request / workstream objective>

### Operating Rules
1. You are the dedicated Orchestrator for this workstream inside this project.
   You may spawn your own subagents (`invoke_subagent`) or workflows
   (`run_workflow`) to parallelize research, implementation, or verification.
2. Verify current repository and file state on disk before acting; do not rely
   solely on prior chat summaries.
3. Respect the Authorization Boundary above. If you hit an ambiguous product
   decision, unexpected repo conflict, or action outside your boundary, STOP
   and report `STATUS: NEEDS_USER_INPUT` or `STATUS: BLOCKED` to Main.

### Predecessor Context (Read-Only, On Demand)
If you need historical decisions, design rationale, or earlier outputs from the
prior thread(s) this workstream supersedes, DO NOT wake or mutate those threads.
Instead inspect them read-only using either:
- `python "C:\Users\tycox\.gemini\config\skills\thread-orchestrator\scripts\thread_ops.py" digest <OLD_ID> --last 10`
- `python "C:\Users\tycox\.gemini\config\skills\thread-orchestrator\scripts\thread_ops.py" search <OLD_ID> --query "<pattern>"`
- Or spawn a read-only `research` subagent pointed at
  `<appDataDir>\brain\<OLD_ID>\.system_generated\logs\transcript.jsonl`
  (and artifacts in `<appDataDir>\brain\<OLD_ID>\`).

### Mandatory Callback to Main
As soon as you finish this task, reach a ready/waiting state, hit a blocker, or
need a user decision, immediately notify the Main Thread using `thread_ops.py report`
(which calls `language_server.exe agentapi send-message` directly, avoiding Windows
`.bat` newline truncation):

```powershell
python "C:\Users\tycox\.gemini\config\skills\thread-orchestrator\scripts\thread_ops.py" report `
  --to "<MAIN_CONVERSATION_ID>" `
  --status DONE `
  --workstream "<workstream>" `
  --title "<short-title>" `
  --summary "<concise summary>" `
  --artifacts "<paths, commit hashes, or None>" `
  --action "<exact question for user, or None>" `
  --archive-ready no
```
(Fallback if Python is unavailable: call `send_message(Recipient="<MAIN_CONVERSATION_ID>", Message="...")` with the same payload.)
```

## 2. Queued Follow-Up Envelope (`dispatch` while `RUN_STATE_RUNNING`)

```markdown
[QUEUED FOLLOW-UP FROM MAIN THREAD <MAIN_CONVERSATION_ID>]
Do NOT interrupt or interleave with your currently running work.
Finish and verify your active task first (and send its completion update to
Main), then process this queued request in order:

### Queued Request
<follow-up instructions>

When complete (or blocked), send a fresh structured callback to Main
(`<MAIN_CONVERSATION_ID>`) via `thread_ops.py report` (or `send_message`).
```

## 3. Ready/Onboarding Handoff Prompt (Superseding an Old Thread Without Immediate Edits)

Use when migrating an ongoing workstream from an old project/thread into a clean
successor thread before the user has given the next coding instruction:

- Set `Authorization Boundary: Read-only onboarding & verification (do NOT edit files, commit, build, or launch processes)`.
- Ask the worker to:
  1. Read current workspace rules (`AGENTS.md` / repo `git status` / latest commit)
     and inspect its predecessor's recent summary via `thread_ops.py digest <OLD_ID> --last 6`.
  2. Confirm its working environment and readiness for this workstream.
  3. Immediately send a `STATUS: READY` callback to Main summarizing where the
     workstream stands and confirming it is ready for delegated tasks.
