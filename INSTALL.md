# Install RAPTOR MCP v1.4.1

[Download the verified ZIP](https://github.com/Zyphhus/RaptorMCP/raw/82f068660635f212329e8bc5ff57a99279316642/archives/RaptorMCP-1.4.1.zip) · [All versions](VERSIONS.md) · [Checksums](archives/SHA256SUMS)

While the repository is private, use a signed-in GitHub account with read access. For automated downloads, use the GitHub CLI method below. Never paste a token into chat.

## Instructions for an AI agent

Use the Unity project root the user specifies. If there are multiple candidates, ask which one to use. Download and verify the pinned archive, extract it to a permanent location, then install the Unity package. Register only the requested MCP client. Preserve existing installations and report any version mismatch. Finish with read-only checks. Leave the user's scene and Play Mode untouched.

**Windows prerequisites** — PowerShell, Node.js with ES module support, Unity CLI on PATH, and a Unity project with RAPTOR already imported. The tested setup used Unity 6000.7.0f1, URP, RAPTOR 1.1.0 and Node 26. RAPTOR is distributed separately. Unity resolves the [package dependencies](package/package.json). No npm install is needed.

## 1. Download and verify

Run the following blocks in the same PowerShell session. For a manual download, sign in on GitHub, save the ZIP from the link above and set `$zip` to its path instead of running the first block.

```powershell
$ErrorActionPreference = 'Stop'
$zip = Join-Path $env:TEMP ("RaptorMCP-1.4.1-" + [guid]::NewGuid() + ".zip")
$ref = '82f068660635f212329e8bc5ff57a99279316642'
$file = "Zyphhus/RaptorMCP/contents/archives/RaptorMCP-1.4.1.zip?ref=$ref"
$encoded = gh api "repos/$file" --jq .content
if ($LASTEXITCODE -ne 0 -or !$encoded) { throw 'Check gh auth status and repository access.' }
[IO.File]::WriteAllBytes($zip, [Convert]::FromBase64String(($encoded -join '')))
```

```powershell
$ErrorActionPreference = 'Stop'
$expected = '847d6137124b72eb30055b5f6467c206bac0668df0cf631d0a2d016fbd2b4d19'
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $expected) {
    throw 'Checksum mismatch. Stop and download the original ZIP again.'
}
$folder = Join-Path $env:LOCALAPPDATA 'RaptorMCP\1.4.1'
$root = Join-Path $folder 'RaptorMCP'
if (Test-Path -LiteralPath $folder) { throw "Already present. Inspect $folder before continuing." }
Expand-Archive -LiteralPath $zip -DestinationPath $folder
Get-Item "$root\install.ps1", "$root\server\server.mjs"
```

Keep this folder in place. The MCP client starts the server by absolute path. If you already have a checkout of this version, you can set `$root` to the directory containing `install.ps1` and skip the download.

## 2. Install for one Unity project

Replace the example path with the folder containing `Assets`, `Packages` and `ProjectSettings`. Review [install.ps1](install.ps1) before running it. Choose one client below.

### Codex

With the Codex CLI on PATH, run the following to install the package and register the global `raptor` connector.

```powershell
$project = 'D:\Unity\My Project'
& "$root\install.ps1" -Project $project -RegisterCodex
codex mcp get raptor
```

Restart Codex to reload tools. For additional projects, run the installer with the new project path and omit `-RegisterCodex`.

### Other MCP clients

```powershell
$project = 'D:\Unity\My Project'
& "$root\install.ps1" -Project $project
@{ mcpServers = @{ raptor = @{
    command = (Get-Command node.exe).Source
    args = @((Resolve-Path "$root\server\server.mjs").Path)
} } } | ConvertTo-Json -Depth 5
```

Merge the generated entry into clients that use `mcpServers`. For other clients, choose **stdio**, use the printed Node executable as the command and pass the server path as its single argument. Preserve other entries and restart the client.

## 3. Confirm the connection

Open or refresh the project in Unity and wait for compilation to finish. Call these tools through the client in order.

1. `projects` lists open editors. Match the full project path.
2. `catalog` with `{"project":"D:\\Unity\\My Project"}` should report version `1.4.1` and 240 Unity commands. The connector also provides four server tools.
3. `level_inspect` and `level_validate` each accept `{"project":"D:\\Unity\\My Project","args":{}}`. Report scene issues separately from installation errors.

**Existing installs** — The installer checks existing package files and stops on version conflicts. It preserves existing Codex registrations. Check `Packages/com.jayden.raptor-mcp/package.json` and the registered server path before upgrading. See the [upgrade notes](README.md) and [recovery guide](RECOVERY.md). If the editor is missing from discovery, check `unity status` and the Unity Console.
