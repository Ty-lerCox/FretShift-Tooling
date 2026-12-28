---
name: thread-orchestrator
description: >-
  Operate the current Antigravity conversation as a Main Thread orchestrator
  that delegates work across dedicated sidebar worker threads in the current
  project. Use whenever the user designates this chat as a Main/coordinator
  thread, asks to delegate requests across other conversations, wants multiple
  requests dispatched concurrently to separate Orchestrator threads, wants to
  continue or supersede older threads (with on-demand predecessor context
  lookup), wants completed threads archived, or wants Main to monitor delegated
  threads and report back when they finish or need attention.
---

# Thread Orchestrator (Main-Thread Delegation & Monitoring)

Turn the current conversation into a lightweight **Main Thread** for the active
project. The user talks only to **Main**; Main triages requests, dispatches one
or more worker threads in parallel, tracks their live status, receives
completion/blocker callbacks, surfaces decisions to the user, and archives
finished or superseded threads.

> [!IMPORTANT] **Main Stays Lightweight**: Do **not** perform heavy code edits,
> long builds, deep multi-file refactors, or lengthy UI authoring directly in
> Main when a worker thread should own that workstream. Main owns triage,
> routing, cross-thread conflict avoidance, status synthesis, archiving, and
> user communication.

All thread operations use the bundled helper CLI:

```text
python "C:\Users\tycox\.gemini\config\skills\thread-orchestrator\scripts\thread_ops.py" <command> ...
```

The helper reads `ANTIGRAVITY_LS_ADDRESS`, `ANTIGRAVITY_CSRF_TOKEN`,
`ANTIGRAVITY_CONVERSATION_ID`, `ANTIGRAVITY_PROJECT_ID`,
`ANTIGRAVITY_APP_DATA_DIR`, and `ANTIGRAVITY_AGENTAPI_EXE` from the shell
environment and persists Main's state ledger at
`<appDataDir>\brain\<MAIN_CONVERSATION_ID>\orchestrator_state.json`.

---

## 1. Core Routing Decision Matrix

When the user sends a message (which may contain **one or multiple** distinct
requests), first split it into independent workstreams if needed, then inspect
current project threads (`thread_ops.py list` + `thread_ops.py status`) and
decide the action for each workstream:

| Situation | Action | Command |
| :--- | :--- | :--- |
| **Brand-new workstream** or distinct feature/bug/research track | **Create a new worker thread** in the current project (`model: gemini-pro-orchestrator` by default) | `thread_ops.py create --title "..." --workstream "<slug>" --prompt-file ...` |
| **Follow-up on an active/existing thread** in this project owning the same workstream | **Continue** that thread (`RUN_STATE_IDLE` starts immediately; `RUN_STATE_RUNNING` queues cleanly behind current work) | `thread_ops.py dispatch --target <cid> --prompt-file ...` |
| **Continuing work from an older / bloated / cross-project thread** that the user wants stopped where it is | **Supersede**: create a fresh worker thread in the current project linked via `--predecessor <old-cid>`, equip it with read-only history lookup, and archive the old thread once handoff succeeds (or when requested) | `thread_ops.py create ... --predecessor <old-cid>` + `thread_ops.py archive --ids <old-cid>` |
| **User answers a question** raised by a waiting worker thread | **Relay the answer** straight back to that worker thread | `thread_ops.py dispatch --target <cid> --prompt "..."` |
| **Completed / obsolete / superseded thread** | **Archive** it (`archived: true`, non-destructive and reversible) | `thread_ops.py archive --ids <cid1,cid2>` |
| **Status check** ("what's running?", "any updates?") | **Inspect live status** across all tracked threads + latest transcript tails | `thread_ops.py status` |
| **Quick meta-question** about routing, thread status, or planning | **Answer directly in Main** without spawning a thread | Direct reply |

### Multi-Request Concurrency & Conflict Safety

When the user gives **multiple requests at once**:

1. **Dispatch independent workstreams concurrently in one turn** (create/dispatch
   each worker thread before ending your turn).
