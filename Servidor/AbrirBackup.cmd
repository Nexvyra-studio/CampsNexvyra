@echo off
chcp 65001 >nul
title Abrir um backup

rem Abre um backup criptografado (.bak.cripto) e gera o .bak. Pede a senha dos backups.

powershell -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0AbrirBackup.ps1"

echo.
pause
