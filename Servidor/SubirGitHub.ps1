# Envia o projeto para o GitHub. Pode rodar quantas vezes quiser.
# Não mexe no site, no serviço nem no banco: só no repositório.
# Uso: dois cliques no SubirGitHub.cmd (NÃO precisa ser administrador).

$ErrorActionPreference = 'Continue'
$Remoto = 'https://github.com/Nexvyra-studio/CampsNexvyra.git'
$Pagina = 'https://github.com/Nexvyra-studio/CampsNexvyra'
$Ramo   = 'main'
$Raiz   = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

function Titulo($t) { Write-Host ''; Write-Host " $t" -ForegroundColor Cyan }
function Ok($t)     { Write-Host "  ✔ $t" -ForegroundColor Green }
function Erro($t)   { Write-Host ''; Write-Host "  ✖ $t" -ForegroundColor Red }

# ---------- 1. Git instalado? ----------
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Erro 'O Git não está instalado.'
    Write-Host '    Instale com:  winget install --id Git.Git -e'
    Write-Host '    Depois feche e abra de novo e rode este script.'
    exit 1
}
Set-Location $Raiz
Titulo "Projeto: $Raiz"

# ---------- 2. Primeira vez: prepara o repositório ----------
if (-not (Test-Path (Join-Path $Raiz '.git'))) {
    git init -q
    git symbolic-ref HEAD "refs/heads/$Ramo"
    Ok 'Repositório criado'
}
git config core.autocrlf false
git config core.quotepath false

$url = git config --get remote.origin.url
if (-not $url) {
    git remote add origin $Remoto
    Ok 'Ligado ao GitHub'
} elseif ($url -ne $Remoto) {
    git remote set-url origin $Remoto
    Ok 'Endereço do GitHub atualizado'
}

if (-not (git config user.email)) {
    Titulo 'Primeira vez: quem está enviando (aparece no histórico)'
    $nome  = Read-Host '  Seu nome'
    $email = Read-Host '  Seu e-mail do GitHub'
    git config --global user.name  $nome
    git config --global user.email $email
}

# ---------- 3. Junta as mudanças ----------
Titulo 'Conferindo as mudanças ...'
git add -A
if ($LASTEXITCODE -ne 0) { Erro 'Não consegui juntar os arquivos.'; exit 1 }

# ---------- 4. Trava de segurança: nada de segredo no GitHub ----------
$arquivos = @(git diff --cached --name-only --diff-filter=AM)
$proibidos = $arquivos | Where-Object { $_ -match '\.(bak|mdf|ldf|pfx|pem|key)$|(^|/)\.env$|secrets\.json$|cloudflared' }

$padroes = @(
    'eyJhIjoi',                          # token do túnel da Cloudflare
    '(Password|Pwd)\s*=',                # senha em connection string
    'ghp_[A-Za-z0-9]{20,}',              # token do GitHub
    'github_pat_',                       # token do GitHub
    'APP_USR-[0-9]',                     # token do Mercado Pago
    'sk_live_',                          # chave do Stripe
    '\$aact_',                           # chave do Asaas
    '-----BEGIN [A-Z ]*PRIVATE KEY-----' # chave privada
)
$achados = @()
foreach ($p in $padroes) {
    $r = git grep --cached -n -I -E -e $p -- . ':!Servidor/SubirGitHub.ps1'
    if ($LASTEXITCODE -eq 0) { $achados += $r }
}

$grandes = $arquivos | Where-Object { (Test-Path -LiteralPath $_) -and ((Get-Item -LiteralPath $_).Length -gt 50MB) }

if ($proibidos -or $achados -or $grandes) {
    Erro 'PAREI: achei coisa que não pode ir para o GitHub. Nada foi enviado.'
    if ($proibidos) { Write-Host '    Arquivos proibidos:';  $proibidos | ForEach-Object { Write-Host "      $_" -ForegroundColor Yellow } }
    if ($achados)   { Write-Host '    Possível senha/token:'; $achados   | ForEach-Object { Write-Host "      $_" -ForegroundColor Yellow } }
    if ($grandes)   { Write-Host '    Arquivos acima de 50 MB:'; $grandes | ForEach-Object { Write-Host "      $_" -ForegroundColor Yellow } }
    Write-Host '    Tire o segredo do arquivo (ou coloque o arquivo no .gitignore) e rode de novo.'
    exit 1
}
Ok 'Nenhum segredo encontrado'

# ---------- 5. Salva a versão (commit) ----------
git diff --cached --quiet
$temMudanca = ($LASTEXITCODE -ne 0)

if ($temMudanca) {
    Write-Host ''
    git diff --cached --stat | Select-Object -Last 1
    $padrao = 'Atualização ' + (Get-Date -Format 'dd/MM/yyyy HH:mm')
    $msg = Read-Host "  O que mudou? (Enter = `"$padrao`")"
    if ([string]::IsNullOrWhiteSpace($msg)) { $msg = $padrao }
    git commit -q -m $msg
    if ($LASTEXITCODE -ne 0) { Erro 'Não consegui salvar a versão.'; exit 1 }
    Ok "Versão salva: $msg"
} else {
    Ok 'Nenhum arquivo mudou desde o último envio'
}

# ---------- 6. Envia ----------
git rev-parse --verify -q HEAD | Out-Null
if ($LASTEXITCODE -ne 0) { Ok 'Nada para enviar ainda.'; exit 0 }

Titulo 'Enviando para o GitHub ...'
Write-Host '  (na primeira vez abre o navegador para você entrar na conta do GitHub)'
git push -u origin $Ramo
if ($LASTEXITCODE -ne 0) {
    # O GitHub tem algo que o PC não tem (ex.: README criado no site): junta e tenta de novo.
    Write-Host ''
    Write-Host '  O GitHub tem mudanças que não estão aqui. Juntando ...' -ForegroundColor Yellow
    git fetch -q origin
    git merge --no-edit --allow-unrelated-histories "origin/$Ramo"
    if ($LASTEXITCODE -ne 0) {
        git merge --abort 2>$null
        Erro 'Não deu para juntar sozinho (o mesmo arquivo mudou nos dois lados). Nada foi apagado.'
        Write-Host '    Me chame que eu resolvo com você.'
        exit 1
    }
    git push -u origin $Ramo
    if ($LASTEXITCODE -ne 0) { Erro 'O envio falhou. Confira a internet e o login do GitHub.'; exit 1 }
}

Write-Host ''
Ok "Pronto! Projeto no GitHub: $Pagina"
