# RAPTOR command reference

Use projects to list open editors and catalog to get the active scene key. All tool inputs below go inside args. Pass project and scene alongside args for edits and UI actions. IDs are strings. Geometry measurements are in metres.

## Verification on Unity 6000.7.0f1 and RAPTOR 1.1.0

34 of 41 editor operations returned a result during live checks. A check covers the exercised case only. The remaining operations were registered and compiled but were not exercised with a live target.

The scratch tests covered a room, stairs, an arched opening, a prism, face editing, rebuilding, ground collision, props, Live lighting, spawn placement, output references in batches and rollback on error. Original scene inventory matched after cleanup.

| Tool | Effect | Live check | Usage |
| --- | --- | --- | --- |
| `batch` | Edit | Passed | Apply up to 32 scene edits under one Undo group. steps array of {tool,args}. Reference previous outputs via target or parent like $0.model, $1.target, $2.light.id. No nesting, UI or reads. Rolls back Undo-recorded edits on failure. |
| `block_create` | Edit | Passed | Create an editable RAPTOR block. Optional target model (else new), name, position world centre [x,y,z], rotation world Euler degrees, size [width,height,depth] metres, material asset path. shape box (default), stairs (+Z ascent, steps 2..64), or doorway (opening along Z, doorWidth, doorHeight, archHeight). |
| `block_duplicate` | Edit | Passed | Copy a standalone target block within its model, optionally name, position or delta (world, default 1m along X), rotation (world Euler), scale (local absolute). Rebuilds the model. |
| `block_edit` | Edit | Passed | Move one vertex or all vertices of a face of a target block. Pass vertex or face index from block_geometry and local delta [x,y,z] metres. Optional revision guard. |
| `block_geometry` | Read | Passed | Read local metre vertices, face handles, centres, normals and materials of target RAPTOR block. Optional offset (default 0) and limit (default 128, max 512) page both lists. |
| `block_transform` | Edit | Passed | Move/rotate/scale target block. Supply position (world) or delta (world), rotation (world Euler), or scale (absolute positive local xyz). Each vector is [x,y,z]. Rebuilds the model. |
| `face_extrude` | Edit | Passed | Extrude target block face index by positive distance metres along local outward normal. Optional revision guard. Requery handles after editing. |
| `face_material` | Edit | Passed | Set material asset path on target block face index or allFaces:true. Optional revision guard. |
| `face_uv` | Edit | Passed | Edit target block face UVs. Supply scale [u,v] multiplier, rotation degrees CCW about face UV centroid, offset [u,v] texture repeats. Optional fit:true normalizes bounds first. Optional revision guard. |
| `floor_probe` | Read | Passed | Probe a walkable capsule at world position [x,y,z] near feet. Optional radius, height, maxDrop. Checks floor and clearance in Edit Mode. |
| `level_inspect` | Read | Passed | Inventory active scene objects including inactive ones. Optional kind (all, model, block, light, prop, spawn, camera, controller), search (path substring), offset, limit (default 100, max 500). IDs identify GameObjects. |
| `level_validate` | Read | Passed | Check active scene for missing scripts, missing model output/colliders/materials, multiple active controllers or audio listeners, duplicate markers and missing spawn support. Optional limit (max 500). |
| `light_create` | Edit | Passed | Place a RAPTOR light through the active backend. Required position [x,y,z]. Optional target (parent), name, preset (asset path) OR type (point/spot/area), rotation (Euler degrees), intensity, color (#RRGGBB), range, coneAngle. Unity backend defaults to baked. |
| `light_edit` | Edit | Passed | Edit an existing RAPTOR point/spot Live or Unity light by target. Optional position, rotation (world), color (#RRGGBB), intensity, range, coneAngle (spot only). Does not edit preset assets. |
| `light_presets` | Read | Passed | List RAPTOR light preset asset paths and parameters. Optional search, offset and limit. |
| `logic_catalog` | Read | Passed | Inspect optional Logic node types, including input/output port IDs. Optional kind (exact), search (substring), ports bool, offset and limit (1-100). |
| `logic_inspect` | Read | Pending | Read graph nodes, links, variables and timers for one logicId or target. Optional offset and limit (1-100) page each list independently. |
| `logic_list` | Read | Passed | List active-scene RAPTOR Logic owners, including inactive objects, stable Logic IDs and graph counts. Optional offset and limit (1-100). |
| `logic_validate` | Read | Passed | Run RAPTOR graph validation and ID checks against active scene only. Optional logicId or target filter, offset and limit (1-100) for issues. |
| `material_catalog` | Read | Passed | Search material paths under Assets. Optional search substring, offset, limit (default 50, max 200). |
| `model_rebuild` | Edit | Passed | Rebuild a RAPTOR mesh model from target model or child. Returns mesh and collider stats. |
| `prism_create` | Edit | Passed | Create an editable solid convex polygon prism. points ordered [[x,z],...] 3..64 local metres without closing duplicate, height metres upward from position (world base anchor), optional Euler rotation, material, name, target model. |
| `prop_catalog` | Read | Passed | List available placeable prefab/model assets. Optional search (path substring), offset, limit (max 500). |
| `prop_place` | Edit | Passed | Place linked prefab or imported model. Required path (project asset), position [x,y,z]. Optional target (parent), rotation (world Euler XYZ degrees), scale (local XYZ), name, staticProp (RAPTOR marker; default false). |
| `room_create` | Edit | Passed | Create an editable room of RAPTOR blocks. position world floor centre, size interior [width,height,depth] metres, rotation Euler, thickness, ceiling bool, material asset path, target model optional. doorWidth > 0 adds a centred opening on -Z, optional doorHeight and archHeight. |
| `spawn_inspect` | Read | Passed | Report active scene RAPTOR player references, world spawn poses and nearby ground hits. Optional maxDrop (default 3m). |
| `spawn_set` | Edit | Passed | Place or move RAPTOR Player Reference. Required world position [x,y,z] at feet. Optional yaw in degrees, snapToGround (default false), maxDrop (default 3m). RAPTOR can generate its marker assets on first use. |
| `suite_catalog` | Read | Passed | Find locally saved RAPTOR model prefabs in the active Models folder. Optional search text, offset, limit (1-100). |
| `suite_frame` | UI | Pending | Select and frame target in the RAPTOR scene view, falling back to Unity Scene view. UI change only. |
| `suite_free_spot` | Read | Passed | Find unoccupied room center using RAPTOR footprints. size [width,height,depth], optional position [x,y,z], step, tries and proposed name. |
| `suite_model_check` | Read | Passed | Read owning RAPTOR model output options, bake state, geometry counts and edit eligibility for target (optional, defaults to RAPTOR placement model). |
| `suite_model_load` | Edit | Pending | Load an editable model at origin using RAPTOR or select an already loaded model. Pass path from suite_catalog. Local storage only. |
| `suite_model_output` | Edit | Passed | Update target model output and rebuild with native undo. options is an object of booleans: generateCollider, mergeCoplanar, optimizeTopology, singleMeshBake. |
| `suite_modules` | Read | Passed | Inspect registered RAPTOR module status, extension tools and panel diagnostics. |
| `suite_open` | UI | Pending | Open or focus the RAPTOR editor window. UI change only. |
| `suite_pick` | Read | Passed | Raycast visible RAPTOR surfaces from world origin [x,y,z] along direction [x,y,z]. Returns closest occluder point and distance. No GPU or pointer required. |
| `suite_reparent` | Edit | Pending | Move target to parent preserving world pose via RAPTOR hierarchy and Undo. parent:null explicitly means scene root. |
| `suite_reparent_check` | Read | Passed | Check RAPTOR hierarchy drop rules for target and parent. Use parent:null explicitly for scene root. |
| `suite_select` | UI | Pending | Select a scene object in Unity and RAPTOR. Requires target. UI change only. |
| `suite_state` | Read | Passed | Inspect active RAPTOR window, panels, viewport, selection and default model without opening anything. |
| `suite_view` | UI | Pending | Set editor view pivot [x,y,z], optional rotation [pitch,yaw,roll] in degrees, size in metres and orthographic bool. Prefers RAPTOR window. UI only. |
