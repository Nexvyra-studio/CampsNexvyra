# Prepara a pasta onde o botão "Criar backup" (área do administrador) grava os .bak.
# Rode UMA vez como administrador (o PrepararBackup.cmd já pede). Pode rodar de novo sem problema.
#   - O SQL Server grava o arquivo  -> a conta do SQL Server precisa de "modificar" na pasta
#   - O sistema só lista os arquivos -> a conta do serviço Campeonatos só precisa de "ler"

$ErrorActionPreference = 'Stop'
$Pasta   = 'C:\Backups\Campeonatos'           # igual ao "PastaBackup" do appsettings.json
$Sistema = 'NT SERVICE\Campeonatos'
$Sql     = Join-Path $PSScriptRoot '..\Banco\PermissaoBackup.sql'

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { Write-Host 'Rode como ADMINISTRADOR (dois cliques no PrepararBackup.cmd).' -ForegroundColor Red; exit 1 }

Write-Host "`n1/3 Criando a pasta $Pasta ..." -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $Pasta | Out-Null

Write-Host "`n2/3 Dando as permissões ..." -ForegroundColor Cyan
$servicosSql = @(Get-CimInstance Win32_Service | Where-Object { $_.Name -eq 'MSSQLSERVER' -or $_.Name -like 'MSSQL$*' })
if ($servicosSql.Count -eq 0) { throw 'Não achei o serviço do SQL Server neste PC.' }
foreach ($s in $servicosSql) {
    $conta = $s.StartName
    if ($conta -eq 'LocalSystem') { $conta = 'NT AUTHORITY\SYSTEM' }
    icacls $Pasta /grant "${conta}:(OI)(CI)M" /Q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Não consegui dar permissão para $conta" }
    Write-Host "   SQL Server ($($s.Name)) grava: $conta" -ForegroundColor Green
}
icacls $Pasta /grant "${Sistema}:(OI)(CI)RX" /Q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Não consegui dar permissão para $Sistema" }
Write-Host "   Sistema lê: $Sistema" -ForegroundColor Green

Write-Host "`n3/3 Permissão de backup no banco ..." -ForegroundColor Cyan
if (Get-Command sqlcmd -ErrorAction SilentlyContinue) {
    sqlcmd -S localhost -E -b -i $Sql
    if ($LASTEXITCODE -ne 0) { Write-Host '   Não deu pelo sqlcmd: rode Banco\PermissaoBackup.sql no SSMS.' -ForegroundColor Yellow }
} else {
    Write-Host '   Abra o SSMS e rode Banco\PermissaoBackup.sql (tem que mostrar "ok").' -ForegroundColor Yellow
}

Write-Host "`nPRONTO! Pasta de backup: $Pasta" -ForegroundColor Green
