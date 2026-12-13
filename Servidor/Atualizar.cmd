@echo off
chcp 65001 >nul
title Atualizar o sistema de campeonatos

rem Atualiza o sistema com dois cliques: pede permissao de administrador sozinho
rem e roda o AtualizarSistema.ps1 (que fica nesta mesma pasta).

net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Pedindo permissao de administrador...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

echo.
echo  ATENCAO: o sistema fica fora do ar por alguns segundos.
echo  Nunca atualize durante um campeonato.
echo  Se a atualizacao tiver um .sql de banco, rode ele no SSMS ANTES.
echo.
choice /c SN /m " Atualizar agora"
if errorlevel 2 (
    echo.
    echo  Cancelado. Nada foi alterado.
    echo.
    pause
    exit /b
)

echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0AtualizarSistema.ps1"

echo.
pause
