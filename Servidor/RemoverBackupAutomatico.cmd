@echo off
chcp 65001 >nul
title Parar o backup automatico

rem Para o backup de hora em hora (apaga so a tarefa; os backups continuam). Pede administrador sozinho.

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Pedindo permissao de administrador...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0RemoverBackupAutomatico.ps1"

echo.
pause
