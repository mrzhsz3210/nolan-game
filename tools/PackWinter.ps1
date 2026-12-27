#requires -Version 7.0
<#
.SYNOPSIS
    将已导出的白榆冬赈 Windows x64 程序和离线手册装入本机 ZIP，再解压核验。
.EXAMPLE
    ./tools/PackWinter.ps1 -Name 白榆冬赈复验
.EXAMPLE
    ./tools/PackWinter.ps1 -Retake
    在单独的复验目录里保留相同的程序目录名和压缩包名。
#>
[CmdletBinding()]
param(
    [ValidateNotNullOrEmpty()][string]$Name = '白榆冬赈',
    [switch]$Retake
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$docs = Join-Path $root 'docs/winter'
$artifacts = Join-Path $root 'artifacts'
$windows = Join-Path $artifacts 'windows'
$pages = '玩家手册', '逐章试验记录', '白榆收讫簿', '试演约定'
$runtime = 'data_Nolan.Game_windows_x86_64'
$readme = '先读我.txt'

# -Name 只允许一个本地目录名。旧包和未完成的现场都保留。
if ($Name -notmatch '^[\p{L}\p{N}_-][\p{L}\p{N}_. -]*\z' -or $Name.EndsWith('.') -or $Name.EndsWith(' ') -or
    $Name -match '^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(\.|$)' -or $Name -eq 'checkzip') {
    throw '请用 -Name 指定单个本地文件夹名，可用汉字、字母、数字、空格、点、短横线和下划线。'
}
$outputFolder = $artifacts
if ($Retake) {
    $outputFolder = Join-Path $artifacts 'retakes' ([guid]::NewGuid().ToString('N'))
    $null = [IO.Directory]::CreateDirectory($outputFolder)
}
$destination = Join-Path $outputFolder $Name
$zip = Join-Path $outputFolder "$Name-Windows-x64.zip"
foreach ($target in $destination, $zip) {
    if (Test-Path -LiteralPath $target) {
        throw "已存在 $target 。请用 -Name 指定新的名称，例如 -Name 白榆冬赈复验。"
    }
}

function Get-WinterPage([string]$Page) {
    $source = [IO.File]::ReadAllText((Join-Path $docs "$Page.md"))
    if ($Page -eq '白榆收讫簿') {
        # 复算入口属于源码仓库，保留原表和说明，不把开发命令带给试玩者。
        $source = $source.Replace('[复算程序](../../tests/Nolan.Winter.Tests/WinterStudy.cs)', '复算程序')
        $source = $source -replace '(?m)^在仓库根目录执行 .*--study.*$', ''
    }
    $body = (ConvertFrom-Markdown -InputObject $source).Html
    if ($body -notmatch '<h1\b') { throw "$Page.md 缺少标题。" }
    # Markdig 会对中文文件名进行 URL 编码。只准指向随包的手册和本页锚点。
    $body = $body -replace '<a href="([^"]+)"', {
        $link = [Uri]::UnescapeDataString($_.Groups[1].Value) -replace '^\./', ''
        $link = $link -replace '\.md(?=#|$)', '.html'
        $file = ($link -split '#', 2)[0]
        if (($file -and $file -cnotin $pageFiles) -or $link -notmatch '^[^#"]*(#[\w-]+)?$') {
            throw "$Page.md 引用未随包的链接 $link"
        }
        '<a href="' + $link + '"'
    }
    $layout = 'reading'
    $paper = 'portrait'
    $tip = '按 Ctrl + P 打印或另存为 PDF'
    if ($Page -in '逐章试验记录', '白榆收讫簿') {
        $layout = 'tables'
        $paper = 'landscape'
    }
    if ($Page -eq '逐章试验记录') {
        $body = $body -replace '<td>\s*□\s*</td>(\s*<td><strong>([^<]+)</strong>)',
            '<td class="mark"><input type="checkbox" aria-label="已核对 $2"></td>$1'
        if ($body.Contains('□') -or !$body.Contains('type="checkbox"')) {
            throw '逐章试验记录里有未识别的勾选栏，请检查专题列。'
        }
        $body = $body -replace '<table>(\s*<thead>\s*<tr>\s*<th>试玩</th>)', '<table class="checklist">$1'
        $tip = '勾选只留在当前页。离开前按 Ctrl + P 打印或另存为 PDF。'
    }
    $body = $body -replace '<table\b', '<div class="roll"><table' -replace '</table>', '</table></div>'
    $navigation = foreach ($title in $pages) {
        $current = if ($title -eq $Page) { ' aria-current="page"' } else { '' }
        '<a href="' + $title + '.html"' + $current + '>' + $title + '</a>'
    }
    $contents = foreach ($heading in [regex]::Matches($body, '<h2 id="([^"]+)">(.+?)</h2>')) {
        '<a href="#' + $heading.Groups[1].Value + '">' + $heading.Groups[2].Value + '</a>'
    }
    $folio = '{0:D2}' -f (1 + [array]::IndexOf($pages, $Page))
    @"
<!doctype html>
<html lang="zh-Hans">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>$Page · 白榆冬赈 · 道阻且长</title>
<style>
@page { size: A4 $paper; margin: 14mm 13mm }
$style
</style>
</head>
<body id="top" class="$layout">
<header>
  <div class="mast"><span>道阻且长　／　白榆冬赈</span><span>本机试演　·　$folio / 04</span></div>
  <nav aria-label="随包手册">$($navigation -join ' ')</nav>
</header>
<main>
  <aside>
    <div class="guide">本页目录 <span>$tip</span></div>
    <nav aria-label="本页目录">$($contents -join ' ')</nav>
  </aside>
  <article>$body</article>
  <footer><span>白榆冬赈　／　$folio　$Page</span><a href="#top">回到页首 ↑</a></footer>
</main>
</body>
</html>
"@
}

$style = @'
:root { --ink: #10222b; --paper: #f6eedd; --gold: #dbb96f; --bronze: #755119;
  --rule: #cabb9e; --head: "宋体", SimSun, serif; --width: 54rem }
* { box-sizing: border-box }
body { margin: 0; color: var(--ink); background: var(--paper); line-height: 1.85;
  font-family: "微软雅黑", "Microsoft YaHei", sans-serif; overflow-wrap: anywhere }
.tables { --width: 82rem }
header { background: var(--ink); color: var(--paper); border-bottom: 3px solid var(--gold) }
header > *, main { width: min(92%, var(--width)); margin: auto }
.mast, footer, .guide { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: .3em 1em }
.mast { padding: 1.5rem 0 .8rem; color: var(--gold); font: bold 1.15rem/1.6 var(--head); letter-spacing: .08em }
.mast span + span, .guide span, footer { font: .88rem/1.8 "微软雅黑", "Microsoft YaHei", sans-serif; letter-spacing: .02em }
a { color: var(--bronze); text-underline-offset: .25em }
a:hover { text-decoration-thickness: 2px }
:focus-visible { outline: 3px solid #ac7416; outline-offset: 3px }
nav { display: flex; flex-wrap: wrap }
header a { color: inherit; padding: .55em 1em; text-decoration: none }
header a:hover, header a:focus-visible { box-shadow: inset 0 -3px var(--gold) }
header [aria-current] { color: var(--ink); background: var(--gold); font-weight: bold }
aside { margin: 1.5rem auto 2rem; padding: .75em 1.2em; border-left: 3px solid var(--bronze); background: #ede2cc }
.guide { font-weight: bold }
aside nav { gap: .1em 1.35em; font-size: .93rem; padding: .25em 0 }
h1, h2, h3 { font: bold 1.28em/1.48 var(--head); scroll-margin-top: 1rem }
h1 { font-size: clamp(1.65em, 4vw, 2.35em); letter-spacing: .04em; margin: .7em 0 .45em }
h2 { font-size: 1.55em; margin: 1.8em 0 .6em; border-top: 1px solid var(--rule); padding-top: .6em }
h3 { color: var(--bronze); margin: 1.4em 0 .45em }
p { margin: .72em 0 }
ul, ol { padding-left: 1.55em }
li + li { margin-top: .45em }
blockquote { margin: 1.4rem 0; padding: .4em 1.3em; border-left: 4px solid var(--gold);
  font: bold 1.25em/1.65 var(--head); color: var(--paper); background: var(--ink) }
hr { border: 0; border-top: 3px double var(--bronze); margin: 2.75em 0 }
code { font: .92em Consolas, monospace; background: #ede2cc; padding: .1em .3em }
.roll { margin: 1em 0 1.8em; overflow-x: auto }
table { width: 100%; border-collapse: collapse; font-size: .93rem; line-height: 1.62; font-variant-numeric: tabular-nums }
.tables table { min-width: 56rem }
th, td { text-align: left; padding: .56em .68em; border: 1px solid var(--rule); vertical-align: top }
th { color: var(--paper); background: var(--ink); font-weight: bold; white-space: nowrap }
tbody tr:nth-child(even) { background: #efe4ce }
tbody tr:hover, tbody tr:focus-within { background: #f9e3ae }
.checklist { table-layout: fixed }
.checklist th:nth-child(1) { width: 4.2em }
.checklist th:nth-child(2) { width: 16% }
.checklist th:nth-child(3) { width: 18% }
.checklist th:nth-child(4) { width: 30% }
.mark { text-align: center }
input[type=checkbox] { appearance: none; display: inline-grid; place-items: center; margin: .15em 0;
  font-size: inherit; width: 1.35em; height: 1.35em; border: .1em solid currentColor; color: var(--ink); cursor: pointer }
input:checked::before { content: ""; width: .64em; height: .32em; border-left: .17em solid;
  border-bottom: .17em solid; transform: translateY(-.12em) rotate(-45deg) }
footer { margin: 3em 0 2em; padding-top: .85em; border-top: 1px solid var(--rule); color: var(--bronze) }
@media screen and (max-width: 45rem) {
  body { font-size: .94rem }
  header nav { display: grid; grid-template-columns: 1fr 1fr }
  header a { text-align: center; padding: .48em .15em }
  .reading table { min-width: 34rem }
}
@media print {
  body, .tables { --ink: black; --bronze: black; --rule: #999; font-size: 10pt; line-height: 1.5 }
  body, blockquote, th, tbody tr, code { background: none !important; color: black }
  header, aside, footer { display: none }
  main { width: 100% }
  h1 { font-size: 17pt; margin-top: 0 }
  h2 { font-size: 13pt; margin-top: 1em }
  h3 { font-size: 11pt }
  h1, h2, h3, hr { break-after: avoid }
  blockquote, tr, li { break-inside: avoid }
  blockquote { border-left-color: #555; font-size: 11pt; margin: .75em 0 }
  p { widows: 2; orphans: 2 }
  .roll { overflow: visible; margin: .65em 0 1em }
  .tables table, table { min-width: 0; font-size: 9pt; line-height: 1.45 }
  thead { display: table-header-group }
  th, td { padding: .35em .48em }
  th { border-bottom: 1.5pt solid black }
  a { text-decoration: none }
}
'@

# 在装包前列出程序的所有文件和空目录，排除 windows/ 下的旧日志等无关物。
function Get-WinterPayload {
    foreach ($part in 'Nolan.exe', 'Nolan.pck') {
        $item = Get-Item -LiteralPath (Join-Path $windows $part) -Force
        if ($item.PSIsContainer -or !$item.Length) { throw "程序文件缺失或为空 $part" }
        $item
    }
    $data = Get-Item -LiteralPath (Join-Path $windows $runtime) -Force
    if (!$data.PSIsContainer -or ($data.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "缺少本地导出目录 $runtime"
    }
    $data
    Get-ChildItem -LiteralPath $data.FullName -Recurse -Force
}

function Get-WinterDigest([IO.FileSystemInfo]$Item) {
    if ($Item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "导出包中不应包含外部链接 $($Item.FullName)"
    }
    if ($Item.PSIsContainer) { return '<目录>' }
    (Get-FileHash -Algorithm SHA256 -LiteralPath $Item.FullName).Hash
}

function Assert-WinterCopy([string]$Folder) {
    $seen = 0
    foreach ($item in Get-ChildItem -LiteralPath $Folder -Force -Recurse) {
        $path = [IO.Path]::GetRelativePath($Folder, $item.FullName)
        if (!$expected.ContainsKey($path) -or $expected[$path] -cne (Get-WinterDigest $item)) {
            throw "路径、文件类型或 SHA256 不符 $($item.FullName)"
        }
        $seen++
    }
    if ($seen -ne $expected.Count) { throw "$Folder 应有 $($expected.Count) 项，实有 $seen 项。" }
}

$pageFiles = $pages.ForEach({ "$_.html" })
$manual = [ordered]@{}
foreach ($page in $pages) { $manual["$page.html"] = Get-WinterPage $page }
$intro = [IO.File]::ReadAllText((Join-Path $docs $readme))
if ([string]::IsNullOrWhiteSpace($intro)) { throw "$readme 为空。" }

$expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$files = 0
foreach ($item in Get-WinterPayload) {
    $path = [IO.Path]::GetRelativePath($windows, $item.FullName)
    $expected.Add($path, (Get-WinterDigest $item))
    if (!$item.PSIsContainer) { $files++ }
}
if ($files -le 2) { throw "$runtime 里没有运行时文件。" }

$null = New-Item -ItemType Directory -Path $destination
foreach ($path in $expected.Keys) {
    $target = Join-Path $destination $path
    if ($expected[$path] -eq '<目录>') {
        $null = [IO.Directory]::CreateDirectory($target)
    } else {
        [IO.File]::Copy((Join-Path $windows $path), $target)
    }
}
[IO.File]::WriteAllText((Join-Path $destination $readme), $intro, [Text.UTF8Encoding]::new($true))
foreach ($path in $manual.Keys) { [IO.File]::WriteAllText((Join-Path $destination $path), $manual[$path]) }
foreach ($path in @($readme) + $pageFiles) {
    $expected.Add($path, (Get-WinterDigest (Get-Item -LiteralPath (Join-Path $destination $path))))
    $files++
}
Assert-WinterCopy $destination

$check = Join-Path $artifacts 'checkzip' ([guid]::NewGuid().ToString('N'))
[IO.Compression.ZipFile]::CreateFromDirectory($destination, $zip, [IO.Compression.CompressionLevel]::Optimal, $true, [Text.Encoding]::UTF8)
[IO.Compression.ZipFile]::ExtractToDirectory($zip, $check, [Text.Encoding]::UTF8)
$top = @(Get-ChildItem -LiteralPath $check -Force)
if ($top.Count -ne 1 -or !$top[0].PSIsContainer -or $top[0].Name -cne $Name) {
    throw "压缩包应只有一个顶层文件夹 $Name"
}
Assert-WinterCopy $top[0].FullName
Write-Host "核验通过　$files 个文件逐件比对 SHA256，另有 $($expected.Count - $files) 个目录。"
Write-Host "程序和手册　$destination"
Write-Host "本机压缩包　$zip"
Write-Host "解压核对处　$($top[0].FullName)"
