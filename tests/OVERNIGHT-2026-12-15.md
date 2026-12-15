# RAPTOR MCP overnight review — 15 December 2026

The Windows test editor ran from 02:22:57 to 08:23:26 Mountain time. The six-hour deadline fell during the last movement test. That test passed and the editor closed normally, 29 seconds after the deadline. The runner recorded 360 memory samples, 1,140 successful phases, one failed phase and zero editor restarts.

## Cycle accounting

| Outcome | Count | Explanation |
| --- | ---: | --- |
| Completed | 151 | Cycles 2–152 passed every phase. Each final console check showed zero errors and warnings. |
| Failed | 1 | Cycle 1 built the map, then the test harness interpreted the scene argument as the phase name. The argument order was fixed during the run in commit 1bbee10. All 39 subsequent marker checks passed. |
| Partial | 1 | Cycle 153 completed movement at the time limit. Recovery, protocol and the final post-play checks were skipped. |

## Results

- 40 map builds each created eight independent 20-room layouts. The pre-marker validation recorded the expected missing spawn reference. The marker step fixes this before saving.
- 912 edit and rollback rounds passed. The largest net position difference after opposite moves was six nanometres. The median six-round phase took 43.69 seconds for the first 20 measurements and 44.08 seconds for the last 20.
- 152 movement runs completed their four-point routes. All 152 deliberately blocked runs reported stuck as expected. The tests also checked release of controls and cancellation.
- 151 recovery trials and 151 protocol bursts passed. Those bursts comprised 604,000 messages, half pings and half intentionally incomplete edits.
- Peak sampled private memory was 3,098 MiB. Hourly medians for hours four through six were 2,975, 2,975.5 and 2,975 MiB. This trend does not rule out small leaks or allocations made during shutdown.

## Follow-up

The recovery test left its temporary project, archive and restored copy behind. The updated test keeps the three artifacts in a single disposable directory and cleans it up on exit. Three retests passed with no new leftovers. The 151 original sets were removed after matching the run timestamps, paths, file contents and ZIP manifests. Unrelated files were left alone.

The runner now waits up to 60 seconds for editor shutdown, checks the editor logs for allocation and crash messages, and distinguishes failed cycles from partially completed ones. The original run files remain the record of the test. Run `node tests/overnight-report.mjs "<output directory>"` to regenerate the analysis.

## Open diagnostic

After the live console checks, Unity logged one persistent allocation and an unreleased 256-byte Direct3D 12 buffer during shutdown. Neither warning recurred in the no-bridge control, traced movement run, undo and rollback run, or 20-room generation and save/reopen run. The original log did not include an allocation stack, so the source remains unconfirmed. The next full overnight run should include allocation stack traces. The import log also contains URP terrain shader fallback warnings. The room tests did not exercise terrain.
