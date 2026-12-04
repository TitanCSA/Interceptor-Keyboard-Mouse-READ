param(
 [string]$Payload,
 [Parameter(Mandatory)][string]$OutputDirectory,
 [ValidateSet('Both','UI','Console')][string]$Target='Both'
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if(!$Payload){$Payload=Join-Path $root 'UI\Package\Payload'}
$source=(Resolve-Path -LiteralPath $Payload).Path
$m=Get-Content -LiteralPath (Join-Path $source 'NativeRead.json') -Raw | ConvertFrom-Json
if($m.Laboratory -or $m.Version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$'){throw 'Expected a production payload with a four-part version'}
$targetPath=[IO.Path]::GetFullPath($OutputDirectory)
if(Test-Path -LiteralPath $targetPath){throw 'Choose a new output directory'}
New-Item $targetPath -ItemType Directory | Out-Null
$zip=Join-Path $targetPath 'Payload.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$files=@('NativeRead.json','NativeReadSetup.exe',('Driver/'+$m.Driver),('Driver/'+$m.Inf),('Driver/'+$m.Catalog))
if(Test-Path -LiteralPath (Join-Path $source 'Driver/TitanDemoClock.sys')){$files+='Driver/TitanDemoClock.sys'}
$archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($name in $files){
  if([IO.Path]::GetFileName($name) -notmatch '^[A-Za-z0-9.]+$' -or ($name -split '/').Count -gt 2){throw 'Invalid installer payload name'}
  $file=Get-Item -LiteralPath (Join-Path $source $name) -ErrorAction Stop
  if($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Invalid payload file: $name"}
  $entry=$archive.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
  $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
  $input=[IO.File]::OpenRead($file.FullName)
  try{$output=$entry.Open();try{$input.CopyTo($output)}finally{$output.Dispose()}}finally{$input.Dispose()}
 }
}finally{$archive.Dispose()}
$ver=Join-Path $targetPath 'Version.cs'
@('using System.Reflection;','[assembly: AssemblyTitle("Interceptor Keyboard Mouse READ Setup")]',('[assembly: AssemblyVersion("'+$m.Version+'")]'),('[assembly: AssemblyFileVersion("'+$m.Version+'")]')) | Set-Content $ver
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/warnaserror+','/platform:x64','/optimize+',"/win32manifest:$root\SetupLauncher.manifest","/resource:$zip,Payload.zip",'/reference:System.IO.Compression.dll','/reference:System.Management.dll','/reference:System.ServiceProcess.dll','/reference:System.Web.Extensions.dll','/reference:System.Windows.Forms.dll',"$root\SetupLauncher.cs","$root\ReadInstaller.cs","$root\ReadClassFilters.cs","$root\WindowsDriverPackage.cs",$ver)
if($Target -in 'Both','Console'){
 & $csc /target:exe "/out:$targetPath\InterceptorSetupConsole.exe" @common "$root\Console\Launcher.cs"
 if($LASTEXITCODE){throw 'Console launcher build failed'}
}
if($Target -in 'Both','UI'){
 & $csc /target:winexe "/out:$targetPath\InterceptorSetup.exe" @common "$root\UI\Launcher.cs"
 if($LASTEXITCODE){throw 'Graphical launcher build failed'}
}
