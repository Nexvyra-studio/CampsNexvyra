// Atualização automática das telas estáticas (ex.: área do juiz).
// Quando a página tem um botão com data-auto-atualizar="5", ele é "tocado" sozinho a cada 5 segundos.
// Só existe nas telas de espera (escolher quadra, sem jogo, próximo jogo): durante o placar
// o botão não aparece, então nada atrapalha quem está marcando pontos.
// Usa MutationObserver porque o Blazor troca o conteúdo da página sem recarregar o script.
(function () {
    var temporizador = null;

    function agendar() {
        clearTimeout(temporizador);
        var botao = document.querySelector('[data-auto-atualizar]');
        if (!botao) return;

        var segundos = parseInt(botao.getAttribute('data-auto-atualizar'), 10) || 5;
        temporizador = setTimeout(function () {
            var atual = document.querySelector('[data-auto-atualizar]');
            // Aba escondida (celular bloqueado, outra aba): espera voltar
            if (atual && document.visibilityState === 'visible' && !atual.disabled) {
                atual.click();
            } else {
                agendar();
            }
        }, segundos * 1000);
    }

    var observador = new MutationObserver(function () { agendar(); });

    function iniciar() {
        observador.observe(document.body, { childList: true, subtree: true });
        agendar();
    }

    document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'visible') agendar();
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', iniciar);
    } else {
        iniciar();
    }
})();
