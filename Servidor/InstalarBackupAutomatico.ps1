# =====================================================================
# Instala o BACKUP AUTOMÁTICO de hora em hora para o GitHub (Nexvyra-studio/Backups-Camps).
# Rode como ADMINISTRADOR (o InstalarBackupAutomatico.cmd já pede). Pode rodar de novo sem problema.
#
#   1. Confere Git, SSH e a pasta de backup
#   2. Tranca C:\Backups\Automatico (só SYSTEM e administradores)
#   3. Cria uma CHAVE só para o repositório de backup (deploy key) para colar no GitHub
#   4. Pede a SENHA DOS BACKUPS (guarde num lugar seguro: sem ela nenhum backup abre)
#   5. Dá ao Windows (SYSTEM) a permissão de fazer backup do banco (só backup)
#   6. Cria a tarefa de hora em hora e já faz o primeiro backup
# =====================================================================

$ErrorActionPreference = 'Stop'
$Repositorio  = 'git@github.com:Nexvyra-studio/Backups-Camps.git'
$PaginaChaves = 'https://github.com/Nexvyra-studio/Backups-Camps/settings/keys/new'
$Pasta        = 'C:\Backups\Automatico'
$PastaBackup  = 'C:\Backups\Campeonatos'
$Tarefa       = 'Campeonatos - Backup automatico'
$Entropia     = [Text.Encoding]::UTF8.GetBytes('Campeonatos.BackupAutomatico')

function Passo($t) { Write-Host "`n$t" -ForegroundColor Cyan }
function Ok($t)    { Write-Host "   ✔ $t" -ForegroundColor Green }
function Aviso($t) { Write-Host "   ! $t" -ForegroundColor Yellow }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { Write-Host 'Rode como ADMINISTRADOR (dois cliques no InstalarBackupAutomatico.cmd).' -ForegroundColor Red; exit 1 }