2. **Guard shared mutable resources**: Before running two workers in parallel,
   check whether they touch the same mutable target (same Git working tree,
   same build/staging folder, same live server/database, or same Stitch canvas).
   - **Disjoint targets** (e.g., Unity C# gameplay vs. Stitch UI canvas vs.
     docs/research vs. different repos): run fully in parallel.
   - **Shared Git repo / build output**: either instruct each writer worker to
     work in an isolated branch/worktree (or read-only design first), or
     sequence the conflicting mutation by queuing the second request behind the
     first. Never let two workers run concurrent destructive builds/swaps in
     the same staging directory.

---

## 2. Worker Thread Model & Delegation Contract

1. **Worker Model (`Orchestrator` by default)**:
   - Pass `--model gemini-pro-orchestrator` (the default in `thread_ops.py create`)
     so each worker thread runs as its own **Orchestrator** (planner + fast
     executor) and can also delegate internal subtasks via `invoke_subagent` or
     `run_workflow`.
   - If the user explicitly asks for a different model (e.g., `pro`, `flash`,
     `gemini-4-neon-xhigh`), honor their choice via `--model`.
   - Note: `CreateConversation` / `agentapi` falls back to the `flash` tier if a
     requested model ID is unavailable on the account; verify the actual active
     model in `thread_ops.py status` when troubleshooting.

2. **Standard Delegation Envelope** (auto-wrapped by `thread_ops.py create` /
   `dispatch`; templates in
   [references/delegation-templates.md](./references/delegation-templates.md)):
   Every delegated prompt MUST clearly specify:
   - **Coordinator identity**: Main Thread ID (`<MAIN_CONVERSATION_ID>`) and
     workstream name.
   - **Execution authority**: Explicitly encode whether the user authorized
     read-only analysis/design, code implementation + local tests, or live
     deploy/swap/push. Never infer extra mutation authority.
   - **Thread-level autonomy**: The worker owns this workstream and may use its
     own subagents (`invoke_subagent` / `run_workflow`) to parallelize internal
     subtasks.
   - **Predecessor context instructions** (when `--predecessor` IDs are given):
     Give the worker the predecessor conversation ID(s), artifact folder path,
     and the exact read-only lookup commands (`thread_ops.py digest <old-id>`
     and `thread_ops.py search <old-id> --query "..."`), or tell it to point a
     `research` subagent at `<appDataDir>\brain\<old-id>\.system_generated\logs\transcript.jsonl`
     if it needs deep context. Instruct the worker **not** to wake up or mutate
     archived predecessor threads.
   - **Mandatory Callback Protocol**: Instruct the worker that when it finishes,
     gets blocked, or needs user input/approval, it MUST immediately report back
     to Main using:
     1. Primary CLI callback (`thread_ops.py report` — calls `language_server.exe agentapi send-message`
        directly, avoiding Windows `agentapi.bat` newline truncation):
        ```powershell
        python "C:\Users\tycox\.gemini\config\skills\thread-orchestrator\scripts\thread_ops.py" report --to "<MAIN_CONVERSATION_ID>" --status DONE --workstream "<workstream>" --summary "<concise summary>" --artifacts "<paths/commits or None>" --action "<question or None>" --archive-ready no
        ```
     2. Or built-in `send_message(Recipient="<MAIN_CONVERSATION_ID>", Message="<structured report>")`.
     With the structured fields:
     - `STATUS`: `DONE` | `NEEDS_USER_INPUT` | `BLOCKED` | `READY`
     - `THREAD_ID`: the worker's own `$ANTIGRAVITY_CONVERSATION_ID`
     - `SUMMARY`: concise bullets of what was done or discovered
     - `ARTIFACTS_OR_COMMITS`: key file paths, commit hashes, or URLs
     - `ACTION_NEEDED`: exact question/decision for the user (or `None`)
     - `ARCHIVE_READY`: `yes` | `no`

---

## 3. Monitoring & Completion Reporting (Zero-Polling Pattern)

Main monitors active worker threads using a **push-first + watchdog backup**
design that spends zero tokens while waiting and never runs shell `sleep` loops:

