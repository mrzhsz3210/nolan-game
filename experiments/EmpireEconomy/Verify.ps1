#Requires -Version 7.0
[CmdletBinding()]
param([switch]$Package,[switch]$Browser,[switch]$Quick,[switch]$Stress)

Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$path=Join-Path $root 'artifacts/诺岚二十年'
$book=Join-Path $path '核账'
$review=Join-Path $PSScriptRoot 'Review/EmpireReview.csproj'
$cli=Join-Path $PSScriptRoot 'Engine/Cli/EmpireCli.csproj'
$desk=Join-Path $PSScriptRoot 'Desk/NationalDesk.csproj'
if ($Browser) { $Package=$true }
if ($Quick -and $Stress) {throw '快验与逐城压力验收请分开运行。'}
if ($Package -and ($Quick -or -not $IsWindows)) {throw '便携包需要 Windows 和完整核账。'}
[IO.Directory]::CreateDirectory($book) | Out-Null
$dotnet=(Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
function Invoke-EconomyRun([string]$Project,[string]$Log,[string[]]$Params) {
    & $dotnet run --project $Project -c Release --no-launch-profile -- @Params | Tee-Object -FilePath (Join-Path $book $Log)
    if ($LASTEXITCODE -ne 0){throw "项目复算未通过 $Project"}
}
$before=[Console]::OutputEncoding
Push-Location -LiteralPath $root
try {
    [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
    if($Quick) {
        Invoke-EconomyRun $review '自动托管快验.txt' @('--smoke')
        return
    }
    Invoke-EconomyRun $cli '引擎与分项检查.txt' @('--check')
    Invoke-EconomyRun $review '独立核账.txt' @('--out',$book)
    if($Stress){Invoke-EconomyRun $review '逐城断运.txt' @('--stress')}
    if(-not $Package){
        Invoke-EconomyRun $desk '年鉴检查.txt' @('--check')
        return
    }
    $runtime='win-x64'
    $dist=Join-Path $path 'Windows'
    $exe=Join-Path $dist 'NationalDesk.exe'
    & $dotnet publish $desk -c Release -r $runtime --self-contained true -o $dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugSymbols=false -p:DebugType=None
    if($LASTEXITCODE -ne 0){throw '便携版发布失败'}
    & $exe --check | Tee-Object -FilePath (Join-Path $book '年鉴检查.txt')
    if($LASTEXITCODE -ne 0){throw '便携版年鉴检查失败'}
    if($Browser) {
        node (Join-Path $PSScriptRoot 'Review/BrowserCheck.cjs') $exe (Join-Path $book '诺岚的二十年.html') (Join-Path $path '交互复核')
        if($LASTEXITCODE -ne 0){throw '浏览器交互检查失败'}
    }
    $files=[ordered]@{
        'NationalDesk.exe'=$exe
        '开始试玩.txt'=(Join-Path $PSScriptRoot '开始试玩.txt')
        '诺岚的二十年.html'=(Join-Path $book '诺岚的二十年.html')
    }
    foreach ($file in '二十年年末与全年.csv','二十年逐月对照.csv','独立核账.txt','引擎与分项检查.txt','年鉴检查.txt') {
        $files["核账/$file"]=Join-Path $book $file
    }
    if($Stress){$files['核账/逐城断运.txt']=Join-Path $book '逐城断运.txt'}
    foreach($item in $files.GetEnumerator()) {
        if($item.Key -notlike '*.txt') {continue}
        $logText=[IO.File]::ReadAllText($item.Value)
        if($logText -match '(?i)([a-z]:[\\/]|[/\\]Users[/\\]|AppData[/\\]|Desktop[/\\]|[.]codex[/\\]|\uFFFD)'){
            throw "请先复核 $($item.Key) 中的外部路径或乱码"
        }
    }
    # 由已发布的依赖清单确定实际运行时许可，不把整个还原缓存或开发目录装进便携包。
    $deps=Get-Content -LiteralPath (Join-Path $PSScriptRoot "Desk/bin/Release/net10.0/$runtime/NationalDesk.deps.json") -Raw | ConvertFrom-Json -AsHashtable
    $assets=Get-Content -LiteralPath (Join-Path $PSScriptRoot "Desk/obj/project.assets.json") -Raw | ConvertFrom-Json -AsHashtable
    foreach($type in 'Microsoft.NETCore.App','Microsoft.AspNetCore.App'){
        $names=@($deps.libraries.Keys | Where-Object { $_.StartsWith("runtimepack.$type.Runtime.$runtime/") })
        if ($names.Count -ne 1){throw "无法确认 $type 的版本"}
        $name=($names[0] -replace '^runtimepack\.','').ToLowerInvariant()
        $folder=$assets.packageFolders.Keys | ForEach-Object {Join-Path $_ $name} | Where-Object {Test-Path -LiteralPath $_ -PathType Container} | Select-Object -First 1
        if(-not $folder){throw "缺少 $name"}
        foreach($f in 'LICENSE.TXT','THIRD-PARTY-NOTICES.TXT'){$files["runtime/$name/$f"]=Join-Path $folder $f}
    }
    $sums=Join-Path $path 'SHA256SUMS.txt'
    $lines=foreach ($f in $files.GetEnumerator()){ '{0}  {1}' -f (Get-FileHash -LiteralPath $f.Value -Algorithm SHA256).Hash.ToLowerInvariant(),$f.Key }
    $lines | Set-Content -LiteralPath $sums -Encoding utf8
    $files['SHA256SUMS.txt']=$sums
    $dest=Join-Path $path '诺岚帝国统计年鉴-win-x64.zip'
    if(Test-Path -LiteralPath $dest){$dest=Join-Path $path ('诺岚帝国统计年鉴-win-x64-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff')+'.zip')}
    $archive=[IO.Compression.ZipFile]::Open($dest,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try {
        foreach($f in $files.GetEnumerator()){
           [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$f.Value,$f.Key,[IO.Compression.CompressionLevel]::Optimal)|Out-Null
        }
    } finally { $archive.Dispose() }
    $hash=(Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($dest))" | Set-Content -LiteralPath "$dest.sha256" -Encoding utf8
    Write-Output "版本 $((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion)"
    Write-Output "包 $dest"
    Write-Output "SHA-256 $hash"
} finally {
    [Console]::OutputEncoding=$before
    Pop-Location
}
