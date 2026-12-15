# RAPTOR MCP 1.4.1

[**Install RAPTOR MCP**](https://github.com/Zyphhus/RaptorMCP/blob/v1.4.1/INSTALL.md) · [All 16 versions](https://github.com/Zyphhus/RaptorMCP/blob/v1.4.1/VERSIONS.md) · [Test evidence](https://github.com/Zyphhus/RaptorMCP/blob/v1.4.1/evidence/README.md) · [Latest QA report](QA.md) · [Checksums](https://github.com/Zyphhus/RaptorMCP/blob/v1.4.1/archives/SHA256SUMS)

A local Codex connector for editing RAPTOR levels in Unity on Windows. It exposes 240 Unity commands, two discovery tools and two offline recovery tools. The package contains the bridge source and tests. Install RAPTOR separately for each licensed project.

## License

RAPTOR MCP is available under the [MIT License](LICENSE). The RAPTOR Unity asset is distributed separately under its own license.

## Contributing

[Fork RAPTOR MCP](https://github.com/Zyphhus/RaptorMCP/fork), create a branch in your fork, and open a pull request against `main`. Include the Unity and RAPTOR versions you tested and how to reproduce the change. Keep licensed RAPTOR assets and personal project files out of your pull request.

## New in 1.4.1

- Recover valid history after interrupted writes and report damaged entries.
- Stop combined play tests when game speed changes or settling is interrupted.
- Detect partial installs and preserve existing package files.
- Add prolonged editor tests, recovery cleanup and shutdown diagnostics.

The three-hour candidate run passed 467 phases. Unity reported an allocation in the RAPTOR renderer on shutdown. See [test results and limitations](QA.md#141-baseline).

## New in 1.4.0

- In Play Mode, use play_route and play_route_status to follow waypoints with a compatible controller. Check jumps, landings and stalled movement. Use a disposable test scene.
- Plan L or U buildings with architecture_plan, then use architecture_build and architecture_verify. Each supports a fixed family of connected wings with optional basement and roof access. Clear space below ground first.
- Use props_plan and props_build with a linked prefab. Review floor support, occupied slots and the central aisle before committing.
- Use level_connections for short routes and passage_check for doorway clearance. These local probes cannot establish that an entire map is playable.
- Use level_review for four rendered views and warnings about image exposure, missing materials and overlaps. Use level_cost for mesh and material estimates. Verify performance separately in the Unity Profiler.
- Call history_capture before editing, then history_list and history_compare. Local fingerprints in UserSettings/RaptorMcpHistory survive client restarts. They cannot restore scene contents. Use project_backup for recovery. history_repeat requires an eligible edit in the current session.
- Preview displacement and new tiling assets before applying them. Use render_preview_state for inspection. Maintenance requires a fresh plan token, matching acknowledgment and confirmation. Project writes can bypass Undo. Review candidates and back up first.

## New in 1.3.0

Start with projects, catalog, level_inspect and level_validate. See [commands](COMMANDS.md), [audit](AUDIT.md), [test evidence](QA.md) and [project recovery](RECOVERY.md).

- Plan a building with building_plan and args `{"position":[100,0,0],"storeys":3,"style":"mixed"}`. Inspect the site and pass the returned specification fields plus token to building_build. Repeat the specification with building_verify. A 12.4 m square building has 2 to 5 storeys. Furniture styles include workshop and lounge. Use furnish_plan and furnish_build for a separate clear 5 by 6 metre floor area.
- Read block_geometry and block_topology before editing. Use the latest revision, then model_rebuild and level_validate. Check UVs after welding and normals after mirroring. Use face_plane to get point, normal and direction for block_align_plane. edge_snap aligns endpoints of equal length. It does not weld them.
- Inspect available types with logic_capability_catalog. Use logic_capability_create or logic_capability_add, then logic_capabilities and logic_capability_edit. Use blueprint_place with a portable blueprint GUID. Use logic_exposed_edit for instance overrides. Check logic_compile and logic_validate.
- Use entity_inventory before changing body providers. entity_simulate runs bounded editor physics. Its default restores the pose. Use keep=true to commit or entity_settle for a drop.
- Use model_export_check before model_export. Static prefabs and mesh assets go to Assets/RaptorExports. model_save_as creates an editable local prefab. scene_snapshot explicitly writes a scene copy. scene_recover writes a fresh copy, leaving the current scene open. These asset writes require confirm=true, use a new name and work outside Undo. A failed write may leave a partial folder. Check for existing files before trying again.
- suite_actions reports the native menu and shortcut IDs recognized on this installation. suite_action requires the exact ID, one open scene and confirm=true. Focus the RAPTOR window first for shortcuts. A dispatch receipt only means the callback returned. The result can still depend on selection, mode, cursor, dialog choices or a further interactive gesture. Check the result separately. Maintenance operations can permanently modify files and additionally require acknowledge equal to the exact ID. Do not run them without explicit authorization.
- suite_history uses global Unity Undo or Redo. Unsaved user edits are part of that history. suite_grid_step changes the editor preference. Read suite_grid first.
- Use hotspot_catalog to inspect sheets. hotspot_create writes regular grid sheets on materials without an existing sheet. hotspot_fit maps UV bounds into a patch, without a persistent automatic-fit lock.

## New in 1.2.0

Use block_snap_preview to check pivot or vertex alignment before block_snap translates the block. Choose a grid, point or reference. A vertex anchor moves the entire block. The default step comes from the RAPTOR drawing grid. Supplying spacing overrides it for one call. Midpoints round away from the grid origin.

Use group_create with a name and 2 to 64 unlinked sibling members. A batch can reference earlier IDs in the members array and the reference field. Inspect hierarchy order with group_inspect. Use group_ungroup on a plain additive group to promote its children.

Use block_linked_copy for a standalone block, then block_links to inspect native membership. RAPTOR handles shared mesh editing. Use block_make_unique before a connector mesh edit. Detaching one member of a pair releases both.

Use block_topology for boundary and winding diagnostics. It does not detect self-intersections. edge_dissolve only merges two compatible triangles into a convex quad. Rebuild the model after a successful merge.

## New in 1.1.0

See the [source audit and next priorities](AUDIT.md) for all 14 additions and the evidence behind them. Search installed APIs with suite_api and current editor bindings with suite_shortcuts.

For a lighting bake, use light_bake_check and light_backends first. Only start a bake when the user wants lighting assets written. Use one saved, clean scene with the Unity backend and pass confirm=true to light_bake_start. Monitor running, progress, summary and blockReason through light_backends. A lighting bake can rebuild models and write or replace assets outside Undo. The connector does not save scenes. light_bake_cancel with confirm=true can stop a manually started Unity bake too. Cancellation cannot restore overwritten assets.

## Fixes in 1.0.1

Undoable edits now require that no other loaded scene contains RAPTOR models. Unity can run global Undo callbacks even on failed edits and rebuild meshes in other scenes. Queries remain available. Save your work before unloading any scene.

Interrupted combined movement tests now fail the completion check. Use `play_cancel` to end both recording and input. Long flat routes drop redundant points when they exceed 128 entries. Split winding or changing-height paths if they still exceed the walking limit. Material replacement supports package paths and checks every matching block for protection before painting. The server rejects malformed request IDs and out-of-range Unity numeric fields.

## Using it

1. Start Unity and wait for scripts to compile. In Codex call `raptor.projects`, then `raptor.catalog`. With multiple editors open, specify the full project path.
2. Read `level_inspect`, `suite_state` and `level_validate`. A target is an ID string from the current inventory or an unambiguous hierarchy path. Re-query IDs after scene reloads.
3. For an edit, pass the exact `project` and `scene` returned by the catalog and put command parameters in `args`. Use the active scene key even for UI tools.
4. Pass a model ID as `target` when adding blocks to an existing model. Omitting it creates a new model for creation operations. Use `block_geometry` to read face indices and the current revision before editing. Pass that revision to reject stale edits.
5. Rebuild using `model_rebuild`, verify with `floor_probe` and `level_validate`, and inspect the result in the editor before saving. Use the existing Unity connector for Game view capture, Play Mode and project-level operations.

### Example

Pass the following as the `args` of `batch` in a scratch scene. Distances are metres. The room origin is the centre of its floor. The opening is on the negative Z wall. Step numbers start at zero.

```json
{
  "steps": [
    {"tool":"room_create","args":{"size":[8,3,8],"doorWidth":1.3,"archHeight":0.3}},
    {"tool":"block_create","args":{"target":"$0.model","shape":"stairs","position":[2,0.75,0],"size":[2,1.5,3],"steps":8}},
    {"tool":"model_rebuild","args":{"target":"$0.model"}},
    {"tool":"light_create","args":{"type":"point","position":[0,2.4,0],"range":7}}
  ]
}
```

Batch accepts up to 32 scene edits. A target, parent or Logic ID may refer to a previous step's ID, including `$0.blocks.0.target`. Nested batches and queries are excluded. An error rolls back changes recorded through Unity Undo. File writes, generated assets and third-party side effects can survive Undo. The bridge does not explicitly save your scenes.

## New in 1.0.0

### Generate a single-floor level

1. Use layout_plan with the args below. The position is room 0's floor centre. A repeatable seed controls the grid and links. Use branching for a spread-out plan, compact for clustered rooms or linear for a straight run. The planner uses up to the requested number of extra loops when adjacent rooms are available. A straight run has no extra loops.
2. Review diagram, rooms, spawn and overlaps. A collider's world bounds can conservatively block a site even when its actual shape is clear. Move the origin and request another plan if needed. Use layout_route with the same specification for a shortest route to the most distant room, or set startRoom and endRoom for custom endpoints. Room IDs start at zero.
3. Pass the returned specification fields together with token to layout_build. Add optional floorMaterial, wallMaterial, roofMaterial and fallback material asset paths. The scene-specific token must be fresh. The build creates a new model and rebuilds once, then samples each corridor both ways for a 1.8 m tall player with 0.35 m radius. A failed check rolls back the Undo group.
4. After edits, run layout_verify with the original specification and optional playerHeight and radius. It checks the active physics scene at the planned coordinates. It does not track a model that you moved. Test movement in Play Mode for runtime assurance.
5. The build leaves existing player references alone. To place or move one deliberately, use spawn_set with the returned spawn position and yaw plus snapToGround true. Inspect the result with spawn_inspect and level_validate.

```json
{
  "position":[100,0,0],
  "seed":42,
  "style":"branching",
  "rooms":9,
  "loops":2,
  "roomSize":8,
  "corridorLength":4,
  "width":2.5,
  "height":3,
  "thickness":0.2,
  "ceiling":false
}
```

Use 2 to 20 rooms. The single-floor layout builder makes square rooms, level corridors and full-height openings. It does not automatically furnish rooms, add moving doors, install a runtime controller, or save the scene.

The test script `node tests/layouts.mjs "<project>" "<unsaved scene key>"` needs an empty disposable scene. It also places a Player Reference in that scene. Optional trailing arguments are an output file prefix, floor material path and wall material path. Use a fresh prefix. The test saves JSON and an isometric PNG when a prefix is supplied. Close the scratch scene without saving.

## Added in 0.9.0

### Automated Play Mode checks

Enter Play Mode in a disposable local scene. Read catalog and verify the scene key. These commands can trigger game saves via gameplay. They do not rewind gameplay.

1. Use play_player to check the CharacterController is grounded. Specify target for multiple controllers. The target selects the recording subject. Keyboard input goes to the game globally.
2. Call play_test with the args below at normal game speed. This records movement and sends a sequence through a temporary Unity keyboard. It uses game bindings and sends no OS keystrokes.
3. Poll play_input_status and play_report until both stop. Use play_check with `{"minJumps":1,"minLandings":1,"minRise":1,"grounded":true}`. Use play_logic to inspect live controls and moving objects. play_use taps the control in the player's view through RAPTOR's local host.

```json
{
  "sequence": [
    {"seconds":0.34,"keys":["D"]},
    {"seconds":0.25,"keys":["W"]},
    {"seconds":0.16,"keys":["W","Space"]},
    {"seconds":1.4,"keys":["W"]},
    {"seconds":0.25,"keys":[]}
  ],
  "settle":0.4
}
```

Use play_record and play_stop for separate measurements. Use play_input and play_input_stop for input alone. play_cancel ends both. Supported keys are W, A, S, D, Space, LeftShift, LeftCtrl and E. The limit is 32 steps and 30 seconds total. Input uses wall time. Recording uses game time. A jump is a grounded-to-airborne upward transition. Blocked time requires side contact and little horizontal movement. External forces and teleports can affect these estimates.

### Reproducing the movement test

Use `node tests/play.mjs "<project>" "<scene key>" "<new report path>"` after entering Play Mode in the following dedicated test scene. The last argument is optional.

At 90 fps use a +Z-facing QA Walker with a 1.8 m CharacterController, radius 0.35 m, centre Y 0.9, camera at 1.6 m and a 1.35 m jump. Start at the origin on a flat floor. Place a 0.5 m thick wall centred at Z 5. Set up a switch at [0,1.6,1.5] linked to a door at [6,1,1] with delta [2,0,0]. Place a trigger at [2,1,3] of size [3,3,5] linked to a lift at [10,0.25,0] with height 2. Use default control names and bindings. The project-specific walker and commercial assets are excluded.

## Added in 0.8.0

Inspect the active scene with atmosphere_inspect, sun_inventory, reflection_inventory and volume_inventory before changing lighting. The sun field identifies an explicit assignment. The effectiveSun field can still identify a directional light after the assignment is cleared. The following batch creates and assigns a directional light, sets a gradient ambient sky and enables linear fog. It changes scene settings. Run it in a scratch scene first.

```json
{
  "steps": [
    {"tool":"sun_create","args":{"name":"Morning Sun","rotation":[25,115,0],"color":"#FFE6C6","intensity":1.4,"shadows":"soft"}},
    {"tool":"sun_assign","args":{"target":"$0.light.id"}},
    {"tool":"ambient_edit","args":{"mode":"trilight","skyColor":"#B3CDDC","equatorColor":"#969EA0","groundColor":"#534C4A"}},
    {"tool":"fog_edit","args":{"enabled":true,"mode":"linear","color":"#C9D9E1","start":15,"end":110}}
  ]
}
```

Use skybox_set with the material path of an existing Unity Skybox/ shader material. Passing clear:true instead removes the assignment. Camera background settings and RAPTOR-specific sky surfaces may affect visibility. Ambient sky lighting may need a lighting update. Model checkpoints do not capture lighting.

Reflection probes are created in baked mode. Use reflection_edit to set their influence volume, blend and texture resolution. Use the Unity lighting workflow for scene baking. Individual probe texture rendering is separate.

Use volume_profile to inspect a shared VolumeProfile asset. Use volume_create to add a global scene volume on the Default layer. volume_edit can change the assigned profile, priority, weight and enabled state. These tools leave shared profile contents intact. Camera volume masks and post-processing settings determine the rendered effect.

To run the fixture, pass an empty disposable scene and existing profile and skybox paths to `node tests/atmosphere.mjs "<project>" "<unsaved scene key>" "<volume profile path>" "<skybox material path>"`. Close the scene without saving.

## Added in 0.7.0

### Sliding door with a switch

Pass these args to batch in an empty disposable scene. Coordinates and movement are in metres. The moving block must be an active standalone editable mesh block. Converting it reparents its geometry into a RAPTOR moving assembly. Use the returned mover target for mover_inspect or mover_edit, and its logicId for switches and triggers. The switch is a plain cube.

```json
{
  "steps": [
    {"tool":"block_create","args":{"position":[0,1,0],"size":[2,2,0.3]}},
    {"tool":"door_setup","args":{"target":"$0.target","delta":[2,0,0]}},
    {"tool":"logic_switch_create","args":{"mover":"$1.logicId","position":[-1.5,1,0],"prompt":"Open","seconds":1.2}}
  ]
}
```

### Lift with a trigger

```json
{
  "steps": [
    {"tool":"block_create","args":{"position":[8,0.25,0],"size":[3,0.5,3]}},
    {"tool":"elevator_setup","args":{"target":"$0.target","height":4}},
    {"tool":"logic_trigger_create","args":{"mover":"$1.logicId","position":[8,3,0],"size":[3,6,3],"seconds":2}}
  ]
}
```

The trigger is stationary. Size its volume to cover the ride if leaving the platform should return it to the start. The first occupant commands the end and the last exit commands the start. Test travel clearance, controls and timing in Play Mode. Setup does not add a player, surrounding walls or a destination floor.

### Logic checks and portable blueprints

Use logic_compile to inspect the native compiler's problems, disabled nodes and program hash. Use logic_references for direct node and pin destinations in the active scene. Dynamic references are outside its scope. Both accept logicId or target and neither executes the graph.

- Use blueprint_create with a standalone owner's logicId and a new path such as `Assets/MyInteraction.asset`. The destination folder must exist. Export creates a persistent asset outside scene Undo and cannot run inside batch. The original stays independent.
- Use blueprint_apply with the returned guid and an empty matching owner. Use blueprint_instances to confirm the link. Use blueprint_detach with that guid to make the copy independently editable. Existing files and populated graphs are protected. Direct scene object links are unsuitable for portable templates.
- Run `node tests/gameplay.mjs "<project>" "<unsaved scene key>"` in an empty disposable scene. Appending a fresh Unity asset path enables the optional blueprint test and leaves that asset for review. Close the scratch scene without saving.

## Added in 0.6.0

### Inspect and swap materials

Use `material_palette` on a block or a model root to count its face assignments and find missing material bindings. Use `material_inspect` with the returned material path for texture dimensions, shader properties, tiling and offsets.

For simultaneous swaps, send the following args to `material_plan` after substituting your target and material paths. Inspect the face counts, then pass the same args plus the returned token to `material_apply`. Each original face changes once. This edits scene assignments and leaves source material assets untouched.

```json
{
  "target":"<model ID>",
  "mappings":[
    {"source":"Assets/Materials/Blue.mat","material":"Assets/Materials/Red.mat"},
    {"source":"Assets/Materials/Red.mat","material":"Assets/Materials/Blue.mat"}
  ]
}
```

### Paint by orientation and align textures

Use `surface_preview` with a block target and floor, wall, ceiling or slope as category. Review the selected face IDs. Pass the same target and category with revision, selection, count as expectedFaces and a material asset path to `surface_paint`. Classification uses world normals. An upward-facing tabletop also qualifies as a floor.

Use `uv_project` on selected face IDs with the same world origin, axis, rotation, offset and tileSize across neighboring blocks. A tileSize of 2 means one texture repeat every two metres along the projection plane. Use axis y for horizontal surfaces. Read `uv_inspect` for equivalent density assuming a square texture. The estimate excludes shader tiling and is most useful for planar faces. Reproject after moving a block if you want its texture realigned with neighboring geometry.

In a fresh disposable empty scene, run `node tests/materials.mjs "<project>" "<unsaved scene key>" "<material A path>" "<material B path>"` with two distinct Unity material asset paths.

## Added in 0.5.0

Read [the two-round test report](QA.md) for fixed failure cases and remaining limitations.

- Build a curved wall with `curved_wall` or rising solid wedges with `spiral_stairs`. The position is the centre of the circle at floor height. For example, use `{"position":[0,0,0],"radius":3,"width":1.5,"height":3,"sweep":270,"steps":18}` for a three-quarter turn staircase. Inspect the rise and tread depth and test traversal in Play Mode.
- Use `level_views` for one PNG with isometric, top, front and side views. Optionally specify a model target and even width and height from 128 to 1024.
- Before editing, pass a model or block target to `checkpoint_create`. Keep the returned checkpoint ID. Use `checkpoint_list` to find recent captures. Pass target and checkpoint to `checkpoint_diff` and inspect changes before calling `checkpoint_restore` with the same fields.

### Checkpoint limits

Checkpoints are temporary. The editor retains up to eight across scenes and loses them on script reload or restart. Capture supports active editable mesh blocks without modifiers, links or legacy data. A checkpoint stores the local transforms, packed mesh, materials and selected mesh settings of existing blocks. Restore does not remove additions. Missing or reparented original blocks prevent restoration. The model root, hierarchy, props, Logic, and assets are outside its scope. Keep normal project backups.

Run `node tests/builders.mjs "<project>" "<unsaved scene key>"` in an empty disposable scene. Optionally append a new PNG output path for the preview.

## Added in 0.4.0

Use bridge_create for a level deck and two rails, ramp_create for a rising wedge and wall_path for a chain of right-angle walls. Coordinates run along the top of the deck or ramp and along the bottom of a wall. Measurements use metres. Read object_bounds and object_gap for world-axis bounding boxes. The box gap is an estimate of object separation. Use face_measure for the area and perimeter of a selected editable face.

Use blueprint_catalog to find saved RAPTOR Logic blueprints. Pass a guid to blueprint_inspect to read the graph. Use blueprint_instances to check the link state of Logic objects in the active scene. These three commands are read-only.

Use query_batch for up to 12 reads in one editor call. For example, the following args compare a direct walk with a search for a detour.

```json
{
  "steps": [
    {"tool":"level_walk","args":{"points":[[0,0,0],[6,0,0]]}},
    {"tool":"level_route","args":{"from":[0,0,0],"to":[6,0,0],"margin":3}}
  ]
}
```

The route search samples up to 4096 cells on one floor, using four directions. A failed search means no route was found within that grid. Adjust spacing or margin if needed. The output map uses A and B for endpoints and * for the route. Validate in Play Mode. A query batch excludes previews, UI commands, nested batches and edits.

## Added in 0.3.0

- Use block_array and block_radial to repeat an editable block. Count includes the original. Use block_align to position the minimum, centre or maximum of its bounds.
- Use light_inventory to find editable lights, light_settings to adjust their shadows and spot properties, and light_bake_check to review the active scene before baking. This check does not launch the baker.
- Duplicate Logic nodes without wires. Update existing timers, variables and comments using the record IDs from logic_inspect.
- Check a walk with level_walk and map nearby standing space with level_grid. For example, pass `{"position":[0,0,0],"side":11,"spacing":0.5}` to level_grid at a floor centred on the origin. Rows go toward positive Z and columns toward positive X. A dot marks standing space, G missing ground, X an obstruction and S a steep slope.

Walk checks use a sampled floor ray and a capsule sweep between samples. The supplied points represent expected feet positions. Very narrow gaps can fall between samples, and stairs or slopes may block a straight capsule sweep even when a character controller can climb them. Verify movement in Play Mode.

## Added in 0.2.0

- Build right-angle hallways, repeat props and replace a material after checking its face count.
- Cut blocks, split edges and faces, inset faces, bevel edges and vertices, and adjust smoothing and subdivision. Read fresh geometry after each topology change.
- Inspect a PNG with level_preview, check a sight line with level_trace and sweep a player capsule along a path with level_clearance. These checks complement a Play Mode test.
- Create a standalone Logic brain, add and position nodes, wire pins, set inputs, and add variables, timers and comments. Use logic_catalog to discover pin IDs. See tests/advanced.mjs for a working event and delay example.

## Another Unity project

Tested on Windows with Unity 6000.7.0f1, URP, RAPTOR 1.1.0, Unity Pipeline 1.1.0, Newtonsoft JSON 3.2.2 and Node 26. Use a recent Node LTS supporting ECMAScript modules. The package declares Unity Pipeline, Render Pipelines Core 17.7.0, Input System 6.7.0 and JSON dependencies. You need Unity CLI and the RAPTOR assemblies including RaptorLogic.Core, Raptor.Logic.Runtime and Raptor.Logic.Editor with their original GUIDs. RAPTOR and any paid content are excluded.

Keep this directory in a stable location. With RAPTOR imported under Assets/RAPTOR, run from PowerShell in this directory.

```powershell
.\install.ps1 -Project "D:\Unity\My Project"
```

On another machine, add `-RegisterCodex` once. It creates one global stdio entry using the absolute Node and server paths. Existing entries and package folders are left alone. The script supports `-WhatIf`. Open or refresh Unity and wait for package resolution. Restart Codex after first registration. The server reads the live Unity process list for every call. There is no extra listening port. Override the CLI executable with RAPTOR_UNITY_CLI if necessary.

You can also use Unity Package Manager's install-from-disk action on `package/package.json` for a shared development copy. Use only one installation per project.

## Testing

```powershell
node tests/smoke.mjs "D:\Unity\My Project"
```

This checks MCP initialization, schema inventory, editor reads and two refused writes. The scene mismatch check intentionally targets an invalid scene. To exercise edits, open an empty, unsaved disposable scene and pass its exact key from catalog. The room test leaves its fixture there for review. Close the scratch scene without saving when finished.

```powershell
node tests/room.mjs "D:\Unity\My Project" "unsaved-REPLACE_WITH_SCENE_HANDLE"
```

The room fixture tests the default Unity or Live light backend. Specialized third-party backends may reject light edits.

Run the advanced tests in a separate empty unsaved scene. To include material replacement and prop placement, append a PNG output path, two different material asset paths and a prop asset path, in that order. Use a new output filename.

```powershell
node tests/advanced.mjs "D:\Unity\My Project" "unsaved-REPLACE_WITH_SCENE_HANDLE"
```

Run `node tests/expansion.mjs "<project>" "<unsaved scene key>"` in another empty disposable scene for the 0.3 checks.

Run `node tests/routes.mjs "<project>" "<unsaved scene key>"` in a new empty scene to check the 0.4 tools. Blueprint inspection runs if there is an asset in the project.

For an upgrade, back up the previous embedded package outside the Unity project and replace it with this release's package folder under Packages/com.jayden.raptor-mcp. Keep the registered server directory in sync with the package. Restart Codex to reload the tools.

## Maintenance

- [Command reference](COMMANDS.md) lists inputs and edit status.
- [Architecture and troubleshooting](MAINTENANCE.md) maps the code and describes tested limits.
- [RAPTOR API](https://raptoreditor.com/documentation/api/) and [module writing](https://raptoreditor.com/documentation/api/writing-a-module/) describe supported integration points.

To disconnect, use `codex mcp remove raptor`. The Unity package can be removed independently. It contains editor code only. Scenes created with it continue to rely on RAPTOR and any assets they reference.


