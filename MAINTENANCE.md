# Maintenance guide

The connector runs locally. Each request goes through Codex stdio, Node, the Unity CLI and a Unity Pipeline command on the editor thread. The C# dispatch table permits only registered operations. No custom server port, npm installation, arbitrary script endpoint or third-party asset distribution is required.

## Where to make changes

| Folder or file | Responsibility |
| --- | --- |
| server/server.mjs | MCP handshake, discovery and serialized tool calls |
| server/schema.mjs | Argument names, types and required fields |
| server/unity.mjs | Unity process selection, timeouts and argument forwarding |
| package/Editor/Core | Command routing, object identity, grouped Undo, batching, floor queries and materials |
| package/Editor/Geometry | Construction, mesh edits, material and UV work, transforms, convex prisms |
| package/Editor/Level | Scene inventory, validation, player marker, prop placement, lighting, preview rendering and collision queries |
| package/Editor/Suite | RAPTOR window, model options, hierarchy operations and Logic graph inspection and editing |
| package/Editor/Layouts | Corridor generation, material usage and replacement, prop arrays |
| tests | MCP client, connection checks and a reproducible scratch-room exercise |

The source of truth for the portable edition is package/. The installer copies it to Packages/com.jayden.raptor-mcp. After modifying that source, sync the changes to the embedded copy you are testing, preserving .meta files. Do not edit Assets/RAPTOR. Recompile and check the Unity Console. Update the catalog snapshot and input schema together after adding or renaming operations.

## Adding a command

1. Choose one feature folder. Add a small handler returning only plain JSON values, arrays and anonymous objects. Register its name and help text in that feature's registration method.
2. Set the edit flag for scene writes. Add purely visual editor actions to the UI set in Core/Bridge.cs. Record Undo before changes, reject foreign scenes and handle missing Unity references with Unity null checks.
3. Add the argument contract in server/schema.mjs. Refresh the catalog from the installed project with the following command when just one editor is open.

```powershell
$catalog = unity command raptor catalog --json | ConvertFrom-Json
if ($catalog.tools.Count -gt 0) {
    $catalog.tools | ConvertTo-Json -Depth 8 | Set-Content server/tools.json -Encoding utf8
}
```

4. Add a fixture to tests. Run smoke.mjs, then room.mjs, advanced.mjs, expansion.mjs and routes.mjs in separate empty unsaved scenes. Restart the MCP client so it rereads the local schema.

## 1.0 feature files

Layouts/LayoutPlan.cs generates integer grid cells and links from a deterministic seed. LayoutGeometry.cs builds editable blocks with aligned openings. LayoutCheck.cs tests both travel directions and reports reachability. Procedural.cs validates options, checks the site, computes routes and registers the commands. The scene token is valid only for the matching layout parameters and scene instance. It does not reserve the site.

## 0.9 feature files

Level/PlayInput.cs owns virtual device cleanup. Level/PlayTelemetry.cs samples a controller. Level/PlayTests.cs couples input with recording and evaluates thresholds. Suite/PlayLogic.cs reads and taps the native local host. Core/Bridge.cs handles Play Mode actions separately from scene edits. Commands that change runtime state require project and scene and cannot run in a batch.

## 0.8 feature files

Level/Atmosphere.cs records active-scene RenderSettings for Undo before editing. It uses Unity's internal GetRenderSettings accessor and refuses the change if the backing object is unavailable. Recheck rollback after editor upgrades. Level/SunTools.cs, Level/ReflectionTools.cs and Level/VolumeTools.cs own directional lights, probes and scene volumes. The volume commands require Render Pipelines Core.

## 0.7 feature files

Suite/Movers.cs converts a block through the RAPTOR Logic editor assembly. Interaction.cs wires a control to the returned mover ID. LogicIdentity.cs temporarily uses RAPTOR’s ID preservation hook for new owners to avoid reminting during nested creation notifications. LogicDiagnostics.cs compiles graph copies, inspects direct references and detaches links. BlueprintWrites.cs checks export paths and empty destinations. Keep blueprint_create outside Undo grouping and batch validation on both sides of the bridge.

## 0.6 feature files

Layouts/Palette.cs reads shader and material bindings. Layouts/MaterialRemap.cs plans and applies simultaneous swaps. Geometry/SurfacePaint.cs selects faces from transformed normals. Geometry/WorldUV.cs projects UV coordinates and measures density.

## 0.5 feature files

Layouts/Curves.cs constructs editable arcs. Level/LevelViews.cs combines four renders. Geometry/Checkpoints.cs stores bounded in-memory snapshots. The bridge classifies checkpoint creation as an editor action to require the exact scene without making it dirty. Only restore is a scene edit. Keep both preview commands out of query batches.

## 0.4 feature files

Layouts/Structures.cs builds the three structures. Geometry/Measurements.cs reads world bounds and face metrics. Level/RouteSearch.cs uses the walkability checks. Suite/BlueprintQueries.cs reads blueprint records and link state. Core/QueryBatch.cs checks the read-only constraint in Unity independently of the server.

## 0.3 feature files

BlockPatterns.cs owns arrays and alignment. Walkability.cs uses the collider filters and sweeps in LevelSpatial.cs. LightingTools.cs handles light properties and bake diagnostics. LogicRecordEdits.cs uses existing graph edit operations. LogicQueries.cs supplies record IDs and edited values for verification.

## Troubleshooting

- If there are multiple projects, use projects to select the exact path. In the CLI, use `unity status` followed by `unity command --pid <pid> raptor catalog --json`.
- If catalog is absent, check package resolution, Unity compilation, the RAPTOR assembly GUIDs and Pipeline version. A script failure in the project can prevent command discovery.
- A project change, scene switch or script reload can invalidate IDs. Fetch a new catalog, inventory and block revision. Inspect the scene after an interrupted write before retrying.
- Save decisions belong to the user. RAPTOR can create supporting assets during operations such as placing its first reference. Use a scratch scene for experiments. Undo rollback covers Undo-recorded scene operations only.
- Geometry uses RAPTOR 1.1.0 editor code beyond its stability-guaranteed surface. After updates, recheck mesh loading, model rebuild, hierarchy handling and the Logic schema. Some older blocks need conversion inside RAPTOR first.
- The tested light-edit path handles native Unity point and spot lights under Live and Unity backends. Logic edits target standalone scene graphs. Blueprint export, apply and detach were tested in Edit Mode. Runtime switch and trigger interactions passed in a separate project. Refresh the Logic window if it shows stale graph data. Saved model loading assumes local storage. Full baking control, every interactive gesture, arbitrary CSG and multiplayer workflows remain outside this version.

