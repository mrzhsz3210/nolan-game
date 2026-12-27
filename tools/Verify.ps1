# Independent .NET checks, then optional Godot and Windows export checks.
[CmdletBinding()]
param(
    [switch]$CoreOnly,
    [switch]$Export,
    [string]$Godot = $env:GODOT_BIN
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# Inspect native exit codes explicitly, including under PowerShell 7.
$PSNativeCommandUseErrorActionPreference = $false
if ($CoreOnly -and $Export) { throw 'Choose either -CoreOnly or -Export.' }
$root = Split-Path -Parent $PSScriptRoot
$game = Join-Path $root 'game'
$checks = Join-Path $root 'artifacts\checks'
$windows = Join-Path $root 'artifacts\windows'
$dotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source

function Invoke-NolanGodot {
    param(
        [string]$Name,
        [string]$Binary,
        [string]$Directory,
        [string[]]$Options,
        [switch]$Scene,
        [switch]$Winter,
        [int]$Timeout = 120
    )
    $log = Join-Path $checks "$Name.log"
    $out = Join-Path $checks "$Name-out.txt"
    $err = Join-Path $checks "$Name-err.txt"
    # Keep the main executable and its output under one process handle.
    $arguments = @('--headless', '--log-file', ('"{0}"' -f $log)) + $Options
    $start = [DateTime]::UtcNow
    $process = Start-Process -FilePath $Binary -WorkingDirectory $Directory -ArgumentList $arguments `
        -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
    try {
        $null = $process.Handle
        if (-not $process.WaitForExit($Timeout * 1000)) {
            $process.Kill()
            throw "$Name timed out. See $checks"
        }
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "$Name exited with $($process.ExitCode). See $checks" }
    }
    finally { $process.Dispose() }
    if (-not (Test-Path -LiteralPath $log -PathType Leaf) -or
        (Get-Item -LiteralPath $log).LastWriteTimeUtc -lt $start.AddSeconds(-2)) {
        throw "No new Godot log for $Name. See $checks"
    }
    $problem = Select-String -LiteralPath @($log, $out, $err) -Pattern '^\s*(?:SCRIPT ERROR|ERROR|WARNING|FATAL):' |
        Select-Object -First 1
    if ($problem) { throw "$Name reported $($problem.Line) See $checks" }
    if (-not (Select-String -LiteralPath $log -Pattern 'Godot Engine v4\.8\.stable\.mono\.' -Quiet)) {
        throw "Expected the Godot 4.8 stable .NET build. See $log"
    }
    if ($Scene) {
        foreach ($marker in 'Loaded Nolan.Core', 'Loaded Nolan.Content', 'Loaded Nolan.Persistence',
            'NOLAN_GRANARY_READY', 'PASS city / reroute', 'PASS overview / stagger', 'NOLAN_GRANARY_PLAYTHROUGH_OK') {
            if (-not (Select-String -LiteralPath $log -Pattern $marker -SimpleMatch -Quiet)) {
                throw "$Name is missing '$marker'. See $log"
            }
        }
    }
    if ($Winter) {
        foreach ($marker in 'NOLAN_WINTER_READY','PASS winter artwork','PASS winter imperial','PASS winter all five',
            'PASS winter alternate route','PASS winter rival and oath','PASS winter 20 live ledgers','PASS winter chapter index','PASS winter hearing and cabinet','PASS winter economy 20 comparisons','PASS winter politics 16 comparisons',
            'PASS winter office 25 comparisons','PASS winter fork and comparisons',
            'PASS winter recover damaged resume','NOLAN_WINTER_PLAYTHROUGH_OK') {
            if (-not (Select-String -LiteralPath $log -Pattern $marker -SimpleMatch -Quiet)) {
                throw "$Name is missing '$marker'. See $log"
            }
        }
    }
    Write-Host "PASS $Name"
}

Push-Location -LiteralPath $root
try {
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -notmatch '^10\.0\.[0-9]+$') { throw "Expected .NET SDK 10.0.x, got $sdk" }
    Write-Host "SDK $sdk"
    & $dotnet build Nolan.slnx -c Release --nologo -v:minimal
    if ($LASTEXITCODE -ne 0) { throw 'Independent solution build failed.' }
    $consoleDir = Join-Path $root 'src\Nolan.Console\bin\Release\net10.0'
    $deps = Get-Content -LiteralPath (Join-Path $consoleDir 'Nolan.Console.deps.json') -Raw | ConvertFrom-Json
    if ($deps.libraries.PSObject.Properties.Name -match '^Godot') {
        throw 'A Godot library leaked into the standalone console dependency graph.'
    }
    $report = & $dotnet (Join-Path $consoleDir 'Nolan.Console.dll')
    if ($LASTEXITCODE -ne 0 -or -not ($report -match '^NOLAN_CONSOLE_OK')) { throw 'Standalone smoke check failed.' }
    $report | Write-Host
    $suites = @(
        'Nolan.Timeline.Tests', 'Nolan.Narrative.Tests', 'Nolan.Assembly.Tests', 'Nolan.Integration.Tests',
        'Nolan.Rules.Tests', 'Nolan.Statuses.Tests', 'Nolan.Chance.Tests', 'Nolan.Decisions.Tests',
        'Nolan.Operations.Tests', 'Nolan.Finance.Tests',
        'Nolan.WinterPolitics.Tests', 'Nolan.WinterOffice.Tests', 'Nolan.WinterEconomy.Tests', 'Nolan.Winter.Tests'
    )
    foreach ($suite in $suites) {
        Write-Host "Running $suite"
        & $dotnet (Join-Path $root "tests\$suite\bin\Release\net10.0\$suite.dll")
        if ($LASTEXITCODE -ne 0) {
            Write-Host "FAIL $suite exited with $LASTEXITCODE"
            exit $LASTEXITCODE
        }
    }
    & $dotnet (Join-Path $root 'tests\Nolan.Winter.Tests\bin\Release\net10.0\Nolan.Winter.Tests.dll') --study --check
    if ($LASTEXITCODE -ne 0) { throw 'Winter comparison failed. Inspect the generated ledger.' }
    & $dotnet run --project 'tests/Nolan.GranaryClient.Tests' -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Granary client adapter checks failed.' }
    Write-Host 'PASS independent .NET'
    if ($CoreOnly) { return }

    if (-not $Godot -or -not (Test-Path -LiteralPath $Godot -PathType Leaf)) {
        throw 'Set GODOT_BIN or use -Godot with the path to the Godot 4.8 .NET editor executable.'
    }
    $Godot = (Resolve-Path -LiteralPath $Godot).ProviderPath
    if ($Godot -match '_console\.exe$') { throw 'Use the main editor executable, without the _console suffix.' }
    $packages = Join-Path (Split-Path -Parent $Godot) 'GodotSharp\Tools\nupkgs'
    if (-not (Test-Path -LiteralPath (Join-Path $packages 'Godot.NET.Sdk.4.8.0.nupkg'))) {
        throw "Missing Godot .NET SDK package in $packages"
    }
    $null = New-Item -ItemType Directory -Path $checks -Force
    & $dotnet build 'game\Nolan.Game.csproj' -c Debug --nologo -v:minimal "-p:RestoreAdditionalProjectSources=$packages"
    if ($LASTEXITCODE -ne 0) { throw 'C# scene build failed.' }
    $projectArgs = @('--path', ('"{0}"' -f $game))
    $editorArgs = $projectArgs + @('--language', 'zh_CN')
    Invoke-NolanGodot -Name 'import' -Binary $Godot -Directory $game -Options ($editorArgs + @('--import'))
    $playthrough = @('--fixed-fps', '30', '--', '--check-granary')
    Invoke-NolanGodot -Name 'scene' -Binary $Godot -Directory $game -Options ($projectArgs + $playthrough) -Scene
    $winterArgs = @('--fixed-fps', '30', '--', '--check-winter')
    Invoke-NolanGodot -Name 'winter-scene' -Binary $Godot -Directory $game -Options ($projectArgs + $winterArgs) -Winter -Timeout 240
    if ($Export) {
        $null = New-Item -ItemType Directory -Path $windows -Force
        $exe = Join-Path $windows 'Nolan.exe'
        $begin = [DateTime]::UtcNow
        $exportArgs = $editorArgs + @('--export-release', '"Windows Desktop"', ('"{0}"' -f $exe))
        Invoke-NolanGodot -Name 'export' -Binary $Godot -Directory $game -Options $exportArgs -Timeout 600
        $pck = Get-Item -LiteralPath (Join-Path $windows 'Nolan.pck')
        if ($pck.Length -eq 0 -or $pck.LastWriteTimeUtc -lt $begin.AddSeconds(-2)) { throw 'No fresh resource pack.' }
        Invoke-NolanGodot -Name 'standalone' -Binary $exe -Directory $windows -Options $playthrough -Scene
        Invoke-NolanGodot -Name 'winter-standalone' -Binary $exe -Directory $windows -Options $winterArgs -Winter -Timeout 240
        Write-Host "Windows x64 export at $windows"
    }
    Write-Host "Logs at $checks"
}
finally { Pop-Location }
