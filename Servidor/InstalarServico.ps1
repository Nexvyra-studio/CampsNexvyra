# Instala o sistema como serviço do Windows (liga sozinho junto com o PC).
# Rode UMA vez, no PowerShell COMO ADMINISTRADOR:
#   powershell -ExecutionPolicy Bypass -File C:\NexVyra\Campeonatos\Servidor\InstalarServico.ps1

$ErrorActionPreference = 'Stop'
$Nome    = 'Campeonatos'
$Conta   = "NT SERVICE\$Nome"            # conta própria do serviço, sem senha e com o mínimo de acesso
$Projeto = Join-Path $PSScriptRoot '..\Campeonatos.web\Campeonatos.web.csproj'
$Destino = 'C:\Servicos\Campeonatos'
$Sql     = Join-Path $PSScriptRoot '..\Banco\PermissaoServico.sql'
$Url     = 'http://localhost:5080'

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { Write-Host 'Abra o PowerShell como ADMINISTRADOR e rode de novo.' -ForegroundColor Red; exit 1 }

if (Get-Service $Nome -ErrorAction SilentlyContinue) {
    Write-Host 'O serviço já existe. Para atualizar o sistema use AtualizarSistema.ps1' -ForegroundColor Yellow
    exit 1
}

Write-Host "`n1/5 Publicando o sistema em $Destino ..." -ForegroundColor Cyan
dotnet publish $Projeto -c Release -o $Destino
if ($LASTEXITCODE -ne 0) { throw 'Falha no dotnet publish (veja o erro acima).' }

Write-Host "`n2/5 Criando o serviço ..." -ForegroundColor Cyan
sc.exe create $Nome binPath= "`"$Destino\Campeonatos.web.exe`"" start= delayed-auto DisplayName= "Campeonatos" | Out-Null
sc.exe config $Nome obj= $Conta | Out-Null
sc.exe description $Nome "Sistema de campeonatos de vôlei ($Url)" | Out-Null
# Se o sistema cair, o Windows liga de novo sozinho (5s, 10s, 30s)
sc.exe failure $Nome reset= 86400 actions= restart/5000/restart/10000/restart/30000 | Out-Null

Write-Host "`n3/5 Dando acesso de leitura à pasta do sistema ..." -ForegroundColor Cyan
icacls $Destino /grant "${Conta}:(OI)(CI)RX" /T /Q | Out-Null

Write-Host "`n4/5 Dando acesso ao banco ..." -ForegroundColor Cyan
if (Get-Command sqlcmd -ErrorAction SilentlyContinue) {
    sqlcmd -S localhost -E -b -i $Sql
    if ($LASTEXITCODE -ne 0) { Write-Host 'Não deu pelo sqlcmd: rode Banco\PermissaoServico.sql no SSMS.' -ForegroundColor Yellow }
} else {
    Write-Host 'sqlcmd não encontrado. Abra o SSMS e rode o arquivo Banco\PermissaoServico.sql' -ForegroundColor Yellow
    Read-Host 'Depois de rodar no SSMS, aperte Enter para continuar'
}

Write-Host "`n5/5 Ligando o serviço ..." -ForegroundColor Cyan
Start-Service $Nome
Start-Sleep -Seconds 5
try {
    $r = Invoke-WebRequest $Url -UseBasicParsing -TimeoutSec 30
    Write-Host "`nPRONTO! O sistema está no ar em $Url (resposta $($r.StatusCode))." -ForegroundColor Green
} catch {
    Write-Host "`nO serviço foi criado, mas o site não respondeu: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host 'Veja o motivo em: Visualizador de Eventos > Logs do Windows > Aplicativo (origem "Campeonatos").'
}
