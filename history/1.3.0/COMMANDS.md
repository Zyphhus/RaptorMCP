# RAPTOR command reference

Use projects to list open editors and catalog to get the active scene key. All tool inputs below go inside args. Pass project and scene alongside args for edits and UI actions. IDs are strings. Geometry measurements are in metres.

## Verification on Unity 6000.7.0f1 and RAPTOR 1.1.0

The table records at least one tested case per editor operation through version 1.3. Each result covers only the exercised case. Two MCP discovery tools and two offline recovery tools are separate.

The 0.2 scratch scene covered a 27 m corridor route, a blocked sight line, PNG output, replacement of 54 material faces, an array of three props, block editing and Logic graph authoring. The original inventory matched after cleanup. Gameplay was not tested.

The 0.3 checks covered floor support, a gap, a clearance grid, linear and radial copies, bounds alignment, spotlight settings, bake diagnostics, Logic record edits and node duplication.

The 0.4 tests covered structure collision, face and bounds measurements, a route around a wall, a blocked search, read-only batches, an empty temporary blueprint and a standalone Logic owner. Linked or modified blueprint copies were not exercised.

The 0.5 checks covered both QA rounds, curved wall and spiral stair collision, four-view PNG output and restoring a checkpoint while keeping later additions. See [QA.md](QA.md).

The 0.6 checks covered palette inspection, orientation-based painting, stale selections, UV alignment on adjacent cubes, UV density and simultaneous swaps. The scene inventory matched after cleanup.

The 0.7 tests exercised native moving parts, graph compilation, link targets and blueprint export, application and detachment. Runtime movement and player interaction still require Play Mode.

The 0.8 tests exercised scene lighting, fog rollback, skybox and sun assignment, reflection probe properties and shared volume profiles. That round excluded baked output and Play Mode visuals.

The 0.9 tests exercised movement, jumping, collision, switch and trigger interactions, reports, checks and cancellation in a separate running project.

The 1.0 tests covered three grid styles, repeatability, site conflicts, routes, blocked passage detection and a separate player reference placement.

The 1.0.1 tests included all six earlier Suite gaps. The 1.1.0 tests covered new commands, including a Unity lighting bake in an isolated project. See [QA.md](QA.md) for scope.

The 1.2 tests covered grouping, linked copies, topology, diagonal removal and block snapping.

For project_backup and project_recover, see [recovery](RECOVERY.md). Native dispatch does not certify each underlying action.

