@echo off
setlocal

REM QuickRecord launcher - works from CMD, PowerShell or Cursor terminal.
REM Usage:
REM   start.cmd          launch the app
REM   start.cmd build    rebuild then launch (requires .NET SDK)

set "ROOT=%~dp0"
set "EXE=%ROOT%src\QuickRecord.App\bin\Debug\net10.0-windows10.0.19041.0\QuickRecord.App.exe"

if /I "%~1"=="build" (
    echo [QuickRecord] Building...
    where dotnet >nul 2>&1
    if errorlevel 1 (
        if exist "C:\Program Files\dotnet\dotnet.exe" set "PATH=%PATH%;C:\Program Files\dotnet"
    )
    dotnet build "%ROOT%QuickRecord.slnx" --no-restore
    if errorlevel 1 (
        echo [ERROR] Build failed.
        exit /b 1
    )
)

if not exist "%EXE%" (
    echo [ERROR] Not found: %EXE%
    echo         Run: start.cmd build
    exit /b 1
)

echo [QuickRecord] Starting...
start "" "%EXE%"
exit /b 0
