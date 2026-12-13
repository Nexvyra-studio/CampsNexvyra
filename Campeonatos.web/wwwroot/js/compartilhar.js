// Transforma um elemento da página em imagem PNG e compartilha (celular) ou baixa (computador).
// A imagem é preparada assim que a página abre, para o botão responder na hora:
// o celular só deixa abrir a janela de compartilhar logo depois do toque.
window.campeonatos = window.campeonatos || {};

(function (app) {
    let arquivoPronto = null;
    let nomeArquivo = 'tabela.png';
    let titulo = '';

    function carregarScript(src) {
        return new Promise(function (resolve, reject) {
            if (window.html2canvas) return resolve();
            const s = document.createElement('script');
            s.src = src;
            s.onload = resolve;
            s.onerror = reject;
            document.head.appendChild(s);
        });
    }

    function botoes(texto, desabilitar) {
        document.querySelectorAll('[data-compartilhar]').forEach(function (b) {
            if (texto) b.textContent = b.dataset.compartilhar === 'baixar' ? 'Baixar imagem' : texto;
            b.disabled = desabilitar;
        });
    }

    async function gerar(elementoId) {
        await carregarScript('lib/html2canvas/html2canvas.min.js');
        const elemento = document.getElementById(elementoId);

        const canvas = await window.html2canvas(elemento, {
            scale: 2,
            backgroundColor: '#ffffff',
            windowWidth: 800,
            // Na imagem o cartão tem sempre a mesma largura, mesmo gerado no celular
            onclone: function (doc) {
                const copia = doc.getElementById(elementoId);
                copia.style.width = '720px';
                copia.style.maxWidth = '720px';
            }
        });

        const blob = await new Promise(function (r) { canvas.toBlob(r, 'image/png'); });
        return new File([blob], nomeArquivo, { type: 'image/png' });
    }

    function baixar(arquivo) {
        const url = URL.createObjectURL(arquivo);
        const a = document.createElement('a');
        a.href = url;
        a.download = arquivo.name;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(function () { URL.revokeObjectURL(url); }, 5000);
    }

    // Chamado pela página quando ela termina de desenhar o cartão
    app.prepararImagem = async function (elementoId, nome, tituloCompartilhar) {
        nomeArquivo = nome;
        titulo = tituloCompartilhar;
        arquivoPronto = null;
        botoes('Preparando imagem...', true);
        try {
            arquivoPronto = await gerar(elementoId);
            botoes('Compartilhar imagem', false);
        } catch (e) {
            console.error(e);
            botoes('Não foi possível gerar a imagem', true);
        }
    };

    // Botão "Compartilhar imagem"
    app.compartilhar = async function () {
        if (!arquivoPronto) return;
        if (navigator.canShare && navigator.canShare({ files: [arquivoPronto] })) {
            try {
                await navigator.share({ files: [arquivoPronto], title: titulo });
                return;
            } catch (e) {
                if (e.name === 'AbortError') return; // a pessoa fechou a janela
            }
        }
        // Sem compartilhamento (computador ou endereço sem https): baixa o arquivo
        baixar(arquivoPronto);
    };

    // Botão "Baixar imagem"
    app.baixar = function () {
        if (arquivoPronto) baixar(arquivoPronto);
    };
})(window.campeonatos);
