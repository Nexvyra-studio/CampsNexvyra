// Área do juiz: durante o placar a tela fica deitada.
// Android (Chrome): ao tocar em "Começar jogo" ou em qualquer botão do placar, entra em tela cheia
// e trava deitado. iPhone não deixa travar: o CSS (.juiz-paisagem) já desenha a tela girada.
// Quando sai do placar (jogo acabou, trocou de quadra), volta ao normal.
(function () {
    function travar() {
        var tela = document.documentElement;
        var travarDeitado = function () {
            if (screen.orientation && screen.orientation.lock) {
                screen.orientation.lock('landscape').catch(function () { });
            }
        };
        if (!document.fullscreenElement && tela.requestFullscreen) {
            tela.requestFullscreen({ navigationUI: 'hide' }).then(travarDeitado).catch(function () { });
        } else {
            travarDeitado();
        }
    }

    function soltar() {
        try { if (screen.orientation && screen.orientation.unlock) screen.orientation.unlock(); } catch (e) { }
        if (document.fullscreenElement && document.exitFullscreen) document.exitFullscreen().catch(function () { });
    }

    // Precisa ser num toque (regra do navegador)
    document.addEventListener('click', function (e) {
        var botao = e.target && e.target.closest ? e.target.closest('button') : null;
        if (!botao) return;
        if (botao.value === 'iniciar' || botao.closest('.juiz-paisagem')) travar();
    }, true);

    // O Blazor troca o conteúdo sem recarregar: confere se ainda está no placar
    new MutationObserver(function () {
        if (document.fullscreenElement && !document.querySelector('.juiz-paisagem')) soltar();
    }).observe(document.documentElement, { childList: true, subtree: true });
})();
