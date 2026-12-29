[CmdletBinding()]
param(
    [switch]$Package,
    [switch]$Browser,
    [switch]$Regression
)
$ErrorActionPreference = 'Stop'
$previous = [Console]::OutputEncoding
$oldBankOutput = $env:BANK_OUTPUT
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = (Resolve-Path "$PSScriptRoot/../../..").Path
Push-Location $root
try {
    $project = 'experiments/ImperialBank/Operations'
    $output = 'artifacts/imperial-bank-v2'
    $build = "$output/sdk"
    $env:BANK_OUTPUT = $output
    $app = "$build/bin/BankOperations/release/BankOperations.dll"
    if ($Package -or $Browser) {
        dotnet publish $project -c Release --artifacts-path $build -r win-x64 --self-contained true -p:NuGetAudit=false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$output/play"
        if ($LASTEXITCODE) { throw 'Could not publish banking trial.' }
        $app = "$output/play/BankOperations.exe"
        (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash | Set-Content "$output/SHA256.txt" -Encoding ascii
    } else {
        dotnet build $project --artifacts-path $build -c Release -p:NuGetAudit=false
        if ($LASTEXITCODE) { throw 'Could not build banking trial.' }
    }
    foreach ($report in @('check','compare')) {
        if ($app.EndsWith('.dll')) { $results = dotnet $app "--$report" }
        else { $results = & $app "--$report" }
        if ($LASTEXITCODE) { throw "Banking trial failed at $report" }
        if ($report -eq 'check') {
            $results | Set-Content "$output/checks.txt" -Encoding UTF8
            $results
        } else {
            $results | Set-Content "$output/compare.csv" -Encoding UTF8
            if ($results.Count -ne 337) { throw 'Incomplete report.' }
        }
    }
    if ($Regression) {
        $checks = @{
            'ImperialBank' = 'experiments/ImperialBank/ImperialBank.csproj'
            'Nolan.Finance.Tests' = 'tests/Nolan.Finance.Tests'
            'Nolan.WinterEconomy.Tests' = 'tests/Nolan.WinterEconomy.Tests'
        }
        foreach ($test in $checks.Keys) {
            dotnet build $checks[$test] --artifacts-path "$output/regression" -c Release -p:NuGetAudit=false
            if ($LASTEXITCODE) { throw "Could not build $test." }
            $options = @()
            if ($test -eq 'ImperialBank') { $options = @('--check') }
            $lines = dotnet "$output/regression/bin/$test/release/$test.dll" @options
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
    $env:BANK_OUTPUT = $oldBankOutput
}
