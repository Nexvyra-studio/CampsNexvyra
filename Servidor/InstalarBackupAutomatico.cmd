@echo off
chcp 65001 >nul
title Instalar o backup automatico

rem Backup de hora em hora para o GitHub. Rode UMA vez (pode repetir). Pede administrador sozinho.

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Pedindo permissao de administrador...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0InstalarBackupAutomatico.ps1"

echo.
pause
