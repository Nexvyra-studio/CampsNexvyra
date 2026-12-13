# Remove o serviço do Windows (o banco e o código continuam intactos).
# No PowerShell COMO ADMINISTRADOR:
#   powershell -ExecutionPolicy Bypass -File C:\NexVyra\Campeonatos\Servidor\RemoverServico.ps1

$Nome = 'Campeonatos'
Stop-Service $Nome -ErrorAction SilentlyContinue
sc.exe delete $Nome
Write-Host 'Serviço removido. A pasta C:\Servicos\Campeonatos pode ser apagada.' -ForegroundColor Green
