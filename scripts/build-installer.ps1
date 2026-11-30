param(
    [string]$Root = "E:\jyw\code\hblwCap",
    [string]$OutDir = "E:\jyw\code\hblwCap\releases\QuickRecord-Installer"
)

$ErrorActionPreference = "Stop"
$publishDir = Join-Path $OutDir "app"
$appCsproj = Join-Path $Root "src\QuickRecord.App\QuickRecord.App.csproj"

Write-Host "=== QuickRecord 安装包构建 ==="
if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

Write-Host "[1/4] 发布自包含程序..."
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
& dotnet publish $appCsproj -c Release -r win-x64 --self-contained true -o $publishDir | Out-Null
if ($LASTEXITCODE -ne 0) { throw "发布失败" }

Write-Host "[2/4] 准备随包 FFmpeg..."
$ffmpegSrc = Join-Path $Root "third_party\ffmpeg\bin\ffmpeg.exe"
$licenseSrc = Join-Path $Root "third_party\ffmpeg\LICENSE"
if (-not (Test-Path -LiteralPath $ffmpegSrc)) {
    Write-Host "  本地无 FFmpeg，下载官方 Gyan essentials 构建..."
    $ProgressPreference = 'SilentlyContinue'
    $archive = Join-Path $Root "third_party\ffmpeg-9.1-essentials_build.7z"
    Invoke-WebRequest -Uri "https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.7z" -OutFile $archive -UseBasicParsing
    $extractDir = Join-Path $Root "third_party\ffmpeg-extract"
    & 7z x $archive "-o$extractDir" -y | Out-Null
    $destBin = Split-Path $ffmpegSrc -Parent
    New-Item -ItemType Directory -Path $destBin -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $extractDir "ffmpeg-9.1-essentials_build\bin\ffmpeg.exe") -Destination $ffmpegSrc
    Copy-Item -LiteralPath (Join-Path $extractDir "ffmpeg-9.1-essentials_build\LICENSE") -Destination $licenseSrc -Force
    Remove-Item -LiteralPath $archive -Force
    Remove-Item -LiteralPath $extractDir -Recurse -Force
    Write-Host "  下载完成"
}
$ffmpegOut = Join-Path $publishDir "third_party\ffmpeg\bin\ffmpeg.exe"
if (-not (Test-Path -LiteralPath $ffmpegOut)) {
    $dest = Split-Path $ffmpegOut -Parent
    New-Item -ItemType Directory -Path $dest -Force | Out-Null
    Copy-Item -LiteralPath $ffmpegSrc -Destination $ffmpegOut
}
$licOutDir = Split-Path $ffmpegOut -Parent | Split-Path -Parent
Copy-Item -LiteralPath $licenseSrc -Destination (Join-Path $licOutDir "LICENSE") -Force

Write-Host "[3/4] 生成安装引导脚本..."
$installerLines = @(
    '@echo off',
    'chcp 65001 >nul',
    'title QuickRecord 安装',
    'echo ==========================================',
    'echo   QuickRecord 安装程序 - 本地离线录屏工具',
    'echo ==========================================',
    'echo.',
    'set "SRC=%~dp0app"',
    'set "DEST=%LOCALAPPDATA%\QuickRecord"',
    'echo 安装位置：%DEST%',
    'echo.',
    'choice /C YN /M "确认安装？(Y=是, N=取消)"',
    'if errorlevel 2 goto CANCEL',
    'echo 正在安装...',
    'if not exist "%DEST%" mkdir "%DEST%"',
    'xcopy "%SRC%\*" "%DEST%\" /E /I /H /Y /Q',
    'if errorlevel 1 goto FAIL',
    'echo 创建桌面快捷方式...',
    'powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath(''Desktop'')+''\QuickRecord.lnk'');$s.TargetPath=''%DEST%\QuickRecord.App.exe'';$s.WorkingDirectory=''%DEST%'';$s.Description=''QuickRecord'';$s.Save()"',
    'echo.',
    'echo 安装完成！桌面已创建快捷方式。',
    'choice /C YN /M "现在启动？(Y=是, N=稍后)"',
    'if errorlevel 2 goto END',
    'start "" "%DEST%\QuickRecord.App.exe"',
    'goto END',
    ':FAIL',
    'echo [错误] 安装失败。',
    'pause',
    'exit /b 1',
    ':CANCEL',
    'echo 已取消。',
    ':END',
    'pause'
)
Set-Content -LiteralPath (Join-Path $OutDir "安装QuickRecord.cmd") -Value $installerLines -Encoding UTF8

Write-Host "[4/4] 生成安装说明..."
$readmeLines = @(
    '# QuickRecord 安装说明',
    '',
    '## 安装步骤',
    '1. 解压本安装包到任意目录',
    '2. 双击 `安装QuickRecord.cmd`',
    '3. 确认安装位置（默认 `%LOCALAPPDATA%\QuickRecord`）',
    '4. 安装完成后桌面出现快捷方式，双击即可使用',
    '',
    '## 卸载',
    '删除安装目录和桌面快捷方式即可。不写注册表、不联网。',
    '',
    '## 包含内容',
    '- QuickRecord 主程序（自包含 .NET 运行时）',
    '- FFmpeg 9.1（H.264 编码，随包安装）',
    '- FFmpeg 许可证（third_party\ffmpeg\LICENSE）',
    '',
    '## 系统要求',
    '- Windows 10 64 位或更高',
    '- 基础录屏用 GDI，无需独立显卡',
    '- 硬件加速录制（可选）需支持 D3D11 的显卡'
)
Set-Content -LiteralPath (Join-Path $OutDir "安装说明.md") -Value $readmeLines -Encoding UTF8

$size = (Get-ChildItem -LiteralPath $OutDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host "=== 构建完成 ==="
Write-Host "安装包：$OutDir"
Write-Host "总大小：$([math]::Round($size, 1)) MB"
