# Geometry, model editing, materials and UV audit

Baseline is RAPTOR 1.1.0 installed under `Assets/RAPTOR` and the 146 Unity command definitions in `RaptorMCP/server/tools.json` at 1.0.1. Paths below are relative to `Assets/RAPTOR/Editor` unless noted. This is a source-level comparison of editor workflows. It does not certify every overload or interactive shortcut. Full means the specific operation named in that row has a direct equivalent. Partial means only some variants are available. Missing means no dedicated command. The final column gives implementation order, with P1 first.

## Models and construction

| Source and workflow | Coverage | Remaining work |
|---|---|---|
| Suite/RaptorSuiteMeshPrimitives.cs, SuiteCreateMeshBlock | Partial. block_create handles box, stairs and doorway. | P1. Cylinder, sphere, spike (Cone) and quad. Preserve native side-count limits and validate collider expectations for open quads. |
| Mesh/RaptorMeshAdapter.Primitives.cs, BuildPrimitive and FinishPrimitive | Partial. Construction.cs and Prism.cs expose parameterized solids and convex polygon prisms. | P2. Add arbitrary drawn polygons, concavity checks and interactive redraw parameters. |
| RaptorDrawTool.DrawOnSurface.cs, RaptorDrawTool.LatticePatch.cs, Suite/RaptorSuiteMeshTools.Workplane.cs | Partial. suite_pick, floor_probe and measurements give targeting information. | P2. Explicit workplane orientation, grid locking, anchored drawing and lattice patches. |
| RaptorModelEditor.cs, ResolveOrCreateModel and Rebuild | Full for creating a model through a new block and rebuilding a target via model_rebuild. | P2. Standalone empty model creation, ClearOutput and direct collision diagnostics are separate gaps. |
| Suite/RaptorModelOptions.cs and RaptorModelEditor.MeshInspector.cs | Full for four output toggles via suite_model_output. suite_model_check reads the model. | P2. Separate output quality diagnostics from persistent baking. |
| Core/RaptorModelStore.cs, Save, SaveTo, SaveAndUnload and Load | Partial. suite_catalog and suite_model_load work with local prefabs. | P2. Add a save plan, explicit destination and overwrite check, verify saved model identity, then unload separately. Avoid file writes inside undo batches. |
| Suite/RaptorSuiteModelVariant.cs, Duplicate and DuplicateSaved | Missing. block_duplicate covers individual standalone blocks. | P2. Model duplication, variant naming, remapping owned meshes, deletion with dependency checks. |
| RaptorArrange.cs, Group and Ungroup, RaptorGroupEditor.cs, AddGroup | Partial. suite_reparent_check and suite_reparent move existing children. | P1. Named groups, ungroup, retain world transform, ordering and ownership checks. |
| Mesh/RaptorMeshInstances.cs, RoomMembers, MemberCount and Unlink | Missing. Geometry writes reject linked blocks. | P1. List linked siblings first, then explicit make-unique and link creation with rollback across siblings. |
| Mesh/Modifiers/RaptorBlockModifiers.cs, InspectorLines and DisplayFor | Missing. Checkpoints exclude modifiers. | P1. Inspect installed modifiers, operation order, display and bake state. Require registered typed adapters for writes. |
| RaptorExporter.cs, Validate and BakeConformingHierarchy, RaptorBaker.cs, NeedsBake and BakeInPlace | Partial. model_rebuild and suite_model_check cover generated output. | P2. Bake eligibility, seal findings, asset collision preview, ownership, export and bake verification. |
| RaptorLiquidEditor.cs and Special/RaptorSpecialBuild.cs | Missing as special geometry authoring workflows. | P3. Dedicated volume semantics, material validation and special build checks. |

## Mesh operations

Here `Tools.*` means `Suite/RaptorSuiteMeshTools.*.cs`. Many of these are internal UI handlers dependent on an active selection. Prefer geometry functions on an editable copy and check the result before a single Undo commit.

