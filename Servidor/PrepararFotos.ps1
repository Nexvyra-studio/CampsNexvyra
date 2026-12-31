# Prepara a pasta das fotos das arenas (perfil, capa e posts).
# Rode UMA vez como administrador (o PrepararFotos.cmd já pede). Pode rodar de novo sem problema.
# A pasta fica FORA de C:\Servicos\Campeonatos, porque a atualização do sistema apaga aquela pasta.
#   - O serviço Campeonatos grava e apaga fotos   -> "modificar"
#   - Você (Visual Studio / dotnet run) também     -> "modificar"

$ErrorActionPreference = 'Stop'
$Pasta   = 'C:\CampeonatosArquivos'            # igual ao "Arquivos:Pasta" do appsettings.json
$Sistema = 'NT SERVICE\Campeonatos'

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { Write-Host 'Rode como ADMINISTRADOR (dois cliques no PrepararFotos.cmd).' -ForegroundColor Red; exit 1 }

Write-Host "`n1/2 Criando as pastas ..." -ForegroundColor Cyan
foreach ($p in @($Pasta, (Join-Path $Pasta 'fotos'), (Join-Path $Pasta 'temp'))) {
    New-Item -ItemType Directory -Force -Path $p | Out-Null
    Write-Host "   $p" -ForegroundColor Green
}

Write-Host "`n2/2 Dando as permissões ..." -ForegroundColor Cyan
$eu = [Security.Principal.WindowsIdentity]::GetCurrent().Name
foreach ($conta in @($Sistema, $eu)) {
    icacls $Pasta /grant "${conta}:(OI)(CI)M" /Q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Não consegui dar permissão para $conta" }
    Write-Host "   Grava e apaga: $conta" -ForegroundColor Green
}

Write-Host "`nPRONTO! Fotos em: $Pasta\fotos" -ForegroundColor Green
Write-Host 'Dica: copie esta pasta junto com os backups (pendrive/nuvem) de vez em quando.' -ForegroundColor Yellow
