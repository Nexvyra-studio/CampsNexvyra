# =====================================================================
# ABRE um backup criptografado (.bak.cripto) e gera o .bak para restaurar no SSMS.
# Pede a SENHA DOS BACKUPS (a que foi criada no InstalarBackupAutomatico).
# Os .bak.cripto ficam em C:\Backups\GitHub\backups (ou baixe do GitHub: Backups-Camps).
# =====================================================================

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms

try {
    $escolha = New-Object Windows.Forms.OpenFileDialog
    $escolha.Title = 'Escolha o backup (.bak.cripto)'
    $escolha.Filter = 'Backup criptografado (*.bak.cripto)|*.bak.cripto'
    if (Test-Path 'C:\Backups\GitHub\backups') { $escolha.InitialDirectory = 'C:\Backups\GitHub\backups' }
    if ($escolha.ShowDialog() -ne [Windows.Forms.DialogResult]::OK) { Write-Host 'Nenhum arquivo escolhido.'; exit 0 }
    $arquivo = $escolha.FileName

    $segura = Read-Host 'Senha dos backups' -AsSecureString
    $senha = [Text.Encoding]::UTF8.GetBytes([Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)))

    Write-Host 'Abrindo ...' -ForegroundColor Cyan
    $tudo = [IO.File]::ReadAllBytes($arquivo)
    if ($tudo.Length -lt 72 -or [Text.Encoding]::ASCII.GetString($tudo, 0, 8) -ne 'CAMPBAK1') { throw 'Esse arquivo não é um backup do Campeonatos.' }

    $sal = New-Object byte[] 16
    [Array]::Copy($tudo, 8, $sal, 0, 16)
    $iv = New-Object byte[] 16
    [Array]::Copy($tudo, 24, $iv, 0, 16)
    $kdf = [Security.Cryptography.Rfc2898DeriveBytes]::new($senha, $sal, 200000, [Security.Cryptography.HashAlgorithmName]::SHA256)
    $chaves = $kdf.GetBytes(64)
    $kdf.Dispose()
    $chaveCifra = New-Object byte[] 32
    [Array]::Copy($chaves, 0, $chaveCifra, 0, 32)
    $chaveSelo = New-Object byte[] 32
    [Array]::Copy($chaves, 32, $chaveSelo, 0, 32)

    # Confere o selo antes de abrir: senha errada ou arquivo estragado param aqui
    $tamanho = $tudo.Length - 40 - 32
    $hmac = [Security.Cryptography.HMACSHA256]::new($chaveSelo)
    [void]$hmac.TransformBlock($tudo, 0, 40, $null, 0)
    [void]$hmac.TransformFinalBlock($tudo, 40, $tamanho)
    $calculado = $hmac.Hash
    $hmac.Dispose()
    $diferenca = 0
    for ($i = 0; $i -lt 32; $i++) { $diferenca = $diferenca -bor ($calculado[$i] -bxor $tudo[$tudo.Length - 32 + $i]) }
    if ($diferenca -ne 0) { throw 'Senha errada (ou arquivo estragado).' }

    $aes = [Security.Cryptography.Aes]::Create()
    $aes.Mode = [Security.Cryptography.CipherMode]::CBC
    $aes.Padding = [Security.Cryptography.PaddingMode]::PKCS7
    $aes.Key = $chaveCifra
    $aes.IV = $iv

    # O .bak aberto vai para C:\Backups\Restaurados: NUNCA para a pasta do GitHub (iria sem criptografia)
    $pastaSaida = 'C:\Backups\Restaurados'
    New-Item -ItemType Directory -Force -Path $pastaSaida | Out-Null
    $destino = Join-Path $pastaSaida ([IO.Path]::GetFileName($arquivo) -replace '\.cripto$', '')
    if (Test-Path -LiteralPath $destino) { $destino = $destino -replace '\.bak$', ('_aberto_{0:HHmmss}.bak' -f (Get-Date)) }
    $leitura = [IO.MemoryStream]::new($tudo, 40, $tamanho)
    $fluxoCifra = [Security.Cryptography.CryptoStream]::new($leitura, $aes.CreateDecryptor(), [Security.Cryptography.CryptoStreamMode]::Read)
    $gzip = [IO.Compression.GZipStream]::new($fluxoCifra, [IO.Compression.CompressionMode]::Decompress)
    $saida = [IO.File]::Create($destino)
    try { $gzip.CopyTo($saida) } finally { $saida.Dispose(); $gzip.Dispose(); $aes.Dispose() }

    Write-Host ''
    Write-Host "PRONTO: $destino" -ForegroundColor Green
    Write-Host 'Para restaurar: SSMS > botão direito em "Bancos de Dados" > Restaurar Banco de Dados > Dispositivo > esse .bak' -ForegroundColor Green
    Write-Host 'Dica: restaure primeiro com outro nome (ex.: Campeonatos_Teste) para conferir.' -ForegroundColor Yellow
    Start-Process explorer.exe "/select,`"$destino`""
}
catch {
    Write-Host "`nERRO: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
