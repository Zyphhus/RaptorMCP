# Two-round RAPTOR MCP check

Unity 6000.7.0f1, RAPTOR 1.1.0, Windows. The tests ran against a separate empty additive scene. The external runner closed each disposable scene and compared the original scene inventory before and after. That comparison covers inventory fields, not every serialized property. No user scene was saved.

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
