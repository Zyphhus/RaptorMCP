# RAPTOR MCP coverage audit

RAPTOR 1.1.0 on Unity 6000.7.0f1, Windows. The three module reviews compare the installed source against MCP 1.0.1. The action map and source inventories include the changes delivered in MCP 1.4.0.

## What changed

The catalog increased from 146 to 240 Unity operations since 1.0.1. Two discovery tools and two offline recovery tools bring the total to 244. The [command reference](COMMANDS.md) lists parameters and the [QA report](QA.md) records tested behavior.

| Area | Added since 1.0.1 | Limits |
|---|---|---|
| Geometry | primitive_create, face_grid_cut | Four native shapes. Cuts require planar convex quads. The cone, cylinder and sphere rely on version-sensitive MeshCore builders. |
| Logic | logic_record_remove, logic_node_arity, logic_wire_inspect, logic_wire_edit, logic_wire_knot | Graph edits require one owner and stable record IDs. Disconnect referenced records first. |
| Source and editor | suite_api, suite_shortcuts, suite_project | Search installed metadata and active shortcut bindings. No arbitrary command execution. |
| Scene inspection | entity_inventory | Inspection was extended with body and physics controls in 1.3. |
| Lighting | light_backends, light_bake_start, light_bake_cancel | Start and cancel through RAPTOR's Unity backend. Live lighting and third-party baking require separate workflows. |
| Grouping | group_create, group_ungroup, group_inspect | Siblings inside editable mesh models. |
| Linked copies | block_links, block_linked_copy, block_make_unique | Standalone native blocks. Detach before MCP geometry edits. |
| Alignment | block_snap_preview, block_snap | Grid, point and reference snapping translates a whole block. |
| Mesh | block_topology, edge_dissolve | Cage inspection and compatible triangle pairs only. |

## Coverage added in 1.3.0

The [action map](audit/actions.csv) preserves the 1.2 status and records the native dispatch route for each ID. All 130 IDs resolved in Unity. Of the 42 previous gaps, 11 have equivalent parameterized operations, 24 have a related command with narrower or different semantics and 7 use native dispatch only. A native route is not proof of unattended completion.

| Area | New coverage | Remaining limitations |
|---|---|---|
| Mesh and UV | Arch, bridge, collapse, open and fill, extract and detach, normals, hide and unhide, UV weld, mirror, path extrusion | Geometry restrictions are listed per tool. Arbitrary vertex weld, every displacement brush and general self-intersection detection are outside the tested cases. |
| Transform and grid | Pivot, freeze, edge and plane alignment, rotation, grid read and stepping | Workplanes are expressed as world vectors. Contextual picking still needs a prepared viewport. |
| Procedural design | Stairs, 2 to 5 storeys, three furniture arrangements and empty shells | Fixed footprint, furniture made of editable blocks and Edit Mode clearance probes. No generated-level gameplay certification. |
| Logic | Portable blueprint placement, capability discovery, creation and scalar edits, instance overrides | External component dependencies and arbitrary capability removal remain manual. |
| Physics | Body provider switching, box creation, drop and fixed-step simulation | Other provider plugins and large multi-body scenes require separate fixtures. |
| Assets and project | Conforming prefab export, editable model copy, scene copies, project archive and restore | New destinations only. No complete version-control or external package backup. |
| Hotspots and UI | Sheet inspection, regular sheet creation, explicit patch fitting, native action dispatch, global Undo and Redo | At release 1.3.0 the native-only actions were tiling-copy creation, legacy-file removal, tiling repair, component sync, preview settings, displacement and repeat last. Some depend on native dialogs and tool state. They were not individually executed. |

## New in 1.4.0

- In Play Mode, use play_route and play_route_status to follow waypoints with a compatible controller. Check jumps, landings and stalled movement. Use a disposable test scene.
- Plan L or U buildings with architecture_plan, then use architecture_build and architecture_verify. Each supports a fixed family of connected wings with optional basement and roof access. Clear space below ground first.
- Use props_plan and props_build with a linked prefab. Review floor support, occupied slots and the central aisle before committing.
- Use level_connections for short routes and passage_check for doorway clearance. These local probes cannot establish that an entire map is playable.
- Use level_review for four rendered views and warnings about image exposure, missing materials and overlaps. Use level_cost for mesh and material estimates. Verify performance separately in the Unity Profiler.
- Call history_capture before editing, then history_list and history_compare. Local fingerprints in UserSettings/RaptorMcpHistory survive client restarts. They cannot restore scene contents. Use project_backup for recovery. history_repeat requires an eligible edit in the current session.
- Preview displacement and new tiling assets before applying them. Use render_preview_state for inspection. Maintenance requires a fresh plan token, matching acknowledgment and confirmation. Project writes can bypass Undo. Review candidates and back up first.

The seven previous native-only entries have partial workflows. See [action map](audit/actions.csv) for earlier classifications, specific limits and test evidence. Interactive gestures, arbitrary native repeat and full preview settings still depend on the editor.

## Evidence and interpretation

- The shortcut inventory describes one test profile. Of 130 action IDs, 19 have equivalent outcomes, 70 have related operations and 41 are interactive controls. An editor workflow may span several IDs.
- [Source inventory](audit/source.csv) covers all 1,055 C# files under the installed RAPTOR folder, including 58 third-party files. File inventory does not imply line-by-line review.
- [API index](audit/api.csv) maps 1,762 documented symbols including 626 methods. All source paths resolved after adjusting 118 Render and Logic entries for the installed directory layout. The connector also corrects these paths in suite_api responses. The original index stays unchanged.
- [Compiler references](audit/bridge-references.csv) records statically resolved RAPTOR assembly references in the bridge using Roslyn and the Unity project references. Of the documented symbols, 123 have unique name matches, eight share a matched overload name and 1,631 have no direct name match. Indirect calls, reflection, native actions implemented through different APIs and internal methods limit this comparison. A name match alone does not demonstrate command coverage. The API index includes types, members, events and extension contracts that do not correspond to independent commands.
- [Menu literals](audit/menus.csv) lists literal MenuItem paths found by a source scan. Computed paths and contextual actions may only appear in the workflow reviews or action map.

The audit does not establish parity with every editor gesture, provider combination or external package. Run suite_shortcuts on another installation to compare its active profile.
