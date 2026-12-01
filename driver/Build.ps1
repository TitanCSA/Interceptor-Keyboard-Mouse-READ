param([string]$OutputDirectory = (Join-Path $PSScriptRoot '..\bin\SignedDriver'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$payload = Join-Path $root 'Installer\UI\Package\Payload\Driver'
$product = Get-Content -LiteralPath (Join-Path $root 'Product.json') -Raw | ConvertFrom-Json
$driver = Join-Path $payload $product.DriverFile
$files = @(Get-ChildItem -LiteralPath $payload -File)
$catalog = @($files | Where-Object Extension -eq '.cat')
if(!(Test-Path -LiteralPath $driver) -or $catalog.Count -ne 1){throw 'Expected the signed READ driver and catalog.'}
foreach($file in $files | Where-Object Extension -in '.cat','.sys'){
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if($signature.Status -ne 'Valid' -or
       $signature.SignerCertificate.Subject -notlike 'CN=Microsoft Windows Hardware Compatibility Publisher,*'){
        throw "Microsoft signature verification failed for $($file.Name)."
    }
}
New-Item $OutputDirectory -ItemType Directory -Force | Out-Null
foreach($file in $files){Copy-Item -LiteralPath $file.FullName -Destination $OutputDirectory -Force}
Write-Host "Microsoft-signed READ payload: $OutputDirectory"
