# Install the editor package in a Unity project where RAPTOR is already imported.
[CmdletBinding(SupportsShouldProcess)]
param(
  [Parameter(Mandatory=$true)][string]$Project,
  [switch]$RegisterCodex
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Project).Path
$dest = Join-Path $root 'Packages/com.jayden.raptor-mcp'
foreach($file in @('Packages/manifest.json','ProjectSettings/ProjectVersion.txt','Assets/RAPTOR/Editor/Raptor.Editor.asmdef')){
  if(!(Test-Path -LiteralPath (Join-Path $root $file))){throw "Missing $file. Check project and RAPTOR installation."}
}
if(!(Test-Path -LiteralPath "$PSScriptRoot/package/package.json")){throw 'Missing package folder.'}
if(Test-Path -LiteralPath $dest){
  Write-Output "Package folder exists. No files overwritten: $dest"
} elseif($PSCmdlet.ShouldProcess($dest,'Install embedded Unity editor package')) {
  Copy-Item -LiteralPath "$PSScriptRoot/package" -Destination $dest -Recurse
  Write-Output "Installed $dest. Open Unity or resolve packages and wait for compilation."
}
if($RegisterCodex){
  $node=(Get-Command node.exe).Source
  $server=(Resolve-Path -LiteralPath "$PSScriptRoot/server/server.mjs").Path
  $registered=codex mcp list --json | ConvertFrom-Json
  if ($LASTEXITCODE -ne 0){throw 'Cannot read Codex MCP settings.'}
  if($registered.name -contains 'raptor'){Write-Output 'The raptor connector is already registered. Existing entry left in place.'}
  elseif($PSCmdlet.ShouldProcess($server,'Register global Codex raptor connector')){
    codex mcp add raptor -- "$node" "$server"
    if ($LASTEXITCODE -ne 0){throw 'Connector registration failed.'}
  }
}

