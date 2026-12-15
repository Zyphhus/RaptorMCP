# RAPTOR MCP regression history

Unity 6000.7.0f1, RAPTOR 1.1.0, Windows. The tests ran against a separate empty additive scene. The external runner closed each disposable scene and compared the original scene inventory before and after. That comparison covers inventory fields, not every serialized property. No user scene was saved.

## 1.4.1 baseline

The three-hour run on December 15, 2026 used source commit 0579589 before changing the version strings. On Windows with Unity 6000.7.0f1 and RAPTOR 1.1.0, 62 cycles passed across 467 completed phases, with zero failed phases and zero restarts. The timer stopped cycle 63 after reconnect. The run covered 128 districts, 372 edit rounds, 62 movement and recovery runs each, and 248,000 protocol responses.

Private memory peaked at 2,784 MiB. The first and last half-hour medians were 2,694 and 2,720.5 MiB. Unity traced one persistent allocation at shutdown to RaptorAreaLights.BeginCamera in the separately installed RAPTOR renderer. D3D12 also reported an unreleased 256-byte buffer. The relationship between those diagnostics and the bridge remains unconfirmed. Test the same scene with and without the bridge before drawing conclusions about memory growth.

## Round 1

- Server preflight tests caught nine failing checks. The server now advertises required arguments, rejects malformed requests, empty project selection, missing edit context, invalid owner filters, non-finite numbers and unsafe integers before forwarding. See tests/serverqa.mjs.
- A path offset by 0.00001 m failed on open ground. A capsule on an 18.4 degree ramp also returned blocked. Short links now use endpoint clearance, and capsule centres account for the slope. See tests/break.mjs.
- A 180-degree radial pattern repeated its source at a radius of 1000 m. Moving a block beyond the editor guard also succeeded. Geometry checks now reject both. The batch rollback test passed before and after fixes.
- Missing node IDs and comment IDs were accepted by node movement. Subpixel comments could round to zero width. A cube face could move straight through the base. Tests check that rejected operations leave the comment and mesh intact. See tests/breaklogic.mjs.
- Code review also tightened whole-model material scope, protected Logic components and saved-model lookup across scenes. These extra guards were not individually exercised against matching assets.

## Round 2

The mixed batch test checks rollback of an existing mesh and graph. Unity serializes some absent strings as empty during Undo. The inspector now reports a consistent null for those optional fields. Diagonal pushes could still invert a block, so translations now check the moved face plane against adjacent vertices. This is a conservative check and does not prove arbitrary meshes free from self-intersections.

The suite also checks a valid graph and face edit, stale revision rejection, rounded no-op movement, valid negative-angle radial copies, read-only batch restrictions, oversized route searches and an out-of-scene target. See tests/stress.mjs.

## Reproduction

Run `node tests/serverqa.mjs` offline. For each Unity test use a fresh empty unsaved scene and pass the full project path and its exact unsaved scene key. The cross-scene case assumes a Player Reference is outside the disposable scene. Close each scratch scene without saving. No test here enters Play Mode.


## Feature verification

A four-view preview passed in the disposable scene but the original map reproduced an idle-camera rejection twice. The editor had retained a SceneView camera outside a GUI event with no active render target. The revised guard allows this state. Two subsequent map captures succeeded after recompilation. The fixtures also passed the arc collision, stair tread height and checkpoint restore tests, including refusal of a mismatched model and preservation of a later addition.

## Materials and UV checks in 0.6

The materials fixture used adjacent two-metre cubes and separate red and blue material assets. One top face was painted while the other five faces retained their assignments and UVs. The face selection rejected a bad token and a stale revision. The projected top faces shared both UV coordinates along the seam. A two-metre repeat returned 512 texels per metre at 1024 resolution. Repeated IDs and a projection that would flatten the UV polygon were rejected. Swapping the original material assignments yielded seven blue faces and five red, and reusing the prior plan was refused. The original scene inventory matched after cleanup.

## Gameplay Logic in 0.7

The first scratch test exposed regenerated Logic IDs on nested objects. After applying the RAPTOR ID preservation hook to fresh owners, the four returned IDs matched those read in a later request. The two moving assemblies each had a collision hull. Lift travel was edited from four to three metres. The switch and volume each compiled with four nodes, two wires, two resolved direct object references, no disabled nodes and no compiler problems. The validator reported zero issues.

A standalone graph exported into a new temporary blueprint. A second export to that path and an attempt to apply to a populated owner were rejected. The empty copy linked, compiled and detached. Editing it left the asset unchanged. The scratch scene and verified test asset were removed. The original level inventory matched. These checks did not simulate a player or enter Play Mode.

## Lighting and atmosphere in 0.8

