# Install the editor package in a Unity project where RAPTOR is already imported.
[CmdletBinding(SupportsShouldProcess)]
param(
  [Parameter(Mandatory=$true)][string]$Project,
  [switch]$RegisterCodex
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Project).Path
$source = Join-Path $PSScriptRoot 'package'
$dest = Join-Path $root 'Packages/com.jayden.raptor-mcp'
function Assert-RaptorInstallFiles([string]$Folder,[string[]]$Files){
  foreach($file in $Files){
    $item=Join-Path $Folder $file
    if(!(Test-Path -LiteralPath $item -PathType Leaf) -or (Get-Item -LiteralPath $item).Length -eq 0){
      throw "Missing or empty file: $item. Check the project and download. Existing files have been left in place."
    }
  }
}
Assert-RaptorInstallFiles $root @('Packages/manifest.json','ProjectSettings/ProjectVersion.txt','Assets/RAPTOR/Editor/Raptor.Editor.asmdef')
Assert-RaptorInstallFiles $source @('package.json','Editor/RaptorMcp.Editor.asmdef','Editor/Core/Bridge.cs')
$manifest=Get-Content -LiteralPath "$source/package.json" -Raw | ConvertFrom-Json
if($manifest.name -ne 'com.jayden.raptor-mcp' -or !$manifest.version){throw 'Invalid RAPTOR MCP source manifest.'}
$files=@(Get-ChildItem -LiteralPath $source -File -Recurse | Where-Object Extension -ne '.meta' | ForEach-Object { $_.FullName.Substring($source.Length+1) })
if($RegisterCodex){
  Assert-RaptorInstallFiles $PSScriptRoot @('server/server.mjs','server/schema.mjs','server/tools.json','server/unity.mjs','server/recovery.mjs','recovery.ps1')
  $node=(Get-Command node.exe).Source
  $server=(Resolve-Path -LiteralPath "$PSScriptRoot/server/server.mjs").Path
  $registered=codex mcp list --json | ConvertFrom-Json
  if ($LASTEXITCODE -ne 0){throw 'Cannot read Codex MCP settings.'}
}
if(Test-Path -LiteralPath $dest){
  Assert-RaptorInstallFiles $dest @('package.json')
  $current=Get-Content -LiteralPath "$dest/package.json" -Raw | ConvertFrom-Json
  if($current.name -ne $manifest.name -or $current.version -ne $manifest.version){
    throw "Different package at $dest. Expected $($manifest.name) $($manifest.version). Back up and review the upgrade instructions first."
  }
  Assert-RaptorInstallFiles $dest $files
  Write-Output "Package $($current.version) already present. No files overwritten: $dest"
} elseif($PSCmdlet.ShouldProcess($dest,'Install embedded Unity editor package')) {
  # Keep partial copies out of Packages. Move only after verifying the copy.
  $stage=Join-Path $root ('.raptor-install-'+[guid]::NewGuid().ToString('N'))
  try {
    Copy-Item -LiteralPath $source -Destination $stage -Recurse -Force
    Assert-RaptorInstallFiles $stage $files
    [IO.Directory]::Move($stage,$dest)
  } catch {
    throw "Install failed. Inspect staging path $stage. $($_.Exception.Message)"
  }
  Write-Output "Installed $dest. Open Unity or resolve packages and wait for compilation."
}
if($RegisterCodex){
  $entry=$registered | Where-Object name -eq 'raptor' | Select-Object -First 1
  if($entry){
    if($entry.transport.args -notcontains $server){
      Write-Warning "The existing raptor registration uses a different server. Check codex mcp get raptor before using $server."
    }
    Write-Output 'The raptor connector is already registered. Existing entry left in place.'
  } elseif($PSCmdlet.ShouldProcess($server,'Register global Codex raptor connector')){
    codex mcp add raptor -- "$node" "$server"
    if ($LASTEXITCODE -ne 0){throw 'Connector registration failed.'}
  }
}
