param(
 [Parameter(Mandatory)][string]$Payload,
 [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$source=(Resolve-Path -LiteralPath $Payload).Path
$m=Get-Content -LiteralPath (Join-Path $source 'NativeRead.json') -Raw | ConvertFrom-Json
if($m.Laboratory -or $m.Version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$'){throw 'Expected a production payload with a four-part version'}
$target=[IO.Path]::GetFullPath($OutputDirectory)
if(Test-Path -LiteralPath $target){throw 'Choose a new output directory'}
New-Item $target -ItemType Directory | Out-Null
$zip=Join-Path $target 'Payload.zip'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($source,$zip)
$ver=Join-Path $target 'Version.cs'
@('using System.Reflection;','[assembly: AssemblyTitle("Interceptor Keyboard Mouse READ Setup")]',('[assembly: AssemblyVersion("'+$m.Version+'")]'),('[assembly: AssemblyFileVersion("'+$m.Version+'")]')) | Set-Content $ver
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/warnaserror+','/platform:x64','/optimize+',"/win32manifest:$root\SetupLauncher.manifest","/resource:$zip,Payload.zip",'/reference:System.IO.Compression.dll','/reference:System.Windows.Forms.dll',"$root\SetupLauncher.cs",$ver)
& $csc /target:exe "/out:$target\InterceptorSetupConsole.exe" @common "$root\Console\Launcher.cs"
if($LASTEXITCODE){throw 'Console launcher build failed'}
& $csc /target:winexe "/out:$target\InterceptorSetup.exe" @common "$root\UI\Launcher.cs"
if($LASTEXITCODE){throw 'Graphical launcher build failed'}
