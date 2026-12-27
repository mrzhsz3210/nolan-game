#requires -Version 7.0
<#
.SYNOPSIS
    校读白榆冬赈的 Windows 导出件，使用显卡与当前系统字体。直接验原件或中文路径下的解压件。
.EXAMPLE
    ./tools/TestWinterPackage.ps1 -Folder ./artifacts/白榆冬赈
.EXAMPLE
    ./tools/TestWinterPackage.ps1 -Width 1536 -Height 960 -ProofOnly
#>
[CmdletBinding()]
param(
    [string]$Folder = (Join-Path $PSScriptRoot '../artifacts/windows'),
    [ValidateRange(640, 8192)][int]$Width = 1280,
    [ValidateRange(480, 4320)][int]$Height = 720,
    [switch]$ProofOnly,
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$RunName = 'winter-' + [guid]::NewGuid().ToString('N')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw '需要带图形驱动的 Windows。' }
$place = (Get-Item -LiteralPath $Folder).FullName
$app = Join-Path $place 'Nolan.exe'
$pack = Join-Path $place 'Nolan.pck'
$runtime = Join-Path $place 'data_Nolan.Game_windows_x86_64'
foreach ($file in $app, $pack, (Join-Path $runtime 'Nolan.Game.dll'), (Join-Path $runtime 'Nolan.Content.dll')) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "缺少导出文件 $file" }
}

if (Test-Path -LiteralPath (Join-Path $place '先读我.txt')) {
    foreach ($page in '玩家手册', '逐章试验记录', '白榆收讫簿', '试演约定') {
        $html = [IO.File]::ReadAllText((Join-Path $place "$page.html"))
        if (!$html.Contains('<h1') -or $html -match '(?i)<script|<img|<iframe|<object') { throw "$page 不是离线手册。" }
        foreach ($anchor in [regex]::Matches($html, 'href="([^"]+)"')) {
            $link = [uri]::UnescapeDataString($anchor.Groups[1].Value)
            if ($link.StartsWith('#')) {
                if (!$html.Contains('id="' + $link.Substring(1) + '"')) { throw "$page 中缺少锚点 $link" }
            } elseif ($link -notmatch '^[\p{L}\p{N}]+\.html$' -or !(Test-Path -LiteralPath (Join-Path $place $link) -PathType Leaf)) {
                throw "$page 中链接不可用 $link"
            }
        }
        if ($page -eq '逐章试验记录') {
            $ids = @([regex]::Matches($html, 'type="checkbox" aria-label="已核对 (\d+) ') | ForEach-Object { [int]$_.Groups[1].Value })
            if ($ids.Count -lt 51 -or ($ids -join ',') -ne ((0..($ids.Count - 1)) -join ',')) { throw '手册试验章号不连贯。' }
            Write-Host "PASS $($ids.Count) chapters"
        }
    }
    Write-Host 'PASS offline manual links'
}

# 截图与临时档放在程序所在目录的同级 checks。日志单独存放，避免不同解压件相互覆盖。
$checks = Join-Path $PSScriptRoot '../artifacts/checks'
$logs = [IO.Directory]::CreateDirectory($checks).FullName
$log = Join-Path $logs "$RunName.log"
if (Test-Path -LiteralPath $log) { throw "记录已经存在，请另取 -RunName。$log" }
$proof = if ($ProofOnly) { '--proof-only' } else { '--proof' }
$options = @('--windowed', '--resolution', "$($Width)x$Height", '--log-file', ('"' + $log + '"'),
             '--fixed-fps', '30', '--', '--check-winter', '--screens', $proof)
Write-Host "Windows $($Width)x$Height   $log"
$process = Start-Process -FilePath $app -WorkingDirectory $place -ArgumentList $options -PassThru -WindowStyle Hidden
if (!$process.WaitForExit(480000)) {
    $process.Kill()
    throw "八分钟内未完成。详见 $log"
}
$lines = Get-Content -LiteralPath $log -Encoding utf8
$lines | Select-Object -Last 24
if ($process.ExitCode -ne 0 -or ($lines -match '^(CHECK_TEXT|CHECK_BUTTON|ERROR|SCRIPT ERROR|FATAL|WARNING)')) {
    throw "启动、交互或排版未通过。详见 $log"
}
foreach ($required in 'NOLAN_WINTER_READY', "($Width, $Height) / Windows", 'PASS winter artwork', 'PASS winter print proofs') {
    if (!($lines -match [regex]::Escape($required))) { throw "未见 $required 。详见 $log" }
}
if (!$ProofOnly -and !($lines -match '^NOLAN_WINTER_PLAYTHROUGH_OK [1-9]\d* UI clicks')) { throw "未走完实机路径。详见 $log" }
Write-Host "PASS $RunName"
