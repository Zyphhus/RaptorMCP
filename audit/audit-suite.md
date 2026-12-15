# Suite, project, lighting and entity audit

This source review compares the 146 Unity commands shipped in 1.0.1 with RAPTOR 1.1.0 in Unity 6000.7.0f1. Paths below start at Assets/RAPTOR. A row describes a workflow, so one row can span several APIs. Present means the named workflow has a connector entry point. Partial means related operations exist. Missing means the baseline has no dedicated command. This inventory does not certify every overload, compatibility branch, drawing callback or optional third-party provider. The three additions for this pass are listed separately.

## Current coverage and remaining gaps

| Workflow | RAPTOR source and entry point | Baseline and next action |
|---|---|---|
| Window and camera | Editor/Suite/RaptorSuiteApi.cs, CurrentSuite, SelectedModel and GeometryMode | Present. suite_state, suite_open, suite_select, suite_frame and suite_view cover the main view. |
| Picking and hierarchy | Editor/Suite/RaptorSuiteApi.cs, HierarchyDropRefusal, HierarchyRefusal and HierarchyMove | Partial. suite_pick and single-object reparent checks and moves exist. Add multi-selection, sibling ordering and group moves with cycle checks. |
| Ortho panes and display | Editor/SuiteBase/RaptorOrthoViewport.cs, Editor/Suite/RaptorSuiteViewToggles.cs and RaptorSuiteShading.cs | Missing. Expose pane, shading and overlay state before introducing reversible display changes. level_views renders images independently. |
| Snap and gizmo | Editor/RaptorLightsFacade.cs, Grid, SnapStep and SetGizmo, Editor/Suite/RaptorSuiteGrid.cs | Missing. Read snap mode and increments. Keep user preference changes explicit. |
| Panels, modules, diagnostics | Editor/Suite/RaptorSuiteRegistry.cs, Panels and Diagnostics, RaptorModules.cs and RaptorSuiteExternalTools.cs, All | Present for discovery through suite_state and suite_modules. Registration and invocation of third-party tools are separate extension workflows. |
| Project compatibility | Editor/Suite/RaptorEnvironment.cs, Rows and AnyRequiredMissing | Missing. Report requirements and unavailable optional dependencies. |
| Project data | Editor/Core/RaptorPaths.cs, Root and Data, RaptorLocations.cs, RaptorProjectSettings.cs | Partial. suite_catalog covers model paths. Add resolved folder inspection. Keep data migration separate from inspection. |
| Model assets | Editor/Core/RaptorModelStore.cs, Load, Save, SaveAndUnload, RenameRefusal, Rename and Delete | Partial. suite_catalog, suite_model_load, suite_model_check and suite_model_output cover loading and model options. Prioritize save-as-new with explicit path, collision checks and a GUID receipt. Do not include asset writes in scene Undo batches. |
| Scene library | Editor/Suite/RaptorSuiteScenes.cs, List, IsOpen, InBuild and UntitledOpen | Missing. The class is internal. Use supported Unity scene APIs to list loaded and build scenes with dirty flags before proposing any switches. |
| Build and export | Editor/RaptorBaker.cs, NeedsBake and BakeInPlace, Editor/RaptorExporter.cs, Validate and BakeConformingHierarchy, Editor/Core/RaptorBuildCheck.cs | Partial. model_rebuild and suite_model_check cover mesh output and staleness. Native export validation forces a full build and clears cached guards. Test its side effects before classifying it as read-only. |
| Components and collections | Editor/RaptorComponentSync.cs, ContentHash and SyncNow, Editor/Core/RaptorLibrary.cs | Missing. Add linked-instance inspection and a change preview before implementing synchronization. |
| Player and playtest integration | Editor/Suite/RaptorPlayerProfile.cs, RaptorPlayerProfiles.CurrentEyeHeight and CurrentBodyRadius, RaptorPlaytest.cs, Providers, DesignScenes and HubScene | Partial. spawn_inspect, spawn_set and the play commands work with scene markers and running controllers. Add project player profile and provider diagnostics. Play Mode transitions and provider changes need separate testing. |
| Props and body types | Editor/Entities/RaptorEntityBodies.cs, Options, IsOffered and Switch, Components/RaptorEntity.cs | Partial. prop_catalog, prop_place and prop_array cover placement. Add body and collision inspection first. Evaluate each provider's refusal rules before switching bodies. |
| Editor physics | Editor/Entities/RaptorEntitySettle.cs, Drop, RaptorEntitySimulate.cs, Start, Stop and Revert, RaptorEntityGrab.cs, Begin | Missing. Add simulation status. Later test settling and cancellation with isolated physics sessions. Distinguish simulation from game input. |
| Lights and presets | Editor/RaptorLightPlacement.cs and RaptorLightsFacade.cs, Place, ApplyPresetToLight, AreaQuadResize and CreatePreset | Partial. light_presets, light_create, light_inventory, light_edit and light_settings cover a subset. Add capability-aware area sizing and preset capture. Asset creation needs its own workflow. |
| Lighting providers | Editor/Lighting/RaptorLightBackends.cs and RaptorBakeBackends.cs, All and Active | Partial. light_presets reports active placement ID. Expose both registries, current capabilities and bake block reason. |
| Lighting bake | Editor/Lighting/IRaptorBakeBackend.cs, BlockReason, Start, Running, Progress and IRaptorBakeCancel.Cancel, RaptorRender/Editor/UnityBakeBackend.cs, BakeryBakeBackend.cs | Partial. light_bake_check performs static checks. Bake start can rebuild stale models and change lighting settings. Require an explicit project and scene and distinguish cancellation, failure and completion. Test providers independently. |
| Preview rendering | RaptorRender/Editor/RaptorRtRenderer.cs, RaptorLiveLightBackend.cs and RaptorBakeProbeGrids.cs | Missing. Inspect live and ray-traced availability before allowing mode switches, sampling and probe-grid operations. |
| Sky and post processing | Editor/Suite/RaptorSceneSky.cs, RaptorRender/Runtime/RaptorSkyRig.cs and RaptorRender/Editor/RaptorVolumes.cs | Partial. atmosphere_inspect, fog_edit, ambient_edit, skybox_set, sun and volume tools cover common Unity properties. Dedicated sky rig and provider volume controls remain. |
| Reflections | Editor/Lighting/IRaptorBakeBackend.cs and Unity reflection probes | Partial. reflection_inventory, reflection_create and reflection_edit configure probes. Rendering a probe to an asset requires a separate operation. |
| Emitters and liquids | Editor/RaptorDrawTool.EmitterLibrary.cs, Editor/RaptorDrawTool.LiquidVolume.cs, Components/RaptorEmitter.cs and Components/RaptorLiquid.cs | Missing. Prioritize inventory, preset references and volume validation before adding placement and edits. |
| Hotspot workflows | Editor/Core/RaptorHotspotApi.cs, CurrentPatch, PickPatch, AutoPatch and ExtractCompanions | Partial. Material and UV tools exist. Add sheet and face-patch discovery followed by constrained patch assignment. Texture extraction writes assets. |
| Custom extensions | Editor/Suite/RaptorSuiteRegistry.cs, Register, RaptorSuiteExternalTools.cs, Register, RaptorSuiteApi.cs, OpenDialog | Missing for authoring. Prefer small editor assemblies using registered public hooks. Avoid a generic remote method executor. |

## First implementation

The new Editor/Suite/SuiteExpansion.cs in the MCP package adds the following read-only commands. They are designed to work without opening the Suite.

| Command | Verification |
|---|---|
| suite_project | Check a nonempty install root, eleven resolved data directories including absent ones, player dimensions and playtest provider state. Compare data folders before and after to detect unintended creation. |
| light_backends | Compare placement and bake IDs with the active registries. Check Unity bake state separately from provider state. A missing provider should give a block reason. |
| entity_inventory | Compare entity IDs and body options with the hierarchy. Check inactive entities and nested entities with colliders. A nested collider belongs to its nearest entity. Test limit 101 and negative offset rejection. |

## Suggested order

1. Complete read-only compatibility, scene, preset and special-object reports. Use these to determine the installed providers and whether the requested operations apply.
2. Add bounded editor operations for body switching, settling, grid controls and light presets. Verify refusal paths, Undo and acceptance on representative fixtures.
3. Introduce explicit, separately tested asset operations for model save-as, baked output and export. Include receipts, dirty-scene protection, progress and recovery semantics.
4. Address optional render providers, extension-specific UI and third-party integrations on machines where those modules are installed.
