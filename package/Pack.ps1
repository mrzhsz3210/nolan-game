#Requires -Version 7.0
[CmdletBinding()]
param([switch]$Check)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version=([xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Version.props'))).Project.PropertyGroup.NolanPracticeVersion
$tag="Nolan-Economy-Practice-$version"
$work=Join-Path $root ('artifacts/practice/'+[IO.Path]::GetRandomFileName())
$stage=Join-Path $work 'bundle'
$feed=Join-Path $stage 'feed'
$pack=Join-Path $PSScriptRoot 'pack/Nolan.EmpireEconomy.Package.csproj'
$zip=Join-Path $work "$tag.zip"
[IO.Directory]::CreateDirectory($feed) | Out-Null
[IO.Directory]::CreateDirectory((Join-Path $stage 'Labs')) | Out-Null

# 每次都在新目录操作，只选这几份教学文件。编译目录、旧存档和个人 NuGet 配置不打包。
$include=@('README.md','Program.cs','Version.props','Nolan.Practice.csproj','NuGet.Config',
    'Labs/Magic.cs','Labs/Bank.cs','Labs/Checkpoint.cs','Labs/Ledger.cs')
foreach($item in $include) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $item) -Destination (Join-Path $stage $item)
}
Copy-Item -LiteralPath (Join-Path $root 'global.json') -Destination $stage
$include+='global.json'
$dotnet=(Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
Push-Location $root
try {
    # 独立编译，避免复用开发目录下带调试路径的程序集。
    $compiler=Join-Path $work 'compiler'
    & $dotnet pack $pack -c Release --artifacts-path $compiler --output $feed "-p:Version=$version" `
        "-p:EngineOutput=$compiler/bin/EmpireEconomy/release" -p:DebugType=None -p:DebugSymbols=false -p:NuGetAudit=false
    if($LASTEXITCODE){throw '引擎打包失败'}
    $file="feed/Nolan.EmpireEconomy.$version.nupkg"
    $archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $stage $file))
    try {
        $list=@($archive.Entries.FullName)
        foreach($entry in 'README.md','Nolan.EmpireEconomy.nuspec','lib/net10.0/Nolan.Core.dll','lib/net10.0/EmpireEconomy.dll'){
            if($entry -notin $list){throw "缺少 $entry"}
        }
        if($list | Where-Object {$_ -match '(^/|\.\.|\\|[.](?:pdb|json|cs|exe)$)'}){throw 'NuGet 包内有意外路径'}
        foreach($dll in $archive.Entries | Where-Object { $_.Name -like '*.dll' }){
            $stream=$dll.Open()
            $copy=[IO.MemoryStream]::new()
            try {
                $stream.CopyTo($copy)
                $raw=[Text.Encoding]::UTF8.GetString($copy.ToArray())
                if($raw.Contains($root) -or $raw.Contains($root.Replace('\','/')) -or $raw.Contains('.pdb')){
                    throw "请检查 $($dll.Name) 的编译目录与调试引用"
                }
            } finally { $stream.Dispose(); $copy.Dispose() }
        }
    } finally { $archive.Dispose() }
    $include+=$file
    $sums=foreach($entry in $include){
        $digest=(Get-FileHash -LiteralPath (Join-Path $stage $entry) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$digest  $entry"
    }
    $sums|Set-Content -LiteralPath (Join-Path $stage 'SHA256SUMS.txt') -Encoding utf8
    $include+='SHA256SUMS.txt'
    $bundle=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try {
        foreach($entry in $include){
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($bundle,(Join-Path $stage $entry),$entry,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $bundle.Dispose() }
    if($Check){
        $trial=Join-Path $work 'unpacked'
        [IO.Compression.ZipFile]::ExtractToDirectory($zip,$trial)
        $oldCache=$env:NUGET_PACKAGES
        $oldNotify=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE
        try {
            $env:NUGET_PACKAGES=Join-Path $work 'empty-cache'
            $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
            $project=Join-Path $trial 'Nolan.Practice.csproj'
            & $dotnet restore $project --configfile (Join-Path $trial 'NuGet.Config') --no-http-cache --force
            if($LASTEXITCODE){throw '离线还原未通过'}
            $info=Get-Content -Raw -LiteralPath (Join-Path $trial 'obj/project.assets.json') | ConvertFrom-Json -AsHashtable
            $lib=$info.libraries["Nolan.EmpireEconomy/$version"]
            $sources=@($info.project.restore.sources.Keys)
            if($info.libraries.Count -ne 1 -or $lib.type -ne 'package' -or $sources.Count -ne 1 -or
                [IO.Path]::GetFullPath($sources[0]) -ne [IO.Path]::GetFullPath((Join-Path $trial 'feed'))){
                throw '依赖必须只有随附的本地包，且只读取解压后的 feed 目录'
            }
            & $dotnet run -c Release --project $project --no-restore -- --check
            if($LASTEXITCODE){throw '离线教学检查未通过'}
        } finally {
            $env:NUGET_PACKAGES=$oldCache
            $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$oldNotify
        }
    }
    $digest=(Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
    "$digest  $([IO.Path]::GetFileName($zip))" | Set-Content -LiteralPath "$zip.sha256" -Encoding utf8
    Write-Output "ZIP $zip"
    Write-Output "SHA-256 $digest"
} finally { Pop-Location }
