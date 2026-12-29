[CmdletBinding()]
param(
    [switch]$Package,
    [switch]$Browser,
    [switch]$Regression
)
$ErrorActionPreference = 'Stop'
$previous = [Console]::OutputEncoding
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = (Resolve-Path "$PSScriptRoot/../..").Path
Push-Location $root
try {
    $project = 'experiments/ImperialBank'
    $output = 'artifacts/imperial-bank'
    $build = "$output/sdk"
    $env:BANK_OUTPUT = $output
    $app = "$build/bin/ImperialBank/release/ImperialBank.dll"
    if ($Package -or $Browser) {
        dotnet publish $project -c Release --artifacts-path $build -r win-x64 --self-contained true -p:NuGetAudit=false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$output/play"
        if ($LASTEXITCODE) { throw 'Could not publish game.' }
        $app = "$output/play/ImperialBank.exe"
        (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash | Set-Content "$output/SHA256.txt" -Encoding ascii
        $results = & $app --check
    } else {
        dotnet build $project --artifacts-path $build -c Release -p:NuGetAudit=false
        if ($LASTEXITCODE) { throw 'Could not build game.' }
        $results = dotnet $app --check
    }
    if ($LASTEXITCODE) { throw 'Banking checks failed.' }
    $results | Set-Content "$output/checks.txt" -Encoding UTF8
    $results
    if ($Regression) {
        foreach ($group in @('Finance', 'WinterEconomy')) {
            $test = "Nolan.$group.Tests"
            dotnet build "tests/$test" --artifacts-path "$output/regression" -c Release -p:NuGetAudit=false
            if ($LASTEXITCODE) { throw "Could not build $test." }
            $lines = dotnet "$output/regression/bin/$test/release/$test.dll"
            if ($LASTEXITCODE) { throw "Regression checks failed for $test." }
            $lines | Set-Content "$output/$test.txt" -Encoding UTF8
            $lines | Select-Object -Last 1
        }
    }
    if ($Browser) {
        $lines = node "$project/BrowserCheck.cjs"
        if ($LASTEXITCODE) { throw 'Browser checks failed.' }
        $lines | Set-Content "$output/browser.txt" -Encoding UTF8
        $lines
    }
} finally {
    Pop-Location
    [Console]::OutputEncoding = $previous
}