The original map's serialized RenderSettings hash matched before and after both additive-scene runs. An intentionally invalid ambient mode rolled back the preceding fog edit. The first run exposed a difference between the explicit sun slot and the effective light returned by Unity. The second run verified that clearing the slot left the directional light enabled and eligible for automatic selection. Scene sun and skybox assignment, gradient ambient colors, linear fog, probe resolution and box projection, profile inspection and volume blending settings passed. Invalid fog ranges, probe resolutions and volume weights were refused. The temporary skybox material was removed. No bake or Play Mode rendering test ran.

## Runtime tests in 0.9

A separate headless Unity editor used copies of PlaygroundWalker and WalkerMenu in a disposable scene. RAPTOR surface-cache rendering logged a missing compute kernel under the null graphics device. Movement and Logic tests ran independently of rendering. The test used a 90 fps cap to avoid unusually small physics displacements in headless mode.

Initially, queued input reached the unfocused editor but the player did not move. The bridge now changes the virtual keyboard state in the game input update. Both subsequent runs recorded one jump, a rise of approximately 1.35 metres, a landing, and approximately 0.8 seconds of wall contact with little movement. The repeated MCP run measured 6.10 metres of horizontal path length. The native switch moved the door two metres. Walking into the trigger raised the platform two metres. A deliberately impossible jump assertion returned false. Manual stop and cancellation released the temporary keyboard. These results apply to the test scene. They do not establish performance, rendering quality or collision coverage on the user's map.

## Procedural layouts in 1.0

The deterministic planner passed 22,800 offline cases covering 100 seeds, 19 room counts, three styles and four loop requests. Live Unity checks used seed 42. The branching plan built 85 blocks for nine rooms and eight links. Compact built 95 blocks for nine rooms and ten links. Linear built 42 blocks for four rooms and three links with ceilings. The three layouts passed 2,058 floor and clearance samples over 21 links in both directions. A deliberately placed obstacle caused the expected link to fail. Reusing a token with a changed seed and building over occupied space were refused.

The first run expected zero scene issues before placing a marker. The second confirmed the only issue was no_active_reference. Placing a separate Player Reference on the suggested floor produced one supported marker and zero issues. The original inventory matched after closing the test scene. The generated maps were tested with physics probes in Edit Mode. No Play Mode run was performed on these layouts.

## Regression pass for 1.0.1

Ten rounds in a disposable Unity project produced 702 passing check groups across 134 suite runs, counting repeats. Coverage grew from 12 suites to 14. The final three rounds each passed all 71 checks after adding cross-scene protection. A temporary test transport used the real Unity handlers and the server validation code to shorten each round. The released CLI path was tested separately with catalog and scene checks, stale scene rejection, runtime fixture creation, package material replacement and route replay. A temporary transport file-sharing error during an exploratory test cleared on retry. That transport is excluded from the release.

Three Play Mode runs recorded 6.31, 6.09 and 6.10 metres, one jump and landing each, about 1.35 metres of rise and 0.8 seconds of blocked movement. Switch, door, trigger and lift assertions passed. Stopping the input, stopping the capture or cancelling the combined run each caused the completion check to fail as intended. A standalone recording retained its manual stop behavior. Run tests/play-interrupt.mjs after tests/play.mjs in the same test session.

Suite checks opened RAPTOR, selected and framed a block, adjusted the view, loaded a local model prefab and reparented lights in both directions. A parenting cycle was rejected. Use tests/suite.mjs with the project, an empty disposable unsaved scene key and a local RAPTOR model prefab path. For tests/edges.mjs supply the project, empty scene key, replacement material path and source package material path. An additional protected-block test verified that a refused replacement left both blocks unchanged.

An empty Unity Undo rollback regenerated serialized meshes in another loaded RAPTOR scene. Three guarded attempts left the protected scene clean and its saved copy byte-identical to the baseline. Undoable edits now require other loaded scenes to be free of RAPTOR models. Other Unity callbacks can still mark scenes dirty. The connector never clears dirty flags to mask those changes.

The smoke test inspected the original project. Its inventory matched before and after the bridge update. Runtime tests and destructive cases used the isolated project. These checks do not cover every map, controller, hardware configuration, editor version or combination of arguments.

## 1.1.0 audit release

Four rounds in a separate Unity 6000.7.0f1 editor passed 83, 83, 84 and 84 check groups across 17 suites per round. The last two include shortcut paging and corrected API paths. These counts include repeats. The temporary transport exercised the release schema and Unity handlers. A separate CLI smoke test checked the catalog, 17 reads and two edit guards. The offline server suite passed 13 groups.

The new tests cover generated cylinder, cone, sphere and quad geometry, face counts, invalid dimensions, grid cuts, stale revisions, model rebuilds, failed batch rollback, graph record removal, slot resizing, wire timing, knot changes, project settings, entity inventory, API and shortcut search, provider discovery and bake guards. Protected material replacement preserved both fixture blocks.

