[CmdletBinding()]
param([switch]$Package,[switch]$Browser)
$ErrorActionPreference='Stop'
$previousEncoding=[Console]::OutputEncoding
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$root=(Resolve-Path "$PSScriptRoot/../..").Path
Push-Location $root
try {
    & "$PSScriptRoot/Prepare.ps1"
    $output='artifacts/micro'
    dotnet build experiments/Micro -c Release
    if ($LASTEXITCODE) { throw 'Build failed' }
    $exe='experiments/Micro/bin/Release/net10.0/WhiteElm.dll'
    if ($Package -or $Browser) {
        dotnet publish experiments/Micro -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$output/play"
        if ($LASTEXITCODE) { throw 'Packaging failed' }
        $exe="$output/play/WhiteElm.exe"
        (Get-FileHash $exe -Algorithm SHA256).Hash | Set-Content "$output/SHA256.txt" -Encoding ascii
    }
    function Invoke-ElmReport([string]$Option,[string]$Report) {
        if ($exe.EndsWith('.dll')) { $data=dotnet $exe $Option }
        else { $data=& $exe $Option }
        if ($LASTEXITCODE) { throw "Run failed $Option" }
        $data | Set-Content "$output/$Report" -Encoding UTF8
    }
    Invoke-ElmReport '--check' 'checks.txt'
    Get-Content "$output/checks.txt" -Encoding UTF8
    Invoke-ElmReport '--years' 'years.csv'
    Invoke-ElmReport '--sample' 'bridge.json'
    if ($Browser) {
        node experiments/Micro/BrowserCheck.cjs
        if ($LASTEXITCODE) { throw 'Browser test failed' }
    }
} finally { Pop-Location; [Console]::OutputEncoding=$previousEncoding }
