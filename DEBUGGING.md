# RAPTOR MCP debugging pass, 15 December 2026

Local candidate based on v1.4.0. The published archive remains unchanged. Testing used a disposable Windows Unity 6000.7.0f1 project with RAPTOR 1.1.0.

## Interrupted history writes

A partial final line in UserSettings/RaptorMcpHistory/events.jsonl made history_list and history_compare fail. The following append could merge two records. The updated reader ignores malformed events, exposes their count as `skipped` on history_list, and compares only valid captures from the active scene. The writer inserts a line break before appending to an unterminated record. Damaged lines remain on disk for inspection. Missing data in those lines cannot be recovered automatically.

The reader now keeps only the events needed for the requested offset and page. Listing still scans the log, so a large offset or an exceptionally long journal can still be expensive.

## Results

| Check | Outcome |
| --- | --- |
| Regression suites | 37 suites and 137 checks per pass, two clean passes |
| Play Mode | Nine checks per run at target frame rates of 30, 60 and 120. Actual frame pacing was not measured |
| Protocol burst | 2,000 pings and 2,000 incomplete edits. All responses arrived in order and all incomplete edits were rejected |
| Batch rollback | 320 blocks across ten batches. Failed the last operation of ten additional 32-step batches, compared full inventories and sampled geometry before and after |
| Journal | Truncated event, two intact captures, 20,000 synthetic rows and maximum signed 32-bit offset |
| Offline recovery | Synthetic backup, restore and overwrite refusal passed |

An initial geometry suite hit a Windows sharing violation in the scratch transport. The test harness now retries reading the input before executing a command. The production connector uses the Unity CLI. The regression and batch load runs use the scratch transport with live Unity handlers. No stress fixtures ran on a live game scene.

## Reproduction

- Run `node tests/protocol-burst.mjs` without Unity. This checks protocol handling and early rejection.
- Run `node tests/batch-load.mjs "<full scratch project path>" "<unsaved scene key>"` in an empty disposable scene. The script creates hundreds of blocks. Discard the scene afterward.
- Run `node tests/history-interruption.mjs "<full scratch project path>" Assets/QA.unity` with an isolated project whose folder name starts with RaptorMcpQA. Use Edit Mode and no other writers. It moves the journal aside and restores it in a finally block. If the process is killed, inspect events.jsonl.before-interruption-test before doing anything else.

Coverage is limited to these fixtures. This pass does not certify full native parity or authorize a public release.

## Round 2 — interruption and repeatability

Combined play tests used real time for virtual keys and game time for recording. Setting Time.timeScale to zero or 0.5 during a run left both active. The fix ends combined runs when the editor pauses or the game leaves normal speed, including during the final settling interval. Interrupted tests now fail the completion check. Standalone recordings and standalone input retain their own timing policies.

- Five cycles of ten edit suites passed 205 checks. After the fix, the complete 37-suite regression pass passed 137 checks.
- Ten protocol bursts returned 40,000 responses in order. Half were pings and half were intentionally incomplete edits, all rejected. Server validation and synthetic backup and restore also passed.
- Freeze, slow motion, editor pause, interruption during settling, 30 route cancellations and a fresh run succeeded in the QA fixture.
- Each Play Mode pass at target rates of 24, 60 and 144 FPS passed nine checks. One 24 FPS route took 10.13 seconds against a 12-second timeout. Five isolated repeats took 3.88 to 3.92 seconds. The full 24 FPS repeat took 3.92 seconds and passed all nine checks. The cause of the slower run remains unconfirmed. Target rates do not measure achieved frame rates.
- The batch editor ended with no compilation or console errors and one warning. RAPTOR Focus Mode reported that Unity refused to maximize the editor panes. Interactive window behavior remains unverified.

To repeat the clock checks, use a separate RaptorMcpQA project running the QA Walker in Assets/QA.unity at normal speed. Run `node tests/play-clock.mjs "<absolute QA project>" Assets/QA.unity <editor-pid>`. The test changes time scale and editor pause state temporarily, sends virtual input and restores normal speed. The recorded run used the fast QA transport for connector calls and Unity CLI for clock changes.
