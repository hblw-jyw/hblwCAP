param(
    [string]$项目根目录 = "E:\jyw\code\hblwCap"
)

$ErrorActionPreference = "Stop"
$源文档目录 = Join-Path $PSScriptRoot "文档"
$源图表目录 = Join-Path $PSScriptRoot "图表"
$目标目录 = Join-Path $项目根目录 "docs\产品文档\QuickRecord"
$目标文档目录 = Join-Path $目标目录 "文档"
$目标图表目录 = Join-Path $目标目录 "图表"

if (-not (Test-Path -LiteralPath $项目根目录 -PathType Container)) {
    throw "项目目录不存在：$项目根目录"
}
if (-not (Test-Path -LiteralPath $源文档目录 -PathType Container)) {
    throw "找不到文档目录：$源文档目录"
}
if (-not (Test-Path -LiteralPath $源图表目录 -PathType Container)) {
    throw "找不到图表目录：$源图表目录"
}
if (Test-Path -LiteralPath $目标目录) {
    throw "目标目录已存在，为防止覆盖，脚本已停止：$目标目录`n请先备份、改名或手动合并。"
}

New-Item -ItemType Directory -Path $目标文档目录 -Force | Out-Null
New-Item -ItemType Directory -Path $目标图表目录 -Force | Out-Null
Copy-Item -Path (Join-Path $源文档目录 "*") -Destination $目标文档目录 -Recurse
Copy-Item -Path (Join-Path $源图表目录 "*") -Destination $目标图表目录 -Recurse
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "README.md") -Destination (Join-Path $目标目录 "项目说明.md")

Write-Host ""
Write-Host "QuickRecord 中文产品文档和图表已复制到：" -ForegroundColor Green
Write-Host $目标目录 -ForegroundColor Cyan
Write-Host "文档与图表目录结构已保留，Markdown 图片相对路径有效。"
Write-Host "没有修改项目源代码。"
