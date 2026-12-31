@echo off
chcp 65001 >nul
title Preparar a pasta das fotos das arenas

rem Rode UMA vez. Pede administrador sozinho.
rem Cria C:\CampeonatosArquivos e deixa o sistema gravar as fotos das arenas la.

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Pedindo permissao de administrador...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0PrepararFotos.ps1"

echo.
pause