| Tool | Effect | Live check | Usage |
| --- | --- | --- | --- |
| `ambient_edit` | Edit | Passed | Change ambient lighting. mode flat/trilight/skybox. Use skyColor for flat color or upper hemisphere, equatorColor and groundColor for gradient, intensity 0..8 for skybox. |
| `atmosphere_inspect` | Read | Passed | Read active scene fog, ambient colors, ambient intensity, skybox material and assigned sun and effectiveSun. Colors are #RRGGBB. |
| `batch` | Edit | Passed | Apply up to 32 scene edits under one Undo group. steps array of {tool,args}. Reference previous outputs via members, reference, target, parent or Logic IDs like $0.model, $1.target, $2.light.id. No nesting, UI or reads. Rolls back Undo-recorded edits on failure. |
| `block_align` | Edit | Passed | Move target along world axis x, y or z until its editable mesh bounds anchor (min, center or max, default min) lies at signed world coordinate distance in metres. Rebuilds the model. |
| `block_align_plane` | Edit | Passed | Place target block pivot at world point and orient local Y along normal and local Z along tangent direction. Optional revision. Does not change the editor grid. |
| `block_array` | Edit | Passed | Repeat a standalone editable target block along world delta [x,y,z] metres per step. count 2..64 includes the source. Returns items in order, each with target. Rebuilds once. |
| `block_create` | Edit | Passed | Create an editable RAPTOR block. Optional target model (else new), name, position world centre [x,y,z], rotation world Euler degrees, size [width,height,depth] metres, material asset path. shape box (default), stairs (+Z ascent, steps 2..64), or doorway (opening along Z, doorWidth, doorHeight, archHeight). |
| `block_cut` | Edit | Passed | Plane-cut target block at local point [x,y,z] metres (default origin) with required normal [x,y,z]. keep=both adds edges, positive/negative keeps that half capped, split creates two capped blocks. Optional material path on caps. Requery geometry after cutting. |
| `block_detail` | Edit | Passed | Adjust target RAPTOR block smoothing angle in degrees (smoothing 0..180) or non-destructive subdivision level (subdivision 0..5). Rebuilds the model. |
| `block_duplicate` | Edit | Passed | Copy a standalone target block within its model, optionally name, position or delta (world, default 1m along X), rotation (world Euler), scale (local absolute). Rebuilds the model. |
| `block_edit` | Edit | Passed | Move one vertex or all vertices of a face of a target block. Pass vertex or face index from block_geometry and local delta [x,y,z] metres. Optional revision guard. |
| `block_freeze` | Edit | Passed | Bake standalone block local rotation and positive scale into geometry. Preserve pivot, world vertices and face UVs. Optional revision. Rebuilds model. |
| `block_geometry` | Read | Passed | Read local metre vertices, face handles, centres, normals and materials of target RAPTOR block. Optional offset (default 0) and limit (default 128, max 512) page both lists. |
| `block_linked_copy` | Edit | Passed | Create a linked sibling of a standalone target block. Optional name, revision and world position or delta (default 1m right). Native RAPTOR syncs geometry. Make unique before MCP mesh edits. |
| `block_links` | Read | Passed | Inspect native instance membership of target block within its outermost RAPTOR model. An empty group has no members. |
| `block_make_unique` | Edit | Passed | Detach target block from native linked instances. For a pair, releases both blocks to avoid orphan links. Optional revision guard. |
| `block_mirror` | Edit | Passed | Create a reflected standalone sibling across a world plane through point with nonzero normal. Required target, point and normal. Optional name and revision. Retains UV values per vertex. Check placement for overlaps. |
| `block_origin` | Edit | Passed | Move standalone block pivot to local bounds centre by default, or supply world position, local vertex index or reference object ID for its pivot. Keeps world geometry. Optional revision. Rebuilds model. |
| `block_radial` | Edit | Passed | Repeat a standalone editable target block around the world Y axis through pivot [x,y,z]. count 2..64 includes source. Optional signed yawStep in degrees per copy, default 360/count. Rotates each copy with the pattern. Rebuilds once. |
| `block_rotate_to` | Edit | Passed | Match target block world orientation to reference object ID or path, preserving pivot and scale. Optional revision. |
| `block_snap` | Edit | Passed | Translate target using its pivot or vertex from block_geometry. Destination is world grid (optional spacing and origin, default RAPTOR draw step), world point, or another block reference with optional referenceVertex. axes is a subset of xyz. Optional revision and referenceRevision. Rebuilds the model when moved. |
| `block_snap_preview` | Read | Passed | Preview only. Translate target using its pivot or vertex from block_geometry. Destination is world grid (optional spacing and origin, default RAPTOR draw step), world point, or another block reference with optional referenceVertex. axes is a subset of xyz. Optional revision and referenceRevision. |
| `block_topology` | Read | Passed | Inspect a block cage by target and optional revision. Counts edge incidence, winding conflicts, isolated vertices and triangulation problems. Reports up to 32 suspect edges. Does not check self-intersections. |
| `block_transform` | Edit | Passed | Move/rotate/scale target block. Supply position (world) or delta (world), rotation (world Euler), or scale (absolute positive local xyz). Each vector is [x,y,z]. Rebuilds the model. |
| `blueprint_apply` | Edit | Passed | Copy a current blueprint by guid to a completely empty standalone owner by target or logicId. Brain type must match. Links the new copy, preserving its Logic ID. Does not replace existing content. |
| `blueprint_catalog` | Read | Passed | List RAPTOR Logic blueprint assets and active-scene copy counts. Optional search by title or path, offset and limit (1..100). |
| `blueprint_create` | Edit | Passed | Export standalone Logic by target or logicId into a new .asset under an existing Assets folder. Use simple names. Leaves the source unlinked. Native self references become portable. External scene references are rejected. File creation persists outside Undo and cannot be batched. |
| `blueprint_detach` | Edit | Passed | Make one linked Logic instance independently editable without changing the asset or graph. Supply logicId or target and its current blueprint guid. |
| `blueprint_inspect` | Read | Passed | Read one RAPTOR Logic blueprint asset by guid from blueprint_catalog. Optional offset and limit (1..100) apply to each graph list. |
| `blueprint_instances` | Read | Passed | Classify active-scene Logic objects, including inactive objects, as Linked, Modified, Missing or OneOff. behind flags stale linked copies. Optional guid filter, logicId or target, offset and limit. |
| `blueprint_place` | Edit | Passed | Create a new linked Logic instance by guid at world position. Optional name. Copies portable Logic and capabilities, not meshes or external host components. |
| `bridge_create` | Edit | Passed | Build a horizontal deck with two solid side rails. from and to are world top-surface centreline endpoints. Clear width 3, rail height 1.1, thickness .2 by default. Optional target model, material and wallMaterial for rails. |
| `building_build` | Edit | Passed | Build one editable model. Supply building_plan specification and token. Optional material, floorMaterial, wallMaterial and furnitureMaterial. Reject occupied sites and roll back failed route or stair probes. |
| `building_plan` | Read | Passed | Preview a 12.4 m square building at position (ground-floor centre). 2..5 storeys at 3.2 m intervals. style mixed, workshop, lounge or empty. Entrance faces -Z. Suggests a spawn only. |
| `building_verify` | Read | Passed | Repeat building_plan specification to check walk lanes, landing support and stair clearance in current scene. Edit-time estimates for a 1.8 m tall, .35 m radius player with .2 m steps. |
| `checkpoint_create` | Editor action | Passed | Capture a mesh model's editable blocks in memory. Supply target model or block. Keeps up to 8 checkpoints until reload. No scene file is saved. Excludes modified, linked and legacy blocks. |
| `checkpoint_diff` | Read | Passed | Compare a model to a checkpoint by target and checkpoint ID. Reports added, missing and changed blocks. |
| `checkpoint_list` | Read | Passed | List temporary checkpoints in this active scene. |
| `checkpoint_restore` | Edit | Passed | Restore existing blocks from checkpoint on target model. Preserves later additions. Rejects missing or reparented blocks. Does not restore Logic, props, model transform or assets. Rebuilds with Undo. |
| `curved_wall` | Edit | Passed | Build an arc of editable wall sections. position is the world base centre of the circle. Centreline radius 4, thickness .2, height 3 metres. yaw starts at +Z, positive sweep turns toward +X (default 90 degrees, maximum one turn). segments 1..64, at most 45 degrees each. |
| `door_setup` | Edit | Passed | Convert one editable block target into a sliding door with a world delta [x,y,z] in metres. Optional revision. Returns mover target and logicId. Connect object.moveTo to drive it. |
| `edge_arch` | Edit | Passed | Bow one exterior right-angle box edge outward into a circular arc in block-local space. Supply target, edge [v0,v1], height in local metres up to half span. Optional segments 2..24, revision, perpendicular outward direction (default corner bisector). Requires two rectangular faces. Rebuild afterward. |
| `edge_bevel` | Edit | Passed | Round a target block edge [vertexA,vertexB] from block_geometry. distance local metres, segments 1..12 (default 2), profile 0..1 (default 0.5), optional revision. |
| `edge_bridge` | Edit | Passed | Bridge two distinct open edges (edge and vertices) on different faces of one block. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `edge_collapse` | Edit | Passed | Merge connected vertices at their midpoint by collapsing edge. Use only on closed cages. Check resulting shape for intersections. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `edge_dissolve` | Edit | Passed | Merge two coplanar triangles into one convex quad. Supply target, edge [vertex,vertex] and optional revision from block_geometry. Material and shared UV coordinates must match. Rebuild the model afterward. |
| `edge_normals` | Edit | Passed | Set smoothing mode default, hard or soft for a shared edge. Rendered smoothing also depends on block settings. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `edge_snap` | Edit | Passed | Rotate and translate target block so ordered edge [v0,v1] meets vertices [v0,v1] of reference block. Equal world lengths required. Optional revision and referenceRevision. No welding or scale change. |
| `edge_split` | Edit | Passed | Insert a vertex along target block edge [vertexA,vertexB] from block_geometry. fraction defaults to 0.5 and must be strictly between 0 and 1. Optional revision. |
| `elevator_setup` | Edit | Passed | Convert one editable block target into a lift moving vertically by signed height in metres. Optional revision. Returns mover target and logicId. Connect object.moveTo to drive it. |
| `entity_body` | Edit | Passed | Switch target RAPTOR entity to an offered body type via native providers. Use entity_inventory first. |
| `entity_box` | Edit | Passed | Create a static RAPTOR entity with a box collider at position. Optional size and name. |
| `entity_inventory` | Read | Passed | List active-scene RAPTOR entities including inactive objects, body types and colliders. Includes provider options and editor simulation status. Optional offset and limit (1..100). |
| `entity_settle` | Edit | Passed | Drop a target entity onto nearby collision with RAPTOR settle physics and keep its final pose. |
| `entity_simulate` | Edit | Passed | Run bounded editor physics on target entity for 1..400 fixed steps, default 60. keep defaults false and restores the original pose. |
| `face_extract` | Edit | Passed | Copy one face of a standalone target into an editable sibling block in place. Pass face index and optional revision, name and detach flag. Default detach=false leaves overlapping polygons until moved. detach=true opens the original at an interior face. Requery geometry. |
| `face_extrude` | Edit | Passed | Extrude target block face index by positive distance metres along local outward normal. Optional revision guard. Requery handles after editing. |
| `face_grid_cut` | Edit | Passed | Divide one planar convex quad into a rectangular grid. Supply target, face from block_geometry, cutsX and cutsY (0..16 interior cuts along the face's own two edge directions, at least one nonzero), optional revision. Requery geometry and rebuild model after editing. |
| `face_hide` | Edit | Passed | Hide face index in native mesh editing. Leaves topology intact. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `face_inset` | Edit | Passed | Inset target block face index. Positive distance in local metres, steps 0..8 extra rings (default 0), optional revision. MeshCore may clamp the width. |
| `face_material` | Edit | Passed | Set material asset path on target block face index or allFaces:true. Optional revision guard. |
| `face_measure` | Read | Passed | World-space RAPTOR face measurements from editable vertices. Supply target block, face index and optional revision. Area is square metres projected onto the face plane. Edge lengths and perimeter are metres. |
| `face_open` | Edit | Passed | Remove one interior face by face index to create a boundary loop. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `face_path_extrude` | Edit | Passed | Extrude a planar outer polygon by 2..17 cumulative block-local offsets in metres, points starting at [0,0,0]. Each segment must advance along the original face normal. Fixed orientation and cross-section. Supply target, face, points and optional revision. |
| `face_plane` | Read | Passed | Return world point, outward normal and tangent direction for a planar target block face. Supply face index and optional revision. Use with block_align_plane. |
| `face_split` | Edit | Passed | Connect two non-adjacent vertices on a convex target block face. Supply face index and vertices [a,b] from block_geometry. Optional revision. |
| `face_unhide_all` | Edit | Passed | Clear all hidden face flags on the target. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `face_uv` | Edit | Passed | Edit target block face UVs. Supply scale [u,v] multiplier, rotation degrees CCW about face UV centroid, offset [u,v] texture repeats. Optional fit:true normalizes bounds first. Optional revision guard. |
| `floor_probe` | Read | Passed | Probe a walkable capsule at world position [x,y,z] near feet. Optional radius, height, maxDrop. Checks floor and clearance in Edit Mode. |
| `fog_edit` | Edit | Passed | Change scene fog. Optional enabled, color #RRGGBB, mode linear/exp/exp2, density 0..1, start and end distances in metres. Does not affect volumetric fog. |
| `furnish_build` | Edit | Passed | Repeat furnish_plan specification and token. Optional material. Places furniture in its own editable model and checks the centre aisle. |
| `furnish_plan` | Read | Passed | Preview editable block furniture for a vacant 5 x 6 m floor zone centred on position. Style workshop (default) or lounge. Reserves a central path along Z. Checks support and obstacles. |
| `group_create` | Edit | Passed | Create a named RAPTOR group from members (2..64 distinct sibling block or group IDs/paths) and name. Uses hierarchy order and the first member's slot. Returns target group ID. |
| `group_inspect` | Read | Passed | Read a RAPTOR group's target, model, parent, operation and direct members in hierarchy order. |
| `group_ungroup` | Edit | Passed | Remove an ordinary additive RAPTOR group by target group ID. Promote 1..64 sibling blocks or groups at its slot, preserving world transforms. |
| `hallway_create` | Edit | Passed | Build a level corridor with editable walls and open ends. points: 2–17 world [x,y,z] positions on the floor centreline, right-angle bends on the same level. Optional target model, width, height, thickness, ceiling, material, floorMaterial, wallMaterial. |
| `hole_fill` | Edit | Passed | Cap a boundary loop containing edge using the adjacent material and native grid UVs. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `hotspot_catalog` | Read | Passed | List local RAPTOR hotspot sheets by search, offset and limit (1..100). Pass guid to list that sheet's patches. |
| `hotspot_create` | Asset write | Passed | Create a new regular RAPTOR hotspot sheet in Assets/RaptorSheets. Pass name, material, rows and columns (1..16), confirm=true. Refuses existing material sheets. |
| `hotspot_fit` | Edit | Passed | Fit one sheet patch to a face or each of faces independently using current UV bounds. Pass guid, patch (zero-based), target, face or faces and optional revision. Writes static UVs without procedural locks. |
| `layout_build` | Edit | Passed | Create editable rooms and corridors in a new RAPTOR model. Repeat layout_plan args and token. Optional material, floorMaterial, wallMaterial, roofMaterial. Refuses solid overlaps. Checks every passage and rolls back on failure. Does not place a player. |
| `layout_plan` | Read | Passed | Preview a seeded single-floor layout at position (room 0 floor centre). style compact/branching/linear, rooms 2..20, seed, loops, roomSize, corridorLength, width, height, thickness, ceiling. Returns token, approximate solid overlaps, room IDs, links and suggested spawn. No edits. |
| `layout_route` | Read | Passed | Repeat layout_plan arguments and optional integer startRoom/endRoom to find the shortest planned route. Defaults to room 0 and the farthest room. Returns world feet points for level_walk. Does not test physics. |
| `layout_verify` | Read | Passed | Repeat layout_plan arguments to test all expected centre-to-centre paths against active scene physics. Optional radius and playerHeight. Checks current walkability, not model identity. |
| `level_clearance` | Read | Passed | Sweep an upright player capsule along points (2–128 world feet [x,y,z]). Optional radius (0.35), height (1.8), skin (0.02), includeControllers (false). Reports first solid obstacle. Does not check floor support, stepping or navigation. |
| `level_grid` | Read | Passed | Map standing clearance around position [x,y,z] in rows toward +Z, columns toward +X. Odd side 1..41 (default 11), spacing .5. Same floor settings as level_walk. No connectivity test. |
| `level_inspect` | Read | Passed | Inventory active scene objects including inactive ones. Optional kind (all, model, block, light, prop, spawn, camera, controller), search (path substring), offset, limit (default 100, max 500). IDs identify GameObjects. |
| `level_preview` | Read | Passed | PNG preview of the active scene. Optional target ID/path frames its rendered subtree in context, view iso/top/front/side (orthographic); position [x,y,z] instead uses perspective and optional lookAt [x,y,z] and vertical fov 20–110. Width and height keys width,height 64–1024. studio bool defaults to true for inspection lights. Requires graphics and built meshes. |
| `level_route` | Read | Passed | Find a four-direction walking route around obstacles between from and to feet positions on one floor. Samples ground and sweeps a capsule. spacing .5 m, margin 3 m, max 4096 cells. Returns world points and a local map. Bounded estimate, no jumping. |
| `level_trace` | Read | Passed | Trace between world from and to [x,y,z] points against active-scene solid colliders. Optional radius 0–100 (default 0 = ray), includeControllers (default false). Returns clear and first hit. |
| `level_validate` | Read | Passed | Check active scene for missing scripts, missing model output/colliders/materials, multiple active controllers or audio listeners, duplicate markers and missing spawn support. Optional limit (max 500). |
| `level_views` | Read | Passed | Render one 2x2 PNG sheet, iso and top above front and side. Optional target frames its rendered subtree in context. Overall width and height must be even, 128..1024 (default 1024x768). studio defaults to true. Requires built meshes and graphics. |
| `level_walk` | Read | Passed | Sample 2..128 world feet points along a path. Checks floor support, slope, step height and capsule clearance. Returns first failure. Defaults spacing .25, maxStep .35, maxDrop .5, maxSlope 45 degrees, height 1.8, radius .35. Up to 2048 samples. Edit-time estimate. |
| `light_backends` | Read | Passed | Inspect registered RAPTOR light and bake providers, capabilities, active provider and bake status. Does not start a bake. |
| `light_bake_cancel` | Asset write | Passed | Cancel the current RAPTOR Unity bake, including one started manually. Requires confirm=true and a single loaded scene. Does not restore previous baked files. |
| `light_bake_check` | Read | Passed | Inspect active-scene Unity lights and static GI contributors. Returns potential issues for direct light baking. Does not check UVs, third-party bakers or other loaded scenes. Does not start a bake. |
| `light_bake_start` | Asset write | Passed | Start RAPTOR's Unity lightmapper on one clean saved scene. Writes lighting assets outside Undo. Only on explicit request with confirm=true. Poll light_backends for progress. No Bakery or automatic scene saving. |
| `light_create` | Edit | Passed | Place a RAPTOR light through the active backend. Required position [x,y,z]. Optional target (parent), name, preset (asset path) OR type (point/spot/area), rotation (Euler degrees), intensity, color (#RRGGBB), range, coneAngle. Unity backend defaults to baked. |
| `light_edit` | Edit | Passed | Edit an existing RAPTOR point/spot Live or Unity light by target. Optional position, rotation (world), color (#RRGGBB), intensity, range, coneAngle (spot only). Does not edit preset assets. |
| `light_inventory` | Read | Passed | Inspect active-scene Unity Light components, including inactive objects, backend, bake mode and shadow settings. Optional search (path substring), offset, limit. editable indicates support for light_settings. |
| `light_presets` | Read | Passed | List RAPTOR light preset asset paths and parameters. Optional search, offset and limit. |
| `light_settings` | Edit | Passed | Adjust a RAPTOR Live or Unity point/spot light by target. Supply at least one of enabled, shadows (none/hard/soft), strength (shadow strength 0..1), bounce (0..8), innerAngle (spot only, degrees up to outer cone). Use batch for multiple lights. Does not bake or change presets. |
| `logic_capabilities` | Read | Passed | Inspect all capability values, defaults and exposed per-object variable overrides by target or logicId. |
| `logic_capability_add` | Edit | Passed | Install kind through native RAPTOR on an existing unlinked non-brain owner by target or logicId. Native adapter restrictions apply. |
| `logic_capability_catalog` | Read | Passed | Search capability kinds, placement, prerequisites, typed scalar properties, ranges and choices. Optional kind, search, offset and limit. |
| `logic_capability_create` | Edit | Passed | Create an empty gameplay owner with one capability by kind and world position. Optional name. Native adapter restrictions apply. Does not supply missing host components. |
| `logic_capability_edit` | Edit | Passed | Change one scalar property of an unlinked owner by target or logicId, capability kind and pin ID. Supply typed value or clear:true to restore the default. |
| `logic_catalog` | Read | Passed | Inspect optional Logic node types, including input/output port IDs. Optional kind (exact), search (substring), ports bool, offset and limit (1-100). |
| `logic_comment_add` | Edit | Passed | Add graph comment. Provide logicId or target, text, optional x, y, width and height in graph units. Returns id. |
| `logic_comment_edit` | Edit | Passed | Edit a comment by record ID. Supply logicId or target and one or more of text, x, y, width, height in graph units. |
| `logic_compile` | Read | Passed | Compile a copy of one graph with RAPTOR's native compiler. Supply logicId or target, optional ticksPerSecond 1..240 (default 30). Returns hash, problems and disabled node IDs without running gameplay. |
| `logic_connect` | Edit | Passed | Create a validated wire without replacing existing inputs. Provide logicId or target, fromNode, fromPin, toNode and toPin. Returns id. |
| `logic_disconnect` | Edit | Passed | Remove one wire by wire ID and keep automatic nodes. Provide logicId or target and wire. |
| `logic_exposed_edit` | Edit | Passed | Override one exposed Object-scope variable per instance, including linked copies. Supply target or logicId, variable record ID and typed value or clear:true. Leaves the source graph unchanged. |
| `logic_inputs` | Read | Passed | Inspect resolved types, default values, current overrides, choices and limits. Provide logicId or target and node. |
| `logic_inspect` | Read | Passed | Read graph nodes, links, comments, variables and timers for one logicId or target. Optional offset and limit (1-100) page each list independently. |
| `logic_list` | Read | Passed | List active-scene RAPTOR Logic owners, including inactive objects, stable Logic IDs and graph counts. Optional offset and limit (1-100). |
| `logic_node_add` | Edit | Passed | Add a native node. Provide logicId or target, kind from logic_catalog, optional graph coordinates x, y, and nodeTarget (variable/timer ID, object logicId or message). Returns id. |
| `logic_node_arity` | Edit | Passed | Resize the repeated slots of a variable-width node. Supply logicId or target, node and integer arity. Remove connected wires and clear inline values on discarded slots first. |
| `logic_node_duplicate` | Edit | Passed | Copy a node with its target and inline values, without wires. Supply logicId or target, node ID and optional graph offset dx, dy (default 300, 0). Returns new id. |
| `logic_node_move` | Edit | Passed | Move one node by dx, dy in graph units. Provide logicId or target, node, dx and dy. |
| `logic_node_target` | Edit | Passed | Change a node reference. Provide logicId or target, node and nodeTarget (message, variable/timer ID or object logicId). |
| `logic_owner_create` | Edit | Passed | Create a standalone Logic brain with name and optional position [x,y,z], or add a Logic owner to an existing target. Optional displayName. Returns logicId. |
| `logic_record_remove` | Edit | Passed | Remove a standalone graph record by kind (node, comment, variable or timer) and record ID. Disconnect nodes first. Referenced variables and timers are refused. Supply logicId or target. |
| `logic_references` | Read | Passed | Inspect direct object links in node targets and inline Object pins for one Logic owner. Reports missing or ambiguous active-scene destinations. Excludes dynamic values and event routing. |
| `logic_set_input` | Edit | Passed | Set an unwired input/property. Provide logicId or target, node, pin, type (Number, Truth, Text, Chip, Object, Player, Team, Item), value. Use clear:true to restore its default. |
| `logic_switch_create` | Edit | Passed | Create a visible cube switch. Supply mover Logic ID and world centre position. Optional name, rotation, size, prompt, range in metres and seconds per move. Switching on sends the mover to end, off to start. |
| `logic_timer_add` | Edit | Passed | Declare a timer. Provide logicId or target, name, length in seconds, optional direction (Up/Down). Returns id. |
| `logic_timer_edit` | Edit | Passed | Edit timer by record ID. Supply logicId or target and one or more of name, length in seconds, direction (Up/Down). References retain their IDs. |
| `logic_trigger_create` | Edit | Passed | Create a player detection volume. Supply mover Logic ID and world centre position. Optional name, rotation, size (box dimensions, default 2 m each) and seconds per move. First entry drives to end, last exit to start. |
| `logic_validate` | Read | Passed | Run RAPTOR graph validation and ID checks against active scene only. Optional logicId or target filter, offset and limit (1-100) for issues. |
| `logic_variable_add` | Edit | Passed | Declare a variable. Provide logicId or target, name, type (Number, Truth, Text, Object, Player, Team), optional scope (Graph/Object/Level/Player) and value. Returns id. |
| `logic_variable_edit` | Edit | Passed | Edit variable by record ID. Supply logicId or target and one or more of name, value (initial value of existing type), shown, exposed. References retain their IDs. |
| `logic_wire_edit` | Edit | Passed | Edit an execution wire by ID. Supply logicId or target, wire and at least one of delay (seconds) or timesToFire (-1 unlimited, otherwise positive integer). Keeps any parameter. |
| `logic_wire_inspect` | Read | Passed | Read endpoints, timing and ordered graph-space knots by wire ID. Supply logicId or target and wire. |
| `logic_wire_knot` | Edit | Passed | Supply logicId or target, wire ID, action (add, move or remove) and zero-based index. Add and move require absolute x and y in graph units. Add inserts before index, or appends at knot count. |
| `material_apply` | Edit | Passed | Apply the exact target and mappings from material_plan with its token. Swaps use original assignments. Rejects stale plans. Rebuilds with Undo. |
| `material_catalog` | Read | Passed | Search material paths under Assets. Optional search substring, offset, limit (default 50, max 200). |
| `material_inspect` | Read | Passed | Read a Unity material asset by material path under Assets/ or Packages/. Reports shader, raw RGBA color properties, texture paths, dimensions, tiling and offsets. |
| `material_palette` | Read | Passed | Read RAPTOR material keys, bindings and face counts for a model or block target. Optional wholeModel, offset and limit (1..100). Missing faces count non-default keys without a bound material. Use material_inspect on an item path for shader properties. |
| `material_plan` | Read | Passed | Preview simultaneous material swaps for one block or model target. Supply mappings [{source,material}] with distinct source keys from material_usage or asset paths and replacement asset paths. Returns token and counts. Up to 16 rules and 64 affected blocks. |
| `material_replace` | Edit | Passed | Change matching faces in target block or model. source is a key from material_usage or a Unity asset path. material is the replacement asset path. Optional wholeModel, expectedFaces count guard. |
| `material_usage` | Read | Passed | Count faces by material on target block or entire model. Optional wholeModel true for a child. |
| `model_export` | Asset write | Passed | Write a static Unity prefab with generated mesh assets and colliders in Assets/RaptorExports. Requires target, fresh name and confirm=true. Outside Undo. |
| `model_export_check` | Read | Passed | Validate target model for native conforming mesh export. Returns sealing, T-junction and material diagnostics. |
| `model_rebuild` | Edit | Passed | Rebuild a RAPTOR mesh model from target model or child. Returns mesh and collider stats. |
| `model_save_as` | Asset write | Passed | Write editable prefab copy to a new local RAPTOR Models folder. Requires target, fresh name and confirm=true. Outside Undo. Check external asset dependencies separately. |
| `mover_edit` | Edit | Passed | Set a moving part owner target's end offset delta [x,y,z] in world metres. Leaves the rest pose and graph unchanged. |
| `mover_inspect` | Read | Passed | Read a moving part owner target, world start, world end, delta and collision hull count in Edit Mode. |
| `object_bounds` | Read | Passed | World axis-aligned bounds in metres. For a RAPTOR block or model uses editable vertices including inactive child blocks. For other objects uses child mesh renderer bounds. |
| `object_gap` | Read | Passed | Measure world axis-aligned bounds separation between target and other. Signed gap vector points toward other. Intersecting boxes do not prove mesh contact. Uses object_bounds sources. |
| `play_cancel` | Editor action | Passed | Stop both the current controller recording and virtual keyboard sequence. Does not rewind gameplay. |
| `play_check` | Read | Passed | Evaluate a completed movement recording. Supply any of minDistance, maxDistance (horizontal path), minRise, maxDrop (metres), minJumps, minLandings, maxBlocked (seconds), grounded (final). Returns observed values and failures. |
| `play_input` | Editor action | Passed | Play Mode only. Run 1..32 virtual keyboard steps in Unity. Each step has seconds (0.02..30) and keys (W,A,S,D,Space,LeftShift,LeftCtrl,E, or [] to release). Up to 30 seconds total. Drives current game bindings. Stops on scene changes or pause. |
| `play_input_status` | Read | Passed | Read virtual keyboard progress and stop reason. Index is zero-based and elapsed is measured in real seconds. |
| `play_input_stop` | Editor action | Passed | Release and remove this bridge's Unity test keyboard immediately. Leaves physical devices alone. |
| `play_logic` | Read | Passed | Play Mode only. Read RAPTOR local host status and active-scene Logic objects with world poses. isOn, occupied and moving are null when the corresponding live capability is absent. Optional offset and limit 1..100. |
| `play_player` | Read | Passed | Play Mode. Inspect active CharacterController position, velocity, grounded state and last movement collisions. Optional target defaults to the sole enabled controller. |
| `play_record` | Editor action | Passed | Play Mode. Begin one controller capture in the active scene. Optional target and seconds of game time (0.25..60, default 5). Overwrites the previous completed report. Stops after 120 real seconds. |
| `play_report` | Read | Passed | Play Mode. Read current or completed controller capture. Jumps are upward takeoffs. Blocked seconds estimate side collisions with little planar movement, not player intent. Reports up to 120 trace points. |
| `play_stop` | Editor action | Passed | Play Mode. Stop the active capture and return its report. Leaves input and gameplay unchanged. |
| `play_test` | Editor action | Passed | Start a movement recording and Unity virtual keyboard sequence together in unpaused Play Mode at normal time scale. Optional target controller and settle (0..5 seconds after input, default .4). Use play_report then play_check. |
| `play_use` | Editor action | Passed | Play Mode only. Tap the local RAPTOR host use button once for the control in the player's view. Requires a running, unpaused local host. No hold duration or target override. Read play_logic afterward for state. |
| `primitive_create` | Edit | Passed | Create a native editable cylinder, cone, sphere or quad. Required shape, optional target model, position (world centre), rotation (Euler degrees), size (local metres), material and name. sides 3..64 for cylinder/cone (default 16), 3..32 for sphere (default 8). Quad is single-sided with size [width,0,depth], default [1,0,1], no sides. Use rotation for vertical surfaces. Rebuild the model after editing. |
| `prism_create` | Edit | Passed | Create an editable solid convex polygon prism. points ordered [[x,z],...] 3..64 local metres without closing duplicate, height metres upward from position (world base anchor), optional Euler rotation, material, name, target model. |
| `prop_array` | Edit | Passed | Place count (1–64) linked prefabs along world step [x,y,z] from position. Supply path, optional rotation, yawStep degrees per item, scale, target parent, staticProp. |
| `prop_catalog` | Read | Passed | List available placeable prefab/model assets. Optional search (path substring), offset, limit (max 500). |
| `prop_place` | Edit | Passed | Place linked prefab or imported model. Required path (project asset), position [x,y,z]. Optional target (parent), rotation (world Euler XYZ degrees), scale (local XYZ), name, staticProp (RAPTOR marker; default false). |
| `query_batch` | Read | Passed | Run 1..12 read-only steps {tool,args} in order on the same active scene. No previews, edits, UI or nesting. |
| `ramp_create` | Edit | Passed | Create a solid editable wedge from low to high world surface points (from, to). Base level matches from. Optional width (3), material and target model. Returns slope in degrees. |
| `reflection_create` | Edit | Passed | Place a baked-mode reflection probe at world position [x,y,z]. Optional name, size [x,y,z] in metres, blendDistance in metres, resolution (power of two 16..2048), intensity 0..8, enabled and boxProjection. No bake or texture creation. |
| `reflection_edit` | Edit | Passed | Edit one active-scene probe target. Supply size, blendDistance, resolution, intensity, enabled or boxProjection. Keeps the transform, mode and texture assignment. Does not bake. |
| `reflection_inventory` | Read | Passed | List active-scene reflection probes, including inactive objects. Optional search by path, offset and limit. Shows texture assignment and influence volume, not bake freshness. |
| `room_create` | Edit | Passed | Create an editable room of RAPTOR blocks. position world floor centre, size interior [width,height,depth] metres, rotation Euler, thickness, ceiling bool, material asset path, target model optional. doorWidth > 0 adds a centred opening on -Z, optional doorHeight and archHeight. |
| `scene_recover` | Asset write | Passed | Copy named snapshot to a new scene under Assets/RaptorRecovered. Supply name and confirm=true. Does not open or overwrite scenes or restore external assets. |
| `scene_snapshot` | Asset write | Passed | Explicitly write current scene as a new copy under Assets/RaptorSnapshots. Supply fresh name and confirm=true. Does not change active scene path. Shared assets remain shared. |
| `skip_light_volume` | Edit | Passed | Set enabled=true to add the RAPTOR Skip Light Volume marker to target, false to remove it. |
| `skybox_set` | Edit | Passed | Assign a Unity Skybox/ shader material by material path or clear with clear:true. No material edits or rebake. |
| `spawn_inspect` | Read | Passed | Report active scene RAPTOR player references, world spawn poses and nearby ground hits. Optional maxDrop (default 3m). |
| `spawn_set` | Edit | Passed | Place or move RAPTOR Player Reference. Required world position [x,y,z] at feet. Optional yaw in degrees, snapToGround (default false), maxDrop (default 3m). RAPTOR can generate its marker assets on first use. |
| `spiral_stairs` | Edit | Passed | Build rising solid wedge steps anchored to the base floor. position is the world circle centre. Centreline radius 3, width 1.5 and total height 3 metres. yaw starts at +Z. Signed sweep defaults to 270 degrees, maximum one turn. steps 2..64. No rails. Check rise and tread before play. |
| `suite_action` | Editor action | Dispatch only | Dispatch one exact id from suite_actions with confirm=true. Native command may open dialogs, modify assets, or await input. Maintenance requires matching acknowledge=id. Requires one loaded scene. Verify outcome separately. |
| `suite_actions` | Read | Passed | List audited native RAPTOR command IDs and dispatch modes. Optional search. Interactive actions use current editor selection, tool, pane and pointer. |
| `suite_api` | Read | Passed | Search installed RAPTOR API symbols, signatures and source locations by search text, kind, assembly, offset and limit (1..100). Read only. |
| `suite_catalog` | Read | Passed | Find locally saved RAPTOR model prefabs in the active Models folder. Optional search text, offset, limit (1-100). |
| `suite_frame` | Editor action | Passed | Select and frame target in the RAPTOR scene view, falling back to Unity Scene view. UI change only. |
| `suite_free_spot` | Read | Passed | Find unoccupied room center using RAPTOR footprints. size [width,height,depth], optional position [x,y,z], step, tries and proposed name. |
| `suite_grid` | Read | Passed | Read RAPTOR requested, visual and effective grid spacing, lock state and presets in metres. |
| `suite_grid_step` | Editor action | Passed | Step the RAPTOR grid one preset larger or smaller. Pass action larger\|smaller and confirm=true. Changes editor preferences. |
| `suite_history` | Editor action | Passed | Perform one global Unity undo or redo, action undo\|redo and confirm=true. Affects the most recent editor change regardless of origin. Requires one loaded scene. |
| `suite_model_check` | Read | Passed | Read owning RAPTOR model output options, bake state, geometry counts and edit eligibility for target (optional, defaults to RAPTOR placement model). |
| `suite_model_load` | Edit | Passed | Load an editable model at origin using RAPTOR or select an already loaded model. Pass path from suite_catalog. Local storage only. |
| `suite_model_output` | Edit | Passed | Update target model output and rebuild with native undo. options is an object of booleans: generateCollider, mergeCoplanar, optimizeTopology, singleMeshBake. |
| `suite_modules` | Read | Passed | Inspect registered RAPTOR module status, extension tools and panel diagnostics. |
| `suite_open` | Editor action | Passed | Open or focus the RAPTOR editor window. UI change only. |
| `suite_pick` | Read | Passed | Raycast visible RAPTOR surfaces from world origin [x,y,z] along direction [x,y,z]. Returns closest occluder point and distance. No GPU or pointer required. |
| `suite_project` | Read | Passed | Inspect RAPTOR install and storage paths, player profile dimensions and playtest providers. Does not create folders. |
| `suite_reparent` | Edit | Passed | Move target to parent preserving world pose via RAPTOR hierarchy and Undo. parent:null explicitly means scene root. |
| `suite_reparent_check` | Read | Passed | Check RAPTOR hierarchy drop rules for target and parent. Use parent:null explicitly for scene root. |
| `suite_select` | Editor action | Passed | Select a scene object in Unity and RAPTOR. Requires target. UI change only. |
| `suite_shortcuts` | Read | Passed | Search RAPTOR commands and current Unity shortcut bindings. Optional search, offset and limit (1..100). Does not invoke or rebind shortcuts. |
| `suite_state` | Read | Passed | Inspect active RAPTOR window, panels, viewport, selection and default model without opening anything. |
| `suite_view` | Editor action | Passed | Set editor view pivot [x,y,z], optional rotation [pitch,yaw,roll] in degrees, size in metres and orthographic bool. Prefers RAPTOR window. UI only. |
| `sun_assign` | Edit | Passed | Assign the active scene directional light target as RenderSettings sun, or clear with clear:true. |
| `sun_create` | Edit | Passed | Create a native realtime directional light. Optional name, world rotation in degrees (default [50,-30,0]), color #RRGGBB, intensity (1), enabled, shadows none/hard/soft (soft), strength 0..1. Does not assign the environment sun or bake. |
| `sun_edit` | Edit | Passed | Edit one native directional light by target. Supply rotation in world degrees, color #RRGGBB, intensity, enabled, shadows none/hard/soft or strength 0..1. Preserves bake mode and color temperature. |
| `sun_inventory` | Read | Passed | Read active-scene directional lights, including inactive objects. Reports world ray direction, editable state and whether explicitly assigned as the environment sun. Optional search, offset, limit. |
| `surface_paint` | Edit | Passed | Paint the matching faces of one block. Supply target, category, material asset path and the latest surface_preview revision, selection and count as expectedFaces. Rejects stale selections. Preserves other faces. |
| `surface_preview` | Read | Passed | Find faces of one editable block by world normal. category floor (+Y), ceiling (-Y) or wall (horizontal normal) uses a 5 degree tolerance. slope covers the remaining inclined faces in either direction. Returns count, face IDs, materials, revision and selection token. |
| `uv_inspect` | Read | Passed | Measure UV area, bounds and equivalent repeatsPerMeter on 1..128 distinct faces of a target block. Optional revision and square resolution in pixels (default 1024) for estimated texelsPerMeter. Assumes planar faces and ignores material tiling. |
| `uv_project` | Edit | Passed | World planar UVs for 1..128 distinct faces on one editable block. Optional revision guard. axis auto uses the dominant normal per face. x projects ZY, y projects XZ, z projects XY. tileSize metres per repeat (1). Optional world origin, rotation degrees CCW and offset [u,v] repeats. Use the same settings across neighboring blocks. |
| `uv_weld` | Edit | Passed | Match UVs across edge. Specify fixed face index. Applies a similarity transform to its same-material neighbor only. Use target and optional revision from block_geometry. Edge IDs are pairs of vertex indices. Requery after edits. |
| `vertex_bevel` | Edit | Passed | Bevel a target block vertex index from block_geometry by positive distance in local metres. Optional revision. |
| `volume_create` | Edit | Passed | Create a scene-global render Volume on the Default layer using an existing VolumeProfile path. Optional name, weight 0..1, priority and enabled. No profile asset edits. |
| `volume_edit` | Edit | Passed | Edit a scene Volume by target GameObject. Supply one or more of weight 0..1, priority, enabled and path (existing shared VolumeProfile asset). Leaves profile assets unchanged. |
| `volume_inventory` | Read | Passed | List active-scene render volumes, including disabled ones. Optional search by hierarchy path, offset and limit. Reports shared profile asset paths and private profile presence. |
| `volume_profile` | Read | Passed | Read a shared VolumeProfile at an Assets/ or Packages/ .asset path. Lists components, active flags and top-level overridden parameters. Complex parameter values may be null. |
| `wall_path` | Edit | Passed | Build a continuous editable wall along 2..17 level world points at the base centreline. Use right-angle bends and an open, non-crossing path. Optional height (3), thickness (.2), material and target model. |
