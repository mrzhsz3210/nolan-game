$ErrorActionPreference = 'Stop'
$ref = '297d1db0d067bfd1e45db71b121af19d1d1608d9'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dir = Join-Path $root "artifacts/micro/source-$ref"
New-Item -ItemType Directory -Force -Path $dir | Out-Null
# Read the pinned tree from the shared object database. No build in the macro checkout.
git -C $root archive --format=zip -o "$dir.zip" $ref experiments/Macro/Model
if ($LASTEXITCODE) { throw "Missing git object $ref" }
Expand-Archive -LiteralPath "$dir.zip" -DestinationPath $dir -Force
git -C $root diff --quiet $ref -- src/Nolan.Core
if ($LASTEXITCODE) { throw 'Core differs from the pinned macro reference.' }
Write-Host "Prepared $ref"