try {
    # ---------- 1. O que precisa existir ----------
    Passo '1/6 Conferindo ...'
    if (-not (Test-Path $PastaBackup)) { throw "Falta a pasta $PastaBackup. Rode antes o Servidor\PrepararBackup.cmd." }

    $git = (Get-Command git -ErrorAction SilentlyContinue).Source
    if (-not $git) { throw 'O Git não está instalado. Instale com:  winget install --id Git.Git -e   e rode de novo.' }

    $ssh = "$env:WINDIR\System32\OpenSSH\ssh.exe"
    $sshKeygen = "$env:WINDIR\System32\OpenSSH\ssh-keygen.exe"
    if (-not (Test-Path $ssh)) {
        $gitRaiz = Split-Path (Split-Path $git)
        $ssh = Join-Path $gitRaiz 'usr\bin\ssh.exe'
        $sshKeygen = Join-Path $gitRaiz 'usr\bin\ssh-keygen.exe'
    }
    if (-not (Test-Path $ssh)) { throw 'Não achei o ssh.exe (OpenSSH do Windows ou do Git).' }
    Ok "Git: $git"
    Ok "SSH: $ssh"

    # ---------- 2. Pasta trancada ----------
    Passo "2/6 Trancando $Pasta (só SYSTEM e administradores) ..."
    New-Item -ItemType Directory -Force -Path $Pasta | Out-Null
    $sistema = New-Object Security.Principal.SecurityIdentifier 'S-1-5-18'
    $admins  = New-Object Security.Principal.SecurityIdentifier 'S-1-5-32-544'
    $acl = New-Object Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true, $false)
    $acl.SetOwner($admins)
    foreach ($quem in $sistema, $admins) {
        $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($quem, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
    }
    Set-Acl -LiteralPath $Pasta -AclObject $acl
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'BackupAutomatico.ps1') -Destination (Join-Path $Pasta 'BackupAutomatico.ps1') -Force
    Ok 'Pasta trancada e script copiado'

    # ---------- 3. Chave do GitHub ----------
    Passo '3/6 Chave de acesso ao repositório de backup ...'
    $chave = Join-Path $Pasta 'chave_github'
    $conhecidos = Join-Path $Pasta 'known_hosts'
    if (-not (Test-Path $chave)) {
        & $sshKeygen -q -t ed25519 -N '""' -C 'backup-campeonatos' -f $chave
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $chave)) { throw 'Não consegui criar a chave.' }
        Ok 'Chave criada'
    } else {
        Ok 'Chave já existia'
    }
    # A chave só pode ser acessível por SYSTEM e administradores. O ssh-keygen dá acesso também
    # ao seu usuário, e aí o ssh rodando como SYSTEM recusa a chave ("UNPROTECTED PRIVATE KEY FILE").
    foreach ($arquivo in $chave, "$chave.pub") {
        $aclArquivo = New-Object Security.AccessControl.FileSecurity
        $aclArquivo.SetAccessRuleProtection($true, $false)
        $aclArquivo.SetOwner($admins)
        foreach ($quem in $sistema, $admins) {
            $aclArquivo.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($quem, 'FullControl', 'Allow')))
        }
        Set-Acl -LiteralPath $arquivo -AclObject $aclArquivo
    }
    Ok 'Chave trancada (só SYSTEM e administradores)'

    function TestarChave {
        $ErrorActionPreference = 'Continue'
        $resposta = & $ssh -i $chave -o IdentitiesOnly=yes -o "UserKnownHostsFile=$conhecidos" -o StrictHostKeyChecking=accept-new -o BatchMode=yes -T git@github.com 2>&1 |
            ForEach-Object { "$_" }
        return (($resposta -join ' ') -match 'successfully authenticated')
    }

    if (TestarChave) {
        Ok 'O GitHub já aceita a chave'
    } else {
        $publica = (Get-Content -LiteralPath "$chave.pub" -Raw).Trim()
        Set-Clipboard -Value $publica
        Write-Host ''
        Write-Host '   No GitHub (vai abrir no navegador):' -ForegroundColor Yellow
        Write-Host '     Title: Backup automatico'
        Write-Host '     Key:   já está copiada, é só colar (Ctrl+V)'
        Write-Host '     MARQUE "Allow write access"  e clique em  Add key' -ForegroundColor Yellow
        Write-Host ''
        Write-Host "   $publica" -ForegroundColor DarkGray
        Start-Process $PaginaChaves
        do {
            [void](Read-Host '   Depois de adicionar, aperte Enter')
            $aceita = TestarChave
            if (-not $aceita) { Aviso 'Ainda não funcionou. Confira se colou a chave inteira e marcou "Allow write access".' }
        } until ($aceita)
        Ok 'Chave aceita pelo GitHub'
    }

    $barra = { param($p) $p -replace '\\', '/' }
    $sshComando = '"{0}" -i "{1}" -o IdentitiesOnly=yes -o UserKnownHostsFile="{2}" -o StrictHostKeyChecking=accept-new -o BatchMode=yes' -f `
        (& $barra $ssh), (& $barra $chave), (& $barra $conhecidos)

    # ---------- 4. Senha dos backups ----------
    Passo '4/6 Senha dos backups ...'
    $arquivoConfig = Join-Path $Pasta 'config.json'
    $senhaGuardada = $null
    if (Test-Path $arquivoConfig) {
        $antigo = Get-Content -LiteralPath $arquivoConfig -Raw | ConvertFrom-Json
        if ($antigo.Senha -and ((Read-Host '   Já existe uma senha. Manter a mesma? (S/N)') -notmatch '^[nN]')) { $senhaGuardada = $antigo.Senha }
    }
    if (-not $senhaGuardada) {
        Write-Host '   Ela tranca os arquivos que vão para o GitHub. SEM ELA NENHUM BACKUP ABRE.' -ForegroundColor Yellow
        Write-Host '   Guarde num gerenciador de senhas ou anote num lugar seguro, fora deste PC.' -ForegroundColor Yellow
        $paraTexto = { param($s) [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)) }
        do {
            $um = & $paraTexto (Read-Host '   Senha (12 ou mais caracteres)' -AsSecureString)
            $dois = & $paraTexto (Read-Host '   Repita a senha' -AsSecureString)
            $boa = ($um.Length -ge 12) -and ($um -ceq $dois)
            if (-not $boa) { Aviso 'As senhas não são iguais ou têm menos de 12 caracteres.' }
        } until ($boa)
        Add-Type -AssemblyName System.Security
        $senhaGuardada = [Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Protect(
            [Text.Encoding]::UTF8.GetBytes($um), $Entropia, [Security.Cryptography.DataProtectionScope]::LocalMachine))
        $um = $null; $dois = $null
        Ok 'Senha guardada protegida (só este PC consegue usar)'
    }

    [pscustomobject]@{
        Repositorio      = $Repositorio
        Git              = $git
        SshComando       = $sshComando
        Senha            = $senhaGuardada
        Servidor         = 'localhost'
        Banco            = 'Campeonatos'
        PastaBak         = Join-Path $PastaBackup 'Automatico'
        PastaRepositorio = 'C:\Backups\GitHub'
    } | ConvertTo-Json | Set-Content -LiteralPath $arquivoConfig -Encoding UTF8
    Ok 'Configuração salva'

    # ---------- 5. Permissão no banco ----------
    Passo '5/6 Permissão de backup no banco para o Windows (SYSTEM) ...'
    # Nome da conta SYSTEM no idioma do Windows (ex.: "AUTORIDADE NT\SISTEMA")
    $nomeSistema = $sistema.Translate([Security.Principal.NTAccount]).Value -replace '\]', ']]'
    $conexao = New-Object Data.SqlClient.SqlConnection 'Server=localhost;Database=master;Integrated Security=SSPI'
    try {
        $conexao.Open()
        $comando = $conexao.CreateCommand()
        $comando.CommandText = "SELECT name FROM sys.server_principals WHERE sid = 0x010100000000000512000000"
        $login = $comando.ExecuteScalar()
        if (-not $login) {
            $comando.CommandText = "CREATE LOGIN [$nomeSistema] FROM WINDOWS"
            [void]$comando.ExecuteNonQuery()
            $login = $nomeSistema
        }
        $login = "$login" -replace '\]', ']]'
        $comando.CommandText = @"
USE Campeonatos;
DECLARE @usuario sysname = (SELECT name FROM sys.database_principals WHERE sid = 0x010100000000000512000000);
IF @usuario IS NULL
BEGIN
    CREATE USER [$login] FOR LOGIN [$login];
    SET @usuario = N'$login';
END
DECLARE @sql nvarchar(400) = N'ALTER ROLE db_backupoperator ADD MEMBER ' + QUOTENAME(@usuario);
EXEC (@sql);
"@
        [void]$comando.ExecuteNonQuery()
    } finally { $conexao.Dispose() }
    Ok 'SYSTEM pode fazer backup (só backup)'

    # ---------- 6. Tarefa de hora em hora ----------
    Passo '6/6 Criando a tarefa de hora em hora e fazendo o primeiro backup ...'
    $acao = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$Pasta\BackupAutomatico.ps1`""
    $inicio = (Get-Date).Date.AddHours((Get-Date).Hour + 1)
    $gatilho = New-ScheduledTaskTrigger -Once -At $inicio -RepetitionInterval (New-TimeSpan -Hours 1)
    $conta = New-ScheduledTaskPrincipal -UserId 'S-1-5-18' -LogonType ServiceAccount -RunLevel Highest
    $ajustes = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
        -ExecutionTimeLimit (New-TimeSpan -Minutes 30) -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $Tarefa -Action $acao -Trigger $gatilho -Principal $conta -Settings $ajustes `
        -Description 'Backup do banco Campeonatos, criptografado, para o GitHub (Nexvyra-studio/Backups-Camps).' -Force | Out-Null
    Ok "Tarefa '$Tarefa' criada (próxima: $('{0:HH:mm}' -f $inicio), depois de hora em hora)"

    $log = Join-Path $Pasta 'log.txt'
    $linhasAntes = if (Test-Path $log) { @(Get-Content -LiteralPath $log).Count } else { 0 }
    Start-ScheduledTask -TaskName $Tarefa
    Write-Host '   Fazendo o primeiro backup agora ' -NoNewline
    $limite = (Get-Date).AddMinutes(10)
    do {
        Start-Sleep -Seconds 3
        Write-Host '.' -NoNewline
        $linhasAgora = if (Test-Path $log) { @(Get-Content -LiteralPath $log).Count } else { 0 }
    } until ($linhasAgora -gt $linhasAntes -or (Get-Date) -gt $limite)
    Write-Host ''
    $ultima = if (Test-Path $log) { Get-Content -LiteralPath $log -Tail 1 -Encoding UTF8 } else { '' }
    if ($ultima -match '  OK  ') {
        Ok $ultima
        Write-Host "`nPRONTO! Backup de hora em hora indo para o GitHub (criptografado)." -ForegroundColor Green
        Write-Host '   Registro: C:\Backups\Automatico\log.txt' -ForegroundColor Green
    } else {
        Write-Host "`n   O primeiro backup não deu certo:" -ForegroundColor Red
        Write-Host "   $ultima" -ForegroundColor Red
        Write-Host '   A tarefa continua criada. Mande essa mensagem para o Claude.' -ForegroundColor Red
    }
}
catch {
    Write-Host "`nERRO: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
