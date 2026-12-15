# RAPTOR MCP 0.1.0

A local Codex connector for editing RAPTOR levels in Unity on Windows. It exposes 41 Unity commands plus two discovery tools. The package contains the bridge source and tests. Install RAPTOR separately for each licensed project.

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

Batch accepts up to 32 scene edits. A target or parent may refer to a previous step's ID, including `$0.blocks.0.target`. Nested batches and queries are excluded. An error rolls back changes recorded through Unity Undo. File writes, generated assets and third-party side effects can survive Undo. The bridge does not explicitly save your scenes.

## Another Unity project

Tested on Windows with Unity 6000.7.0f1, URP, RAPTOR 1.1.0, Unity Pipeline 1.1.0, Newtonsoft JSON 3.2.2 and Node 26. Use a recent Node LTS supporting ECMAScript modules. The package declares its Pipeline and JSON dependencies. You need Unity CLI and the RAPTOR assemblies with their original GUIDs. RAPTOR and any paid content are excluded.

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

## Maintenance

- [Command reference](COMMANDS.md) lists inputs and edit status.
- [Architecture and troubleshooting](MAINTENANCE.md) maps the code and describes tested limits.
- [RAPTOR API](https://raptoreditor.com/documentation/api/) and [module writing](https://raptoreditor.com/documentation/api/writing-a-module/) describe supported integration points.

To disconnect, use `codex mcp remove raptor`. The Unity package can be removed independently. It contains editor code only. Scenes created with it continue to rely on RAPTOR and any assets they reference.

