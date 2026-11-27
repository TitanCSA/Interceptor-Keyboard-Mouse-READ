param(
    [Parameter(Mandatory)][string]$SignedPayload,
    [Parameter(Mandatory)][string]$RecoveryDirectory
)
$ErrorActionPreference='Stop'
$env:IC_READ_PAYLOAD=(Resolve-Path -LiteralPath $SignedPayload).Path
$env:IC_READ_RECOVERY=(Resolve-Path -LiteralPath $RecoveryDirectory).Path
$root=$PSScriptRoot
$cmake=(Get-Command cmake.exe -ErrorAction Stop).Source
try {
    & $cmake -S $root -B (Join-Path $root 'build') -G 'Visual Studio 17 2022' -A x64
    if($LASTEXITCODE){throw 'CMake configuration failed.'}
    & $cmake --build (Join-Path $root 'build') --config Release --target InterceptorExample InterceptorDiagnosticWorker
    if($LASTEXITCODE){throw 'Native installer components failed to build.'}
    & (Join-Path $root 'InstallerConsole/Build.ps1') -SkipNative -BuildDirectory (Join-Path $root 'build')
    & (Join-Path $root 'InstallerUI/Build.ps1') -SkipNative -BuildDirectory (Join-Path $root 'build')
} finally {
    Remove-Item Env:IC_READ_PAYLOAD,Env:IC_READ_RECOVERY -ErrorAction SilentlyContinue
}
