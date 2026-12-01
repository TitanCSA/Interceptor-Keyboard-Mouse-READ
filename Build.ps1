param(
 [ValidateSet('All','SDK','Native','InstallerUI','InstallerConsole','ExamplesConsole','ExamplesUI')][string]$Target='All',
 [string]$BuildDirectory=(Join-Path $PSScriptRoot 'obj\PublicBuild')
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$build=[IO.Path]::GetFullPath($BuildDirectory)
if($Target -in 'All','Native','ExamplesConsole','ExamplesUI'){
 & cmake.exe -S $root -B $build -G 'Visual Studio 17 2022' -A x64
 if($LASTEXITCODE){throw 'CMake configuration failed'}
 $arguments=@('--build',$build,'--config','Release','--parallel')
 if($Target -eq 'ExamplesConsole'){
  $names=@(Get-ChildItem "$root\Examples\Console" -Filter '*.cpp' -File | Select-Object -ExpandProperty BaseName)
  $arguments+=@('--target')+$names
 }elseif($Target -eq 'ExamplesUI'){
  $arguments+=@('--target','InterceptorViewerBridge')
 }
 & cmake.exe @arguments
 if($LASTEXITCODE){throw 'READ examples build failed'}
}
if($Target -in 'All','ExamplesUI'){
 & "$root\Examples\UI\Build.ps1" -BridgePath "$build\Release\InterceptorViewerBridge.dll" `
     -OutputDirectory "$build\Viewer" -IntermediateDirectory "$build\ViewerIntermediate"
}
if($Target -in 'All','InstallerUI','InstallerConsole'){
 $mode=switch($Target){'InstallerUI'{'UI'} 'InstallerConsole'{'Console'} default{'Both'}}
 $output=Join-Path $build ('Installers-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
 & "$root\Installer\Build.ps1" -OutputDirectory $output -Target $mode
 Write-Host "Installers: $output"
}
if($Target -eq 'SDK'){Write-Host "Demo READ SDK: $root\InterceptorRead\InterceptorRead.h and InterceptorRead.cpp"}
