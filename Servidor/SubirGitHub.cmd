@echo off
chcp 65001 >nul
title Subir o projeto para o GitHub

rem Dois cliques: envia o projeto para o GitHub (Nexvyra-studio/CampsNexvyra).
rem Pode rodar quantas vezes quiser. Nao mexe no site nem no banco.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0SubirGitHub.ps1"

echo.
pause
