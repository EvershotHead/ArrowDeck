@echo off
setlocal enabledelayedexpansion
chcp 65001 >nul

echo ==========================================================
echo   ArrowDeck - Four-Direction Launcher (dev runner)
echo ==========================================================
echo.
echo   Logs directory: %APPDATA%\ArrowDeck\logs
echo   Default config: %APPDATA%\ArrowDeck\config.json
echo.
echo   Usage:
echo     Press F12 to enter Listening mode, then W/A/S/D:
echo       W = Up, A = Left, S = Down, D = Right
echo     Esc or F12 again cancels. Backspace undoes last direction.
echo.

cd /d "%~dp0"
dotnet build Glyph.sln -c Debug
if errorlevel 1 (
    echo.
    echo Build failed.
    pause
    exit /b 1
)

set "exePath=%~dp0src\Glyph.App\bin\Debug\net8.0-windows\ArrowDeck.exe"
if not exist "%exePath%" (
    echo Build output not found: %exePath%
    pause
    exit /b 1
)

echo Starting ArrowDeck detached...
start "ArrowDeck" "%exePath%" --open-settings
