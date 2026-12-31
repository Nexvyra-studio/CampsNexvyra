# =====================================================================
# BACKUP AUTOMÁTICO (de hora em hora, pelo Agendador de Tarefas, conta SYSTEM)
#   1. Faz o .bak do banco (COPY_ONLY: não atrapalha nada, nem campeonato rolando)
#   2. Compacta e CRIPTOGRAFA (AES-256 + selo HMAC) -> .bak.cripto
#   3. Guarda no repositório do GitHub: últimas 24 horas + 1 por dia dos últimos 7 dias (o resto é apagado)
#   4. Envia (o GitHub fica só com os arquivos de agora: não cresce sem parar)
#
# Instalado e configurado pelo Servidor\InstalarBackupAutomatico.cmd.
# Roda a partir de C:\Backups\Automatico (pasta trancada: só SYSTEM e administradores).
# Registro de cada execução: C:\Backups\Automatico\log.txt
# Para abrir um backup: Servidor\AbrirBackup.cmd (pede a senha).
# =====================================================================

$ErrorActionPreference = 'Stop'
$Pasta = $PSScriptRoot
$Log = Join-Path $Pasta 'log.txt'
$Entropia = [Text.Encoding]::UTF8.GetBytes('Campeonatos.BackupAutomatico')

function Registrar([string]$texto) {
    $linha = '{0:dd/MM/yyyy HH:mm:ss}  {1}' -f (Get-Date), $texto
    Add-Content -Path $Log -Value $linha -Encoding UTF8
}

function Tamanho([long]$bytes) {
    if ($bytes -ge 1MB) { return '{0:0.0} MB' -f ($bytes / 1MB) }
    return '{0:0} KB' -f ([Math]::Max(1, $bytes / 1KB))
}