The isolated test started with live lighting. Surface Cache GI was disabled on the test renderer for the bake, then re-enabled. A test sun, two static cubes and separate lighting settings were used. The first Unity bake started and cancelled. A second finished with one lightmap, directional and color textures, lighting data and a reflection texture. Bakery was not tested. No bake, scene save or Play Mode test ran on the user's project during this release.

Run tests/audit.mjs, tests/logic-expansion.mjs and tests/primitives.mjs separately with a project path and a fresh empty unsaved scene key for each. Pass a test material path as the optional last argument to primitives. The automated audit script checks bake refusals. Successful baking requires the separate saved-scene fixture above.

## 1.2.0 geometry release

In the isolated project, three rounds each passed 95 check groups across 21 suites. The test transport used the release schemas and Unity handlers. Additional Unity Undo and Redo actions restored the expected inventories for grouping and ungrouping and membership counts for linked copies and detach operations.

The first failed link transaction returned an empty string for the previously null group. The response now normalizes both unlinked states to null. A new rollback test covers pair detachment. The snapping tests exercised negative coordinates, midpoint rounding, restricted axes, rotated vertex anchors, reference revisions, point placement, failed batches and prior-result placeholders.

Run groups.mjs, links.mjs, snapping.mjs and topology.mjs in tests with the project path and a fresh empty unsaved scene key for each. Tests do not demonstrate native interactive geometry propagation across every model, nonuniform scale combination or prefab.

## Version 1.3.0

Five isolated regression rounds passed 115, 119, 119, 123 and 123 check groups as the catalog grew. The last two rounds covered 31 suites each. The accelerated transport ran the real Unity handlers with the server schemas. A separate normal CLI building run checked three floors, furnishings, protected stairs and an intentional blockage. The CLI smoke run compared all 218 editor names, exercised 21 reads and checked edit context rejection. No previous operation was removed.

Exploratory tests caught a native four-edge bridge failure and a creation-event issue affecting new Logic IDs. The fixes use the existing boundary loop for a four-edge hole and a scoped ID policy for a newly created gameplay container. Regression cases passed after both fixes.

The scratch editor also exercised Undo and Redo, a paired grid adjustment with restoration, the menu for opening the editor, physics preview and settlement, creation and reloading of a local editable prefab, mesh export, and scene copy recovery. The 130 action IDs resolved to registered menus or shortcuts. The action tests checked dispatch of grid commands and opening the editor. Destructive maintenance was refused without acknowledgment. Dispatch did not verify every possible resulting editor state.

PowerShell and MCP project recovery tests used synthetic files. Tests covered restored content, refusal of existing output, missing confirmation, invalid names, traversal and damaged files. No real project archive, maintenance, scene write or Play Mode run was performed on the live project. All write tests used isolated fixtures.
## 1.4.0 verification

Unity 6000.7.0f1 and RAPTOR 1.1.0 on Windows. The live catalog contains 240 Unity operations, plus four server tools. The main project stayed in Edit Mode with its unsaved scene open. The live smoke test passed 26 checks, including catalog-backed reads and rejected writes with missing or stale scene context. Inventory comparisons cover the fields exposed by level_inspect.

The isolated project used temporary additive scenes for 37 suites with 137 passing checks per round. These tests went through MCP schemas and actual Unity handlers using a scratch transport for speed. The release omits that transport. Separate checks used the production Unity CLI, including history comparison from a fresh client, maintenance guards and the live smoke test.

- Architecture tests covered a U courtyard, basement, connected wings, roof access, a blocked wing door, an L plan and a below-grade obstruction. A simple linked cube prefab exercised layout rejection, alternative slots and an open aisle. Other prefab types and generated building gameplay need separate testing.
- Review tests covered four views, image measurements, budget warnings, duplicate locations, a blocked shortcut, a detour and lateral door clearance. Pixel warnings are heuristics. Rendering estimates do not measure frame time.
- Three consecutive Play Mode trials passed movement, switch, door, lift, trigger, interruption, route completion, one recovery jump at a wall, stuck detection, cancellation and release. An earlier three-point path intermittently stalled close to the switch. The final test uses a fourth waypoint around it. The controller follows provided legs and cannot automatically navigate every obstacle. The fixture used PlaygroundWalker and a CharacterController in the scratch project.
- History tests covered capture, movement, repeat guards and comparison. A new MCP client compared a saved-scene capture with zero changes. History is local, with no scene restoration.
- Displacement tests checked invalid inputs, perimeter locks, falloff, stale revisions and rebuilding. A dedicated PNG and material exercised tiling, stale tokens and overwrite refusal. Tests caught a numeric patch schema mismatch. After Unity warned about enumerating assemblies, direct provider lookup passed an installed-provider check.
- Maintenance preview, confirmation refusal, stale token refusal and an empty sync ran in a single-scene scratch project. No obsolete files were deleted, no actual component changes were synchronized and no repair operation was performed. Cleanup can require a native confirmation dialog.


