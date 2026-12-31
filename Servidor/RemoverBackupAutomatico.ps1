# Para o backup automático: apaga só a tarefa do Agendador.
# Os backups (C:\Backups e GitHub), a chave e a senha continuam. Para voltar: InstalarBackupAutomatico.cmd
$Tarefa = 'Campeonatos - Backup automatico'
if (Get-ScheduledTask -TaskName $Tarefa -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $Tarefa -Confirm:$false
    Write-Host "Backup automático parado (tarefa '$Tarefa' apagada)." -ForegroundColor Green
} else {
    Write-Host 'O backup automático não estava instalado.' -ForegroundColor Yellow
}
