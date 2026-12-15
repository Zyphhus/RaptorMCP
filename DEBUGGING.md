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

## Round 3 — installation, map size and extended use

The local development package and the original v1.4.0 ZIP were installed in separate Windows test projects using the Unity 6000.7.0f1 editor. The projects started with copied RAPTOR assets, URP project settings and QA fixtures. Neither started with Library, a lock file, an embedded bridge, or existing MCP history. The archived package also resolved Unity Pipeline 1.1.0 without an explicit entry in the project manifest. These runs shared the computer's Unity package cache.

### Installation

An empty destination directory previously looked like an existing installation. The updated installer checks manifests, versions and required files before registration, stages new copies outside Packages, and refuses to overwrite incomplete or mismatched installations. An existing registration that points elsewhere emits a warning. These changes are local. The published ZIP retains the earlier installer.

- Run `node tests/install-check.mjs` to verify the package copy, preview mode, missing prerequisites, repeated installs, preservation of edits, incomplete installs and version mismatches. It uses an isolated temporary folder and PowerShell 7.
- An isolated Codex profile verified that a dry run created no connector and two real installation requests created exactly one registration. A separate profile pointing at another copy was preserved.
- After both editors finished importing, the archived server passed all 26 smoke checks. With both QA editors using Assets/QA.unity, the connector rejected an ambiguous request and matched six alternating reads to the expected projects.

### Map and session checks

Use a disposable project whose name begins with RaptorMcpQA. Start with the QA walker, a small floor and a wall in Assets/QA.unity, with no editable blocks. These commands exercise the actual MCP server and Unity CLI.

1. Run `node tests/large-map.mjs "<project>" Assets/QA.unity 8`. This builds eight separate 20-room layouts. Check each layout independently. They are spatially separated and do not form a single connected level.
2. Use spawn_set at [400,1,400] with snapToGround enabled. Validate and save only the scratch scene. Expect 1,914 editable blocks with the tested build. The four inventory pages must contain unique object IDs.
3. Run `node tests/editor-soak.mjs "<project>" Assets/QA.unity 12`. Each round checks exact rollback on an invalid second edit, then applies opposite moves and checks the original position within one micrometre. The tolerance accounts for floating-point arithmetic. Geometry vertices, object count, triangle count and validation issue count must remain unchanged.
4. Reload the saved scene to discard the test edits. Capture history, reopen the scene, then reload assemblies and compare again. Expect zero changes on the same saved map. Reacquire object IDs after each scene reload. Run a second soak with 40 rounds.
5. For project selection, run `node tests/multi-editor.mjs "<large QA project>" "<second QA project>"` with different block counts and identical scene paths. It only reads editor state.

The first exact comparison of two successful opposite moves showed a six-nanometre rounding difference. This was a test precision issue. Rollback checks still use exact equality. All eight layout checks reached every room within each layout. No traversal between layouts or player movement across the full map was tested.

Five rendering passes produced identical panel measurements for three 20-room layouts at 1024 × 768. Four post-warm-up samples of Unity private memory ranged from 2,569 to 2,577 MiB. In two samples during and after repeated renders the engine reported 21 render textures, one camera, 477 textures, 122 materials and 15 meshes. These measurements cover a short session and cannot rule out slow leaks.

Both runs passed all 52 rounds, with 439.5 seconds of timed edit runs in an editor session of about 13 minutes including initial import, map generation, reloads and verification. The median four-request round took 7.88 seconds and the slowest took 10.39 seconds including Unity CLI launch overhead. Maximum net displacement remained six nanometres. After reopening, all 1,914 blocks, 23,112 triangles and 160 reachable rooms across the eight layouts were present. Validation found zero issues, the console showed no errors or warnings, and history comparison found zero changes. This duration is too short to establish overnight stability.
