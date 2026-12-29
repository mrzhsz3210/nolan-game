#Requires -Version 7.0
[CmdletBinding()]
param([switch]$Package, [switch]$Sweep, [switch]$Browser, [switch]$Tables)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$proj = Join-Path $PSScriptRoot 'Desk/TwoCities.csproj'
$previousEncoding = [Console]::OutputEncoding
if ($Browser) { $Package = $true }
if ($Package -and -not $IsWindows) { throw 'The self-contained desk uses win-x64. Use the plain check on other systems.' }
$out = Join-Path $root $(if ($Package) { 'artifacts/两城经济' } else { 'artifacts/两城经济-复算' })
$mode = if ($Sweep) { '--sweep' } else { '--check' }
Push-Location -LiteralPath $root
try {
    [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
    [IO.Directory]::CreateDirectory($out) | Out-Null
    $dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    if ($Package) {
        $appDir = Join-Path $out 'Windows'
        & $dotnet publish $proj -c Release -r win-x64 --self-contained true -o $appDir -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugSymbols=false -p:DebugType=None
        if ($LASTEXITCODE) { throw 'Publish failed' }
        $entry = Join-Path $appDir 'TwoCities.exe'
        $before = @()
    } else {
        & $dotnet build $proj -c Release
        if ($LASTEXITCODE) { throw 'Build failed' }
        $entry = $dotnet
        $before = @(Join-Path $PSScriptRoot 'Desk/bin/Release/net10.0/TwoCities.dll')
    }
    $report = Join-Path $out '联合验收.txt'
    & $entry @before $mode | Tee-Object -FilePath $report
    if ($LASTEXITCODE) { throw 'Ledger tests failed' }
    & $entry @before --export $out
    if ($LASTEXITCODE) { throw 'Export failed' }
    if ($Tables) {
        python -B -X utf8 (Join-Path $PSScriptRoot 'CheckTables.py') $out
        if ($LASTEXITCODE) { throw 'Independent CSV checks failed' }
    }
    if ($Browser) {
        node (Join-Path $PSScriptRoot 'BrowserCheck.cjs')
        if ($LASTEXITCODE) { throw 'Browser checks failed' }
    }
    if (-not $Package) { return }

    # 仅收指定文件。运行时声明按实际打进 EXE 的两个运行时版本从本机还原缓存取得。
    $depsPath = Join-Path $PSScriptRoot 'Desk/bin/Release/net10.0/win-x64/TwoCities.deps.json'
    $deps = Get-Content -LiteralPath $depsPath -Raw | ConvertFrom-Json -AsHashtable
    $assets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Desk/obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    $files = [ordered]@{'TwoCities.exe'=$entry; '试玩说明.txt'=(Join-Path $PSScriptRoot '试玩说明.txt')}
    foreach ($item in '白榆与铎林-离线对照.html','两城逐月复算.csv','家庭分组月账.csv','五类商铺回单.csv','专项收支与在途.csv','联合验收.txt') {
        $files[$item] = Join-Path $out $item
    }
    foreach ($runtime in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.AspNetCore.App.Runtime.win-x64') {
        $keys = @($deps.libraries.Keys | Where-Object { $_.StartsWith("runtimepack.$runtime/") })
        if ($keys.Count -ne 1) { throw "Missing or ambiguous runtime dependency $runtime" }
        $pkg = ($keys[0] -replace '^runtimepack\.', '').ToLowerInvariant()
        $match = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $pkg } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (-not $match) { throw "Missing runtime notices for $pkg" }
        foreach ($notice in 'LICENSE.TXT','THIRD-PARTY-NOTICES.TXT') {
            $files["runtime/$pkg/$notice"] = Join-Path $match $notice
        }
    }
    $version = (Get-Item -LiteralPath $entry).VersionInfo.ProductVersion
    $manifest = Join-Path $out 'SHA256.txt'
    $hashes = foreach ($file in $files.GetEnumerator()) {
        '{0}  {1}' -f ((Get-FileHash -LiteralPath $file.Value -Algorithm SHA256).Hash.ToLowerInvariant()), $file.Key
    }
    $hashes | Set-Content -LiteralPath $manifest -Encoding utf8
    $files['SHA256.txt'] = $manifest
    $dest = Join-Path $out '白榆与铎林-Windows-x64.zip'
    if (Test-Path -LiteralPath $dest) {
        $dest = Join-Path $out ('白榆与铎林-Windows-x64-{0}.zip' -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    }
    $zip = [IO.Compression.ZipFile]::Open($dest,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try {
        foreach ($file in $files.GetEnumerator()) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.Value,$file.Key,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $zip.Dispose() }
    Write-Output "TwoCities $version"
    Write-Output $dest
    Write-Output (Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash
} finally {
    Pop-Location
    [Console]::OutputEncoding = $previousEncoding
}