| Source and workflow | Coverage | Remaining work |
|---|---|---|
| Mesh/RaptorMeshAdapter.cs, LoadCopy and Store | Full for block_geometry and block_edit position changes to one vertex or face with revision checks. | P1. Add explicit edge connectivity, neighboring faces and open boundaries. |
| Tools.Transform, Tools.Align, Tools.Place, Tools.ObjectBuilding | Partial. block_transform, block_array, block_radial, block_align and block_duplicate. | P2. Pivot and origin, freeze transforms, workplane alignment, align selected elements, snap to last or grid. |
| Tools.Clip and Mesh/RaptorMeshGridCut.cs, Slice | Partial. block_cut handles one plane and split or cap modes. Grid slicing absent at baseline. | P1. This increment adds face_grid_cut on one planar convex quad. It uses native face edge directions. Multi-face slicing and viewport orientation remain. |
| Tools.EdgeCut, Tools.Topology and Mesh/RaptorMeshLoopWalk.cs | Partial. edge_split and face_split handle single edges and chords. | P1. Loop and ring selection, multi-edge cuts, dissolve, combine, collapse, separate and detach. |
| Tools.OpenEdges, Tools.BridgeArch and Mesh/RaptorMeshOpenEdgeTicks.cs | Missing. bridge_create builds a level structure. | P1. Boundary inspection, fill hole, extend open edges, bridge two profiles and arch along edges. |
| Tools.SubTools, Mesh/RaptorVertexBevel.cs, Mesh/RaptorInsetLimit.cs | Partial. edge_bevel, vertex_bevel and face_inset cover single elements. | P2. Connected regions, bevel seam policies, preview limits and shared corners. |
| Tools.MergeThicken, Tools.BlockOps, Tools.PathExtrude and Tools.PathTool | Partial. face_extrude supports one face and wall_path generates walls. | P2. Multiple face extrusion, path profiles, thicken, ring thicken, merge meshes and merge by edge. |
| Tools.Boolean and Mesh/RaptorMeshBoolean.cs, Apply | Missing. Plane clipping is distinct from mesh booleans. | P2. Validate two manifold operands in one model, preview topology, preserve cutter by default, test materials and empty results. |
| Tools.Mirror and Mesh/RaptorMeshMirrorPreview.cs | Missing. block_transform only allows positive scales. | P2. Reflected geometry copies with corrected winding, UV direction and weld tolerance. |
| Tools.Subdivision and Mesh/RaptorMeshSubdivision.cs, Display and FaceCount | Partial. block_detail changes smoothing angle and subdivision level. | P1. Report projected faces and native threshold before permanent subdivision. The native default guard is 100,000 faces and block_detail caps at 250,000. |
| Tools.SeeFlip, Tools.Health and Tools.Displacement | Partial. GeoCommit checks triangulation and GeoTopologyBlock refuses hidden or hotspot-locked faces. | P1. Read hidden faces, locks and bad topology. P2. Explicit unhide, flip, hard or soft normals per edge and repair. P3. Displacement strokes and brushes. |

## Materials and UV

| Source and workflow | Coverage | Remaining work |
|---|---|---|
| Tools.Texture, ApplyMaterial and ReplaceMaterials, Suite/RaptorMaterialsDrawer.cs | Full for assigning existing assets to faces and planned replacements via face_material, surface_preview, surface_paint, material_usage, material_replace, material_palette, material_plan and material_apply. | P2. Author new material assets, saved swatches, browser favorites and texture history separately. |
| Suite/RaptorTextureOps.cs, Tools.Texture and Tools.TextureRun | Partial. face_uv supports scale, rotation, offset and fit. uv_project and uv_inspect cover planar world projection and density estimates. | P1. Justify, align to edge, flow over adjacent faces, mirror, weld, peel and multi-face seam checks. |
| Suite/RaptorSuiteUvEditor.cs, Write and Run, Suite/RaptorSuiteUvEditor.Region.cs | Partial. block_geometry reads per-corner UVs. | P1. Explicit per-corner writes and UV island inspection. P2. Region, repeat and pivot operations. |
| RaptorHotspotRegistry.cs, ScanMatching and HasAtlas, Mesh/Hotspot/RaptorHotspotMapper.cs | Missing. Existing face materials do not expose the hotspot mapping workflow. | P1. Atlas and lock inspection. P2. Deterministic patch choice, automatic mapping, lock and unlock, fit diagnostics. |
| Hotspot/RaptorHotspotSheetDetector.cs, Hotspot/RaptorHotspotTrimExtractor.cs and RaptorSubrectEditor.cs | Missing. | P3. Detect sheets, extract trims and author atlas assets separately from scene edits. |

## First implementation and regression targets

`Geometry/MeshExpansion.cs` adds `face_grid_cut` via `ThirdParty/MeshCore/Sandbox/Mesh/PolygonMesh.cs` under the RAPTOR root. Test a fresh box with one interior cut on each axis, expecting nine total faces, then a second fresh box with two parallel cuts, expecting eight. Check zero cuts, out-of-range counts, stale revisions, triangle rejection, blocked annotations and a failed follow-up batch step. Rebuild the model and probe collision. These are proposed regression checks. See the release report for executed tests.

Cross-cutting follow-up. Centralize block protection checks across mesh writes. GeoBlock checks version and linked instances, while explicit NotEditable and modifier guards vary by operation. A common preflight should also reject writes to protected model roots and distinguish cage edits from modifier-output edits. Verify Undo with other loaded scenes before expanding multi-object writes.

