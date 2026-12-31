[CmdletBinding()]
param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$here=[IO.Path]::GetFullPath($PSScriptRoot)
function Assert-PlainPath([string]$path){
 if(-not [IO.Path]::IsPathRooted($path) -or $path -match 'undefined|null|[\\/]\.\.?[\\/]'){throw 'Invalid path'}
 for($i=[IO.DirectoryInfo]::new($path);$i;$i=$i.Parent){
  if((Test-Path -LiteralPath $i.FullName) -and ((Get-Item -LiteralPath $i.FullName -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Links are not allowed'}
 }
}
Assert-PlainPath $here
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$csc=Join-Path $framework csc.exe
$bin=Join-Path $here ('build-'+[guid]::NewGuid().ToString('N'))
Assert-PlainPath $bin
if(Test-Path -LiteralPath $bin){throw 'Output exists'}
$null=New-Item -ItemType Directory -Path $bin -ErrorAction Stop
$exe=Join-Path $bin 'Kusic.LocalEdition.exe'
$xaml=Join-Path $here 'src\MainWindow.xaml'
Assert-PlainPath $xaml
$main='Kusic.Program';$kind='winexe'
$files=@('AppTheme','AudioOutput','DesktopPaths','FluentIcons','HomePage','LibraryStore','LocalImport','LocalPlayback','Lyrics','MediaDetails','MixedPlaylists','MotionDesign','NativeTimeline','PageMotion','PlaybackLyrics','PlaybackTransition','PointSlider','Program','QuietScrollViewer','SongInventory','ThemePalette','DockedSidebar','QueueFlyout','PlayerDetails','DockToolRail','MiniPlayer','LocalQuality','LocalCovers','SidebarSettings') | ForEach-Object {Join-Path $here ('src\'+$_+'.cs')}
if($CheckOnly){$main='Kusic.LocalChecks';$kind='exe';foreach($n in 'LocalChecks','SidebarChecks','LyricChecks','CoverChecks','PopulatedChecks'){$files+=Join-Path $here ('tests\'+$n+'.cs')}}
$flags=@('/nologo','/noconfig','/nostdlib+','/utf8output','/codepage:65001','/optimize+','/platform:x64','/warn:4',"/target:$kind","/out:$exe","/main:$main","/resource:$xaml,Kusic.MainWindow.xaml")
foreach($n in @('mscorlib','System','System.Core','System.Runtime.Serialization','System.Xml','System.Xaml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')){
 $flags+='/reference:'+(Join-Path $framework ($n+'.dll'))
}
foreach($path in $files){Assert-PlainPath $path;if(![IO.File]::Exists($path)){throw 'Missing source'}}
$oldTemp=$env:TEMP;$oldTmp=$env:TMP
try{
 $env:TEMP=$bin;$env:TMP=$bin
 $log=& $csc @flags @files 2>&1
 if($LASTEXITCODE -ne 0){$log | Write-Host;throw 'Compile failed'}
 if($log){$log|Write-Host}
}finally{$env:TEMP=$oldTemp;$env:TMP=$oldTmp}
$exe
