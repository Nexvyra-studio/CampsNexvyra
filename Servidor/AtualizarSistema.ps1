# Atualiza o sistema que roda como serviço com o código atual.
# ATENÇÃO: o sistema fica fora do ar por alguns segundos (telões e juízes reconectam).
# Nunca rode durante um campeonato.
# No PowerShell COMO ADMINISTRADOR:
#   powershell -ExecutionPolicy Bypass -File C:\NexVyra\Campeonatos\Servidor\AtualizarSistema.ps1

$ErrorActionPreference = 'Stop'
$Nome    = 'Campeonatos'
$Projeto = Join-Path $PSScriptRoot '..\Campeonatos.web\Campeonatos.web.csproj'
$Destino = 'C:\Servicos\Campeonatos'
$Url     = 'http://localhost:5080'

Write-Host 'Parando o serviço ...' -ForegroundColor Cyan
Stop-Service $Nome

Write-Host 'Publicando a versão nova ...' -ForegroundColor Cyan
dotnet publish $Projeto -c Release -o $Destino
$falhou = $LASTEXITCODE -ne 0

Write-Host 'Ligando o serviço ...' -ForegroundColor Cyan
Start-Service $Nome
if ($falhou) { Write-Host 'O publish falhou: o sistema voltou com a versão anterior.' -ForegroundColor Red; exit 1 }

Start-Sleep -Seconds 5
try {
    $r = Invoke-WebRequest $Url -UseBasicParsing -TimeoutSec 30
    Write-Host "Atualizado! ($Url, resposta $($r.StatusCode))" -ForegroundColor Green
} catch {
    Write-Host "O site não respondeu: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host 'Veja o motivo em: Visualizador de Eventos > Logs do Windows > Aplicativo.'
}
