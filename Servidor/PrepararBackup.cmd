@echo off
chcp 65001 >nul
title Preparar a pasta de backup

rem Rode UMA vez (e de novo se trocar a pasta). Pede administrador sozinho.
rem Cria C:\Backups\Campeonatos e da as permissoes certas.

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Pedindo permissao de administrador...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0PrepararBackup.ps1"

echo.
pause
