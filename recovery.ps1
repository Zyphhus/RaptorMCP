#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName='Backup')]
param(
 [Parameter(Mandatory,ParameterSetName='Backup')][string]$Project,
 [Parameter(Mandatory,ParameterSetName='Backup')][string]$Backup,
 [Parameter(Mandatory,ParameterSetName='Restore')][string]$Restore,
 [Parameter(Mandatory,ParameterSetName='Restore')][string]$Destination
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
$scopes=@('Assets','Packages','ProjectSettings')
$required=@('Packages/manifest.json','ProjectSettings/ProjectVersion.txt')
function Get-RecoveryPath([string]$Value) {
 $path=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Value)
 if($path -notmatch '^[A-Za-z]:[\\/]' -or $path.Substring(2).Contains(':')){ throw "Use a local drive path: $Value" }
 return [IO.Path]::GetFullPath($path).TrimEnd([char]92)
}
function Assert-RecoveryFolder([string]$Folder) {
 $dir=New-Object IO.DirectoryInfo $Folder
 while($null -ne $dir){
  if(!$dir.Exists -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Missing directory or reparse point: $dir"}
  $dir=$dir.Parent
 }
}
function Assert-RecoveryName([string]$Name) {
 if(!$Name -or $Name -match '[\\/:*?"<>|\x00-\x1F]' -or $Name -match '[. ]$' -or
    $Name -match '^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(\.|$)'){throw "Unsafe name: $Name"}
}
function Assert-RecoveryEntry([string]$Name) {
 $parts=$Name.Split('/')
 if($parts.Length -lt 2 -or $scopes -cnotcontains $parts[0]){throw "Outside project scope: $Name"}
 foreach($segment in $parts){Assert-RecoveryName $segment}
}
function Assert-NewRecoveryPath([string]$Path) {
 Assert-RecoveryFolder ([IO.Path]::GetDirectoryName($Path))
 Assert-RecoveryName ([IO.Path]::GetFileName($Path))
 if(Test-Path -LiteralPath $Path){throw "Destination already exists: $Path"}
}
function Get-RecoveryDigest([IO.Stream]$Stream) {
 $sha=[Security.Cryptography.SHA256]::Create()
 try{return [BitConverter]::ToString($sha.ComputeHash($Stream)).Replace('-','')}
 finally{$sha.Dispose()}
}
if($PSCmdlet.ParameterSetName -eq 'Backup'){
 $root=Get-RecoveryPath $Project
 $archive=Get-RecoveryPath $Backup
 Assert-RecoveryFolder $root
 Assert-NewRecoveryPath $archive
 if($archive.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Store the archive outside the project.'}
 if(Test-Path -LiteralPath "$root/Temp/UnityLockfile"){throw 'Close Unity before backup.'}
 foreach($name in $required){if(![IO.File]::Exists("$root/$name")){throw "Missing $name"}}
 $pending=New-Object 'System.Collections.Generic.Stack[string]'
 foreach($scope in $scopes){$pending.Push($scope)}
 $files=New-Object 'System.Collections.Generic.List[object]'
 while($pending.Count){
  $relative=$pending.Pop()
  Assert-RecoveryFolder "$root/$relative"
  foreach($item in (Get-ChildItem -Force -LiteralPath "$root/$relative")){
   if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refusing linked item: $item"}
   Assert-RecoveryName $item.Name
   $name=$relative+'/'+$item.Name
   if($item.PSIsContainer){$pending.Push($name)}else{$files.Add([pscustomobject]@{name=$name;size=$item.Length;sha256=''})}
  }
 }
 $mode=[IO.Compression.ZipArchiveMode]::Create
}else{
 $archive=Get-RecoveryPath $Restore
 $dest=Get-RecoveryPath $Destination
 Assert-NewRecoveryPath $dest
 Assert-RecoveryFolder ([IO.Path]::GetDirectoryName($archive))
 if([IO.File]::GetAttributes($archive) -band [IO.FileAttributes]::ReparsePoint){throw 'Linked archive refused.'}
 $mode=[IO.Compression.ZipArchiveMode]::Read
}
if($mode -eq 'Create'){
 $staged=$archive+'.'+[guid]::NewGuid().ToString('N')+'.partial'
 $stream=[IO.File]::Open($staged,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
}else{$stream=[IO.File]::OpenRead($archive)}
try{
 $zip=[IO.Compression.ZipArchive]::new($stream,$mode,$true)
 try{
  if($mode -eq 'Create'){
   foreach($record in $files){
    $src=[IO.File]::OpenRead("$root/$($record.name)")
    try{
     if($src.Length -ne $record.size){throw "File size changed: $($record.name)"}
     $record.sha256=Get-RecoveryDigest $src
     $src.Position=0
     $out=$zip.CreateEntry($record.name,[IO.Compression.CompressionLevel]::Fastest).Open()
     try{$src.CopyTo($out)}finally{$out.Dispose()}
    }finally{$src.Dispose()}
   }
   $manifest=[ordered]@{format=1;project=$root;files=$files}
   $bytes=[Text.Encoding]::UTF8.GetBytes(($manifest | ConvertTo-Json -Depth 5 -Compress))
   if($bytes.Length -gt 64MB){throw 'Manifest larger than 64 MiB.'}
   $out=$zip.CreateEntry('recovery.json').Open()
   try{$out.Write($bytes,0,$bytes.Length)}finally{$out.Dispose()}
  }else{
   $entry=$zip.GetEntry('recovery.json')
   if(!$entry -or $entry.Length -gt 64MB){throw 'Missing or oversized manifest.'}
   $reader=[IO.StreamReader]::new($entry.Open(),[Text.Encoding]::UTF8)
   try{$manifest=$reader.ReadToEnd() | ConvertFrom-Json}finally{$reader.Dispose()}
   if($manifest.format -ne 1){throw 'Unknown recovery format.'}
   $root=Get-RecoveryPath $manifest.project
   if($dest -eq $root -or [IO.Path]::GetDirectoryName($dest) -ne [IO.Path]::GetDirectoryName($root)){
    throw 'Restore must use a new sibling of the original project.'
   }
   $files=$manifest.files
   $index=@{}
   [long]$total=0
   foreach($record in $files){
    Assert-RecoveryEntry $record.name
    if($index.ContainsKey($record.name) -or $record.sha256 -notmatch '^[0-9a-f]{64}$' -or [long]$record.size -lt 0){throw 'Invalid or duplicate manifest record.'}
    $index.Add($record.name,$record)
    $total+=[long]$record.size
   }
   foreach($name in $required){if(!$index.ContainsKey($name)){throw "Missing $name"}}
   if($total -gt [IO.DriveInfo]::new([IO.Path]::GetPathRoot($dest)).AvailableFreeSpace){throw 'Insufficient space.'}
   $seen=@{}
   foreach($entry in $zip.Entries){
    $name=$entry.FullName
    if($seen.ContainsKey($name)){throw 'Duplicate ZIP entry.'}
    $seen.Add($name,$true)
    if($name -ceq 'recovery.json'){continue}
    Assert-RecoveryEntry $name
    if(!$index.ContainsKey($name) -or $index[$name].name -cne $name -or $entry.Length -ne $index[$name].size){throw "Unlisted entry or size mismatch: $name"}
   }
   if($seen.Count -ne $index.Count+1){throw 'Missing ZIP entries.'}
   $staged=$dest+'.'+[guid]::NewGuid().ToString('N')+'.partial'
   Assert-NewRecoveryPath $staged
   foreach($scope in $scopes){[IO.Directory]::CreateDirectory("$staged/$scope")|Out-Null}
   foreach($record in $files){
    $path=[IO.Path]::GetFullPath("$staged/$($record.name)")
    if(!$path.StartsWith($staged+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Traversal refused.'}
    $parent=[IO.Path]::GetDirectoryName($path)
    [IO.Directory]::CreateDirectory($parent)|Out-Null
    Assert-RecoveryFolder $parent
    $out=[IO.File]::Open($path,[IO.FileMode]::CreateNew,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    try{
     $src=$zip.GetEntry($record.name).Open()
     try{$src.CopyTo($out)}finally{$src.Dispose()}
     $out.Position=0
     if($out.Length -ne $record.size -or (Get-RecoveryDigest $out) -ne $record.sha256){throw "Hash mismatch: $path"}
    }finally{$out.Dispose()}
   }
  }
 }finally{$zip.Dispose()}
}finally{$stream.Dispose()}
if($mode -eq 'Create'){[IO.File]::Move($staged,$archive);Write-Output "Created $archive ($($files.Count) files)"}
else{[IO.Directory]::Move($staged,$dest);Write-Output "Verified and restored $dest ($($files.Count) files)"}