# Compacta + AES-256-CBC + HMAC-SHA256 (chaves tiradas da senha com PBKDF2-SHA256, 200 mil voltas)
# Arquivo: "CAMPBAK1" (8) + sal (16) + IV (16) + dados + selo (32)
function Criptografar([string]$origem, [string]$destino, [byte[]]$senha) {
    $sal = New-Object byte[] 16
    $aleatorio = [Security.Cryptography.RandomNumberGenerator]::Create()
    $aleatorio.GetBytes($sal)
    $aleatorio.Dispose()

    $kdf = [Security.Cryptography.Rfc2898DeriveBytes]::new($senha, $sal, 200000, [Security.Cryptography.HashAlgorithmName]::SHA256)
    $chaves = $kdf.GetBytes(64)
    $kdf.Dispose()
    $chaveCifra = New-Object byte[] 32
    $chaveSelo = New-Object byte[] 32
    [Array]::Copy($chaves, 0, $chaveCifra, 0, 32)
    [Array]::Copy($chaves, 32, $chaveSelo, 0, 32)

    $aes = [Security.Cryptography.Aes]::Create()
    $aes.Mode = [Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [Security.Cryptography.PaddingMode]::PKCS7
    $aes.Key = $chaveCifra
    $aes.GenerateIV()

    $memoria = New-Object IO.MemoryStream
    $fluxoCifra = [Security.Cryptography.CryptoStream]::new($memoria, $aes.CreateEncryptor(), [Security.Cryptography.CryptoStreamMode]::Write)
    $gzip = [IO.Compression.GZipStream]::new($fluxoCifra, [IO.Compression.CompressionLevel]::Optimal)
    $entrada = [IO.File]::OpenRead($origem)
    try { $entrada.CopyTo($gzip) } finally { $entrada.Dispose() }
    $gzip.Dispose()   # fecha a compactação e a criptografia (último bloco)
    $dados = $memoria.ToArray()

    $cabecalho = [byte[]]([Text.Encoding]::ASCII.GetBytes('CAMPBAK1') + $sal + $aes.IV)
    $hmac = [Security.Cryptography.HMACSHA256]::new($chaveSelo)
    [void]$hmac.TransformBlock($cabecalho, 0, $cabecalho.Length, $null, 0)
    [void]$hmac.TransformFinalBlock($dados, 0, $dados.Length)
    $selo = $hmac.Hash

    $temporario = "$destino.parcial"
    $saida = [IO.File]::Create($temporario)
    try {
        $saida.Write($cabecalho, 0, $cabecalho.Length)
        $saida.Write($dados, 0, $dados.Length)
        $saida.Write($selo, 0, $selo.Length)
    } finally { $saida.Dispose() }
    Move-Item -LiteralPath $temporario -Destination $destino -Force

    $aes.Dispose()
    $hmac.Dispose()
}

function Git {
    $ErrorActionPreference = 'Continue'   # o git escreve progresso no "erro" mesmo dando certo
    $saida = & $script:GitExe -C $script:Repo -c 'safe.directory=*' -c 'user.name=Backup automatico' -c 'user.email=backup@nexvyra.com.br' @args 2>&1 |
        ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') falhou: $($saida -join ' | ')" }
    return $saida
}

function GitSemErro {
    $ErrorActionPreference = 'Continue'
    & $script:GitExe -C $script:Repo -c 'safe.directory=*' @args 2>&1 | Out-Null
    return ($LASTEXITCODE -eq 0)
}

$relogio = [Diagnostics.Stopwatch]::StartNew()
try {
    $cfg = Get-Content -LiteralPath (Join-Path $Pasta 'config.json') -Raw | ConvertFrom-Json
    $script:GitExe = $cfg.Git
    $script:Repo = $cfg.PastaRepositorio

    Add-Type -AssemblyName System.Security
    $senha = [Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($cfg.Senha), $Entropia,
        [Security.Cryptography.DataProtectionScope]::LocalMachine)

    $agora = Get-Date
    $nome = 'Campeonatos_{0:yyyy-MM-dd_HH-mm}' -f $agora

    # ---------- 1. Backup do banco ----------
    New-Item -ItemType Directory -Force -Path $cfg.PastaBak | Out-Null
    $bak = Join-Path $cfg.PastaBak "$nome.bak"
    $conexao = New-Object Data.SqlClient.SqlConnection "Server=$($cfg.Servidor);Database=$($cfg.Banco);Integrated Security=SSPI;Application Name=Backup automatico"
    try {
        $conexao.Open()
        $comando = $conexao.CreateCommand()
        $comando.CommandText = "DECLARE @banco sysname = DB_NAME(); BACKUP DATABASE @banco TO DISK = @arquivo WITH COPY_ONLY, CHECKSUM, INIT, NAME = N'Campeonatos - backup automatico';"
        [void]$comando.Parameters.AddWithValue('@arquivo', $bak)
        $comando.CommandTimeout = 1800
        [void]$comando.ExecuteNonQuery()
    } finally { $conexao.Dispose() }

    # ---------- 2. Criptografa para a pasta do repositório ----------
    $pastaArquivos = Join-Path $script:Repo 'backups'
    New-Item -ItemType Directory -Force -Path $pastaArquivos | Out-Null
    $cripto = Join-Path $pastaArquivos "$nome.bak.cripto"
    Criptografar $bak $cripto $senha
    $tamanhoCripto = (Get-Item -LiteralPath $cripto).Length
    if ($tamanhoCripto -gt 95MB) {
        Remove-Item -LiteralPath $cripto -Force
        throw "Backup criptografado com $(Tamanho $tamanhoCripto): passa do limite do GitHub (100 MB). O .bak ficou em $bak."
    }

    # ---------- 3. O que fica ----------
    # GitHub: as 24 mais novas + a mais nova de cada dia dos últimos 7 dias (o resto é apagado)
    $arquivos = @(Get-ChildItem -LiteralPath $pastaArquivos -Filter '*.bak.cripto' | ForEach-Object {
        if ($_.Name -match '(\d{4}-\d{2}-\d{2})_(\d{2})-(\d{2})') {
            [pscustomobject]@{
                Caminho = $_.FullName
                Dia     = $Matches[1]
                Quando  = [datetime]::ParseExact("$($Matches[1]) $($Matches[2]):$($Matches[3])", 'yyyy-MM-dd HH:mm', [Globalization.CultureInfo]::InvariantCulture)
            }
        }
    } | Sort-Object Quando -Descending)
    $ficam = @{}
    $arquivos | Select-Object -First 24 | ForEach-Object { $ficam[$_.Caminho] = $true }
    $limite = $agora.Date.AddDays(-7)
    $arquivos | Where-Object { $_.Quando -ge $limite } | Group-Object Dia | ForEach-Object {
        $maisNovo = $_.Group | Sort-Object Quando -Descending | Select-Object -First 1
        $ficam[$maisNovo.Caminho] = $true
    }
    $arquivos | Where-Object { -not $ficam.ContainsKey($_.Caminho) } | ForEach-Object { Remove-Item -LiteralPath $_.Caminho -Force }

    # Neste PC: os 24 .bak mais novos (sem criptografia, para restaurar rápido)
    Get-ChildItem -LiteralPath $cfg.PastaBak -Filter 'Campeonatos_*.bak' | Sort-Object LastWriteTime -Descending |
        Select-Object -Skip 24 | Remove-Item -Force

    # Trava: para o GitHub só vai .bak.cripto (um .bak aberto ou qualquer outro arquivo nunca sobe)
    Get-ChildItem -LiteralPath $pastaArquivos -File | Where-Object { $_.Name -notlike '*.bak.cripto' } | ForEach-Object {
        $paraFora = Join-Path 'C:\Backups\Restaurados' $_.Name
        New-Item -ItemType Directory -Force -Path 'C:\Backups\Restaurados' | Out-Null
        Move-Item -LiteralPath $_.FullName -Destination $paraFora -Force
        Registrar "AVISO  $($_.Name) estava na pasta do GitHub: movido para C:\Backups\Restaurados (não foi enviado)"
    }
    Set-Content -LiteralPath (Join-Path $script:Repo '.gitignore') -Encoding UTF8 -Value @(
        '# Só sobem os backups criptografados e o LEIA-ME',
        '*',
        '!.gitignore',
        '!LEIA-ME.md',
        '!backups/',
        '!backups/*.bak.cripto'
    )

    $leiaMe = Join-Path $script:Repo 'LEIA-ME.md'
    if ($true) {
        Set-Content -LiteralPath $leiaMe -Encoding UTF8 -Value @(
            '# Backups do Campeonatos',
            '',
            'Backups automáticos do banco, de hora em hora, CRIPTOGRAFADOS (AES-256).',
            'Ficam as últimas 24 horas + 1 por dia dos últimos 7 dias; os mais antigos são apagados sozinhos.',
            '',
            'Para abrir: no PC do sistema, `Servidor\AbrirBackup.cmd` (pede a senha dos backups) gera o .bak para restaurar no SSMS.'
        )
    }

    # ---------- 4. Envia para o GitHub ----------
    $env:GIT_SSH_COMMAND = $cfg.SshComando
    $env:GIT_TERMINAL_PROMPT = '0'
    if (-not (Test-Path -LiteralPath (Join-Path $script:Repo '.git'))) {
        $ErrorActionPreference = 'Continue'
        & $script:GitExe init -q $script:Repo 2>&1 | Out-Null
        $ErrorActionPreference = 'Stop'
        Git remote add origin $cfg.Repositorio | Out-Null
    }
    Git remote set-url origin $cfg.Repositorio | Out-Null

    # Um commit só com os arquivos de agora (o histórico antigo é descartado: o repositório não cresce)
    $ramo = 'backup-{0:yyyyMMddHHmmss}' -f $agora
    if (GitSemErro rev-parse --verify -q HEAD) {
        Git checkout -q --orphan $ramo | Out-Null
    } else {
        Git symbolic-ref HEAD "refs/heads/$ramo" | Out-Null
    }
    Git add -A | Out-Null
    Git commit -q -m "Backup $('{0:dd/MM/yyyy HH:mm}' -f $agora)" | Out-Null
    Git branch -M main | Out-Null
    Git push -q -f origin main | Out-Null

    # Limpa ramos de tentativas que falharam e objetos velhos
    Git for-each-ref '--format=%(refname:short)' refs/heads | Where-Object { $_ -and $_ -ne 'main' } |
        ForEach-Object { [void](GitSemErro branch -D $_) }
    [void](GitSemErro reflog expire --expire=now --all)
    [void](GitSemErro gc -q --prune=now)

    $quantos = @(Get-ChildItem -LiteralPath $pastaArquivos -Filter '*.bak.cripto').Count
    Registrar ('OK  {0}  banco {1} -> criptografado {2}  ·  {3} no GitHub  ·  {4:0}s' -f $nome, (Tamanho (Get-Item -LiteralPath $bak).Length), (Tamanho $tamanhoCripto), $quantos, $relogio.Elapsed.TotalSeconds)
    exit 0
}
catch {
    Registrar "ERRO  $($_.Exception.Message)"
    exit 1
}
finally {
    # Registro não cresce para sempre: fica com as últimas 1000 linhas
    try {
        $linhas = @(Get-Content -LiteralPath $Log -Encoding UTF8 -ErrorAction Stop)
        if ($linhas.Count -gt 2000) { $linhas | Select-Object -Last 1000 | Set-Content -LiteralPath $Log -Encoding UTF8 }
    } catch { }
}
