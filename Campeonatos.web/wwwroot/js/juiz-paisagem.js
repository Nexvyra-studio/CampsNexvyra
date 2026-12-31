// Área do juiz.
// 1. Placar em TELA CHEIA e deitado (Android/Chrome): ao tocar em "Começar jogo" ou em qualquer lugar do placar,
//    esconde as guias e botões do navegador e trava deitado. O navegador só deixa entrar em tela cheia depois
//    de um toque e sempre mostra uns segundos o aviso "arraste para sair" (isso nenhum site consegue esconder).
//    iPhone não tem tela cheia para sites: lá o CSS (.juiz-paisagem) desenha a tela girada.
//    Quando sai do placar (jogo acabou, trocou de quadra), volta ao normal.
// 2. Ponto na hora: o número sobe/desce no toque (com vibração) enquanto o envio vai para o servidor;
//    a resposta do servidor substitui a tela com o placar oficial.
// 3. Cronômetro do jogo e contagem do pedido de tempo andam sozinhos.
(function () {
    function travar() {
        var tela = document.documentElement;
        var travarDeitado = function () {
            try {
                if (screen.orientation && screen.orientation.lock) {
                    screen.orientation.lock('landscape').catch(function () { });
                }
            } catch (e) { }
        };
        var pedir = tela.requestFullscreen || tela.webkitRequestFullscreen;
        if (!document.fullscreenElement && !document.webkitFullscreenElement && pedir) {
            try {
                var resposta = pedir.call(tela, { navigationUI: 'hide' });
                if (resposta && resposta.then) resposta.then(travarDeitado).catch(function () { });
                else travarDeitado();
            } catch (e) { travarDeitado(); }
        } else {
            travarDeitado();
        }
    }

    function soltar() {
        try { if (screen.orientation && screen.orientation.unlock) screen.orientation.unlock(); } catch (e) { }
        if (document.fullscreenElement && document.exitFullscreen) document.exitFullscreen().catch(function () { });
    }

    function vibrar(padrao) {
        try { if (navigator.vibrate) navigator.vibrate(padrao); } catch (e) { }
    }

    // Muda o número de um lado na hora (o servidor confirma em seguida)
    function mudarPontos(painel, lado, delta) {
        var numero = painel.querySelector('.juiz-lado[data-lado="' + lado + '"] .juiz-pontos');
        if (!numero) return;
        var atual = parseInt(numero.textContent, 10);
        if (isNaN(atual)) return;
        numero.textContent = Math.max(0, atual + delta);
        numero.classList.remove('subiu');
        void numero.offsetWidth;   // reinicia a animação
        numero.classList.add('subiu');
    }

    document.addEventListener('click', function (e) {
        var alvo = e.target && e.target.closest ? e.target : null;
        if (!alvo) return;

        // Fechar o pedido de tempo (só na tela)
        var fechar = alvo.closest('[data-fechar-tempo]');
        if (fechar) {
            var camada = fechar.closest('.juiz-camada');
            if (camada) camada.classList.add('escondida');
            return;
        }

        // Qualquer toque no placar (ou no "Começar jogo") coloca em tela cheia, se ainda não estiver
        if (alvo.closest('.juiz-paisagem') || alvo.closest('button[value="iniciar"]')) travar();

        var botao = alvo.closest('button');
        if (!botao) return;
        var painel = botao.closest('.juiz-paisagem');
        if (!painel || painel.classList.contains('enviando')) return;

        if (botao.classList.contains('juiz-mais')) {
            var lado = botao.closest('.juiz-lado');
            if (lado) mudarPontos(painel, lado.getAttribute('data-lado'), 1);
            vibrar(25);
        } else if (botao.hasAttribute('data-desfaz')) {
            mudarPontos(painel, botao.getAttribute('data-desfaz'), -1);
            vibrar([15, 40, 15]);
        } else if (botao.classList.contains('juiz-menos')) {
            var ladoMenos = botao.closest('.juiz-lado');
            if (ladoMenos) mudarPontos(painel, ladoMenos.getAttribute('data-lado'), -1);
            vibrar(15);
        }

        // Evita toque repetido enquanto o servidor responde (a resposta troca a tela e tira a trava)
        if (botao.type === 'submit') {
            setTimeout(function () { painel.classList.add('enviando'); }, 0);
            setTimeout(function () { painel.classList.remove('enviando'); }, 5000);
        }
    }, true);

    function relogio(segundos) {
        var h = Math.floor(segundos / 3600), m = Math.floor(segundos / 60) % 60, s = segundos % 60;
        var dois = function (n) { return (n < 10 ? '0' : '') + n; };
        return h > 0 ? h + ':' + dois(m) + ':' + dois(s) : dois(m) + ':' + dois(s);
    }

    // A cada meio segundo: cronômetro e contagem do tempo (conta a partir de quando a tela apareceu)
    setInterval(function () {
        var agora = Date.now();

        document.querySelectorAll('[data-decorrido]').forEach(function (el) {
            var base = el.getAttribute('data-decorrido');
            if (el.dataset.base !== base) { el.dataset.base = base; el.dataset.visto = agora; }
            var segundos = parseInt(base, 10) + Math.floor((agora - parseInt(el.dataset.visto, 10)) / 1000);
            var texto = el.querySelector('.juiz-relogio-texto');
            if (texto && !isNaN(segundos)) texto.textContent = relogio(segundos);
        });

        document.querySelectorAll('.juiz-camada[data-tempo]:not(.escondida)').forEach(function (camada) {
            if (!camada.dataset.visto) camada.dataset.visto = agora;
            var total = parseInt(camada.getAttribute('data-tempo'), 10) || 30;
            var resta = Math.max(0, total - (agora - parseInt(camada.dataset.visto, 10)) / 1000);
            var circulo = camada.querySelector('.juiz-contagem');
            var numero = camada.querySelector('.juiz-contagem-numero');
            if (circulo) circulo.style.setProperty('--resta', (resta / total * 100).toFixed(1));
            if (numero) numero.textContent = Math.ceil(resta);
            if (resta <= 0) {
                camada.classList.add('escondida');
                vibrar([300, 120, 300]);
            }
        });
    }, 500);

    // O Blazor troca o conteúdo sem recarregar: confere se ainda está no placar
    new MutationObserver(function () {
        if (document.fullscreenElement && !document.querySelector('.juiz-paisagem')) soltar();
    }).observe(document.documentElement, { childList: true, subtree: true });
})();