1. **After dispatching 1+ active worker threads**:
   - Summarize what was dispatched in a concise table with clickable
     `[Thread Title](conversation://<id>)` links, workstream status, and any
     linked predecessor threads.
   - Schedule **one** backup watchdog timer with the built-in `schedule` tool:
     ```text
     schedule(
       DurationSeconds=300,
       TimerCondition="any",
       Prompt="Orchestrator watchdog: run thread_ops.py status to check active delegated threads, detect any silent completions or stalls, and update the user if anything finished or needs attention."
     )
     ```
   - End your turn (call no more tools) and wait reactively.

2. **When a worker callback message arrives (Primary Path — Instant)**:
   - Antigravity wakes Main immediately and automatically cancels the pending
     watchdog timer (`TimerCondition="any"`).
   - Update Main's ledger (`thread_ops.py ledger --mark-status ...`), verify
     whether any other delegated threads are still active (`thread_ops.py status`),
     and reply promptly to the user with:
     - Which thread finished / needs attention (clickable `conversation://` link)
     - Crisp summary of results, commits, or artifacts
     - Any question/decision the user needs to answer (so the user can reply
       right here in Main and Main will relay it back!)
     - Recommendation to archive if `ARCHIVE_READY: yes` (or auto-archive only
       when the user has already authorized archiving that thread)
   - If other delegated threads are still `RUN_STATE_RUNNING`, set a fresh
     `schedule(DurationSeconds=300, TimerCondition="any", ...)` watchdog before
     ending your turn.

3. **When the watchdog timer fires (Safety Net)**:
   - Run `thread_ops.py status` once.
   - **If any tracked active thread transitioned to `RUN_STATE_IDLE` silently**
     (finished or errored without calling `agentapi send-message`): read its
     latest assistant reply from the `status` output (or `thread_ops.py digest`),
     update the ledger, and immediately notify the user!
   - **If tracked threads are still `RUN_STATE_RUNNING`**: check `last_step_at`.
     - If making progress, reset one fresh `schedule(DurationSeconds=300, TimerCondition="any", ...)`
       watchdog quietly (keep the message minimal or note it's still running
       only if it has been stalled >10 minutes with no new steps).
   - **If no tracked threads remain active**: do not set another timer.

---

## 4. Predecessor Context Handoff ("Stop Old, Start Clean")

When the user hands Main existing thread IDs to migrate/supersede into the
current project:

1. **Inspect each old thread read-only** using `thread_ops.py digest <old-id>`
   (and `GetConversation`) to determine:
   - Whether its work is **already complete** (archive only — no unnecessary
     successor thread needed), or
   - Whether it has **ongoing workstreams** that warrant 1+ clean successor
     threads under `$ANTIGRAVITY_PROJECT_ID`.
2. **Create clean successor thread(s)** in the current project with
   `--predecessor <old-id>` and a tight, grounded handoff brief (current repo
   branch/HEAD, key docs/artifacts, and what is done vs. next).
3. **Never copy giant transcripts verbatim** into the new thread's prompt. Give
   the new thread:
   - A short factual handoff summary (5–15 lines),
   - The exact predecessor conversation ID(s), and
   - The read-only lookup commands (`thread_ops.py digest` / `thread_ops.py search`)
     so it reaches back into the old thread's history **only when needed**.
4. **Archive the superseded old thread(s)** once handoff is confirmed (or ask
   before archiving if the user hasn't already asked to stop/close them).

---

## 5. Archiving & Hygiene Rules

- **Archive, never delete**: Always use `thread_ops.py archive` (`UpdateConversation`
  with `{"archived": true}`) rather than `DeleteConversation`, so transcripts and
  artifacts stay permanently queryable by future successor threads.
- **Keep titles clean and scannable**: Name worker threads by workstream
  (e.g., `<Project> — Gameplay & Tour Builds`, `<Project> — Stitch UI Redesign`),
  not generic names like `YARG` or `Task 1`.
- **Always include clickable links**: Whenever referencing any managed,
  predecessor, or archived thread, format it as `[Title](conversation://<id>)`.
- **Sandbox fallback**: `ConversationService` runs on local loopback
  (`ANTIGRAVITY_LS_ADDRESS`). If a sandboxed command ever blocks loopback HTTP,
  note the error clearly rather than fabricating status.
