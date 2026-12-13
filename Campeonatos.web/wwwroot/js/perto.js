// "Usar minha localização" na página Campeonatos por perto.
// Pega a posição do celular e envia por POST (assim ela não fica no endereço da página nem no histórico).
// Usa delegação de evento porque o Blazor troca a página sem recarregar os scripts.
// Obs.: o navegador só libera a localização em https (túnel/hospedagem) ou em localhost.
(function () {
    document.addEventListener('click', function (evento) {
        var botao = evento.target.closest('[data-usar-localizacao]');
        if (!botao) return;

        evento.preventDefault();
        var form = document.getElementById('form-perto');
        var aviso = document.getElementById('aviso-localizacao');
        if (!form) return;

        var textoOriginal = botao.innerHTML;

        function mostrarAviso(texto) {
            if (aviso) {
                aviso.textContent = texto;
                aviso.hidden = false;
            }
            botao.disabled = false;
            botao.innerHTML = textoOriginal;
        }

        if (!navigator.geolocation || !window.isSecureContext) {
            mostrarAviso('Este navegador não liberou a localização (ela só funciona em endereço https). Busque pela cidade logo abaixo.');
            return;
        }

        if (aviso) aviso.hidden = true;
        botao.disabled = true;
        botao.innerHTML = '<span class="spinner-border spinner-border-sm" aria-hidden="true"></span> Procurando você...';

        navigator.geolocation.getCurrentPosition(function (posicao) {
            // 3 casas decimais (~100 m) já bastam: a distância é até o centro da cidade do campeonato
            form.querySelector('[name=lat]').value = posicao.coords.latitude.toFixed(3);
            form.querySelector('[name=lon]').value = posicao.coords.longitude.toFixed(3);
            form.submit();
        }, function (erro) {
            mostrarAviso(erro.code === 1
                ? 'Você não permitiu o acesso à localização. Libere nas configurações do navegador ou busque pela cidade.'
                : 'Não foi possível descobrir sua localização agora. Tente de novo ou busque pela cidade.');
        }, { enableHighAccuracy: false, timeout: 15000, maximumAge: 600000 });
    });
})();
