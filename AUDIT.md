# RAPTOR MCP coverage audit

RAPTOR 1.1.0 on Unity 6000.7.0f1, Windows. The three module reviews compare the installed source against MCP 1.0.1. The action map and source inventories include the changes delivered in MCP 1.2.0.

## What changed

The catalog increased from 146 to 170 Unity operations. Two discovery tools bring the total to 172. The [command reference](COMMANDS.md) lists parameters and the [QA report](QA.md) records tested behavior.

| Area | Added since 1.0.1 | Limits |
|---|---|---|
| Geometry | primitive_create, face_grid_cut | Four native shapes. Cuts require planar convex quads. The cone, cylinder and sphere rely on version-sensitive MeshCore builders. |
| Logic | logic_record_remove, logic_node_arity, logic_wire_inspect, logic_wire_edit, logic_wire_knot | Graph edits require one owner and stable record IDs. Disconnect referenced records first. |
| Source and editor | suite_api, suite_shortcuts, suite_project | Search installed metadata and active shortcut bindings. No arbitrary command execution. |
| Scene inspection | entity_inventory | Entity and provider inspection only. |
| Lighting | light_backends, light_bake_start, light_bake_cancel | Start and cancel through RAPTOR's Unity backend. Live lighting and third-party baking require separate workflows. |
| Grouping | group_create, group_ungroup, group_inspect | Siblings inside editable mesh models. |
| Linked copies | block_links, block_linked_copy, block_make_unique | Standalone native blocks. Detach before MCP geometry edits. |
| Alignment | block_snap_preview, block_snap | Grid, point and reference snapping translates a whole block. |
| Mesh | block_topology, edge_dissolve | Cage inspection and compatible triangle pairs only. |

## What remains

| Priority | Work package | Verification needed |
|---|---|---|
| 1 | Linked geometry propagation, persistent model output and self-intersection checks | Preserve world transforms, IDs, ownership and Undo. Test linked models and failed batches. |
| 1 | Grid controls, workplanes, edge alignment, bridge, weld, dissolve, normals and UV seams | Verify UVs, winding, manifold checks, collision and stale revisions on each operation. |
| 1 | Logic capability and blueprint impact reports, typed capability changes, new instance placement | Validate dependencies, ID remapping, compilation and runtime behavior. |
| 2 | Entity body switching, settling, light presets, volume and special-object editing | Test nested ownership, provider availability, cancellation and cleanup. |
| 2 | Model library save-as, export, persistent model builds and project recovery | Preview affected paths, protect existing assets, verify restore in a separate project. |
| 2 | Hotspot and sheet authoring, render controls, optional providers and custom extensions | Use fixtures with the relevant modules installed. |
| 3 | Multi-storey layout generation and automatic furnishing | Custom connector work. Verify clearance, stairs, inter-floor routes and placement conflicts. |

The [geometry review](audit/audit-mesh.md), [Logic review](audit/audit-logic.md) and [Suite review](audit/audit-suite.md) give source files, symbols, supported variants and gaps as of the baseline. Use the table above to identify work completed since those reviews.

## Evidence and interpretation

- [Action map](audit/actions.csv) classifies all 130 RAPTOR entries returned by Unity Shortcut Manager in the test profile. Eight have equivalent outcomes, 39 have related commands with different scope, 42 have no dedicated equivalent and 41 involve interactive modes, panels or selection. The list includes menu entries without a binding. These counts describe shortcuts and menus only. Multiple bindings can represent a single capability.
- [Source inventory](audit/source.csv) covers all 1,055 C# files under the installed RAPTOR folder, including 58 third-party files. File inventory does not imply line-by-line review.
- [API index](audit/api.csv) maps 1,762 documented symbols including 626 methods. All source paths resolved after adjusting 118 Render and Logic entries for the installed directory layout. The connector also corrects these paths in suite_api responses. The original index stays unchanged.
- [Compiler references](audit/bridge-references.csv) records statically resolved RAPTOR assembly references in the bridge using Roslyn and the Unity project references. Of the documented symbols, 119 have unique name matches, six share a matched overload name and 1,637 have no direct name match. Indirect calls, reflection, native actions implemented through different APIs and internal methods limit this comparison. A name match alone does not demonstrate command coverage. The API index includes types, members, events and extension contracts that do not correspond to independent commands.
- [Menu literals](audit/menus.csv) lists literal MenuItem paths found by a source scan. Computed paths and contextual actions may only appear in the workflow reviews or action map.

The audit does not establish parity with every editor gesture, provider combination or external package. Run suite_shortcuts on another installation to compare its active profile.
