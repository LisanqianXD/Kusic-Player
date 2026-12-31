$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$checks=& (Join-Path $project 'Build.ps1') -CheckOnly
$dir=Split-Path -Parent $checks
function Assert-CheckDirectory([string]$path){
 if([io.path]::GetDirectoryName($path) -ne $project -or [io.path]::GetFileName($path) -notmatch '^build-[0-9a-f]{32}$'){throw 'Check path'}
 for($parent=[io.directoryinfo]::new($path);$parent;$parent=$parent.Parent){
  if((Get-Item -LiteralPath $parent.FullName -Force).Attributes -band [io.fileattributes]::ReparsePoint){throw 'Unexpected link'}
 }
}
Assert-CheckDirectory $dir
$origin=$dir
function Copy-CheckFile([string]$source,[string]$to){
 if((Get-Item -LiteralPath $source -Force).Attributes -band [io.fileattributes]::ReparsePoint){throw 'Unexpected link'}
 [io.file]::Copy($source,$to,$false)
 if((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $to).Hash){throw 'Copy mismatch'}
}
foreach($part in 'exercise','reopen','relocated'){
 if($part -eq 'relocated'){
  # Relocate to a fresh sibling, so a cover path is no longer than at its source.
  $dir=Join-Path $project ('build-'+[guid]::NewGuid().ToString('N'))
  if([io.path]::GetDirectoryName($dir) -ne $project -or $dir -eq $origin -or (Test-Path -LiteralPath $dir)){throw 'Unexpected output'}
  $null=New-Item -ItemType Directory -Path $dir -ErrorAction Stop
  Assert-CheckDirectory $dir
  $old=Join-Path $origin 'Kusic.LocalEdition.Data'
  $dest=Join-Path $dir 'Kusic.LocalEdition.Data'
  foreach($folder in @($old,(Join-Path $old 'media'))){
   if((Get-Item -LiteralPath $folder -Force).Attributes -band [io.fileattributes]::ReparsePoint){throw 'Link'}
  }
  $null=New-Item -ItemType Directory -Path (Join-Path $dest 'media')
  $sample=@(Get-ChildItem -LiteralPath (Join-Path $old 'media') -File -Filter '*.wav')
  if($sample.Count -ne 1 -or $sample[0].Name -notmatch '^[a-f0-9]{32}\.wav$'){throw 'Fixture'}
  Copy-CheckFile (Join-Path $old 'library.json') (Join-Path $dest 'library.json')
  Copy-CheckFile $sample[0].FullName (Join-Path "$dest\media" $sample[0].Name)
  $stored=Get-Content -LiteralPath (Join-Path $dest 'library.json') -Encoding UTF8 -Raw|ConvertFrom-Json
  $bound=@($stored.Tracks[0].CustomCoverPath, $stored.PlaylistCovers[0].Value)
  foreach($category in 'covers','playlist-covers'){
   $relative=$bound[[int]($category -eq 'playlist-covers')]
   if($relative -cnotmatch ('^'+$category+'/[a-f0-9]{64}\.png$')){throw 'Cover reference'}
   $from=Join-Path $old $category
   if((Get-Item -LiteralPath $from -Force).Attributes -band [io.fileattributes]::ReparsePoint){throw 'Link'}
   $null=New-Item -ItemType Directory -Path (Join-Path $dest $category)
   Copy-CheckFile (Join-Path $old $relative) (Join-Path $dest $relative)
  }
  Assert-CheckDirectory $dir
  Copy-CheckFile $checks (Join-Path $dir 'Kusic.LocalEdition.exe')
  $checks=Join-Path $dir 'Kusic.LocalEdition.exe'
 }
 $psi=[diagnostics.processstartinfo]::new()
 $psi.FileName=$checks
 $psi.UseShellExecute=$false
 $psi.CreateNoWindow=$true
 $psi.WorkingDirectory=$dir
 $psi.Arguments=$part
 $psi.RedirectStandardOutput=$true
 $psi.RedirectStandardError=$true
 $psi.EnvironmentVariables.Clear()
 foreach($n in 'SystemRoot','WINDIR'){ $psi.EnvironmentVariables[$n]=$env:WINDIR }
 foreach($n in 'TEMP','TMP','HOME','USERPROFILE','LOCALAPPDATA','APPDATA','PROGRAMDATA'){ $psi.EnvironmentVariables[$n]=$dir }
 $p=[diagnostics.process]::Start($psi)
 try{
  $stdout=$p.StandardOutput.ReadToEndAsync();$stderr=$p.StandardError.ReadToEndAsync()
  if(!$p.WaitForExit(45000)){$p.Kill();$p.WaitForExit();throw 'Check timeout'}
  $stdout.Result.TrimEnd()
  if($p.ExitCode -ne 0 -or $stderr.Result){throw "Check failed $part $($p.ExitCode)"}
 }finally{$p.Dispose()}
}
"CHECK_ROOT "+[io.path]::GetFileName($origin)
