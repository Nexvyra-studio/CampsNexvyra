// Perfis de arenas: fotos (reduz no próprio celular antes de enviar), carrossel, curtir com
// dois toques, compartilhar link, localização e "carregar mais" ao chegar no fim da lista.
// Usa delegação de evento porque o Blazor troca a página sem recarregar os scripts.
window.arenaApp = window.arenaApp || {};

(function (app) {
    // ---------------------------------------------------------------
    // Fotos: o celular reduz (até 2048 px) e o servidor confere e grava
    // ---------------------------------------------------------------
    var blobs = {};
    var contador = 0;

    function carregarImagem(arquivo) {
        return new Promise(function (resolve, reject) {
            var url = URL.createObjectURL(arquivo);
            var img = new Image();
            img.onload = function () { URL.revokeObjectURL(url); resolve(img); };
            img.onerror = function () { URL.revokeObjectURL(url); reject(new Error('imagem')); };
            img.src = url;
        });
    }

    async function reduzir(arquivo, maxLado) {
        var fonte, largura, altura;
        try {
            fonte = await createImageBitmap(arquivo, { imageOrientation: 'from-image' });
            largura = fonte.width; altura = fonte.height;
        } catch (e) {
            fonte = await carregarImagem(arquivo);
            largura = fonte.naturalWidth; altura = fonte.naturalHeight;
        }

        var escala = Math.min(1, maxLado / Math.max(largura, altura));
        var w = Math.max(1, Math.round(largura * escala));
        var h = Math.max(1, Math.round(altura * escala));
        var canvas = document.createElement('canvas');
        canvas.width = w;
        canvas.height = h;
        var ctx = canvas.getContext('2d');
        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, w, h);
        ctx.drawImage(fonte, 0, 0, w, h);
        if (fonte.close) fonte.close();

        var blob = await new Promise(function (r) { canvas.toBlob(r, 'image/jpeg', 0.88); });
        if (!blob) throw new Error('canvas');
        return { blob: blob, largura: w, altura: h };
    }

    function esperar(ms) { return new Promise(function (r) { setTimeout(r, ms); }); }

    // Volta da câmera: o celular deixou a página em segundo plano e a conexão do Blazor pode estar
    // se refazendo. Espera a página aparecer e tenta de novo por até ~20 s, em vez de perder a foto.
    async function chamar(dotnet, metodo) {
        var args = Array.prototype.slice.call(arguments, 2);
        for (var tentativa = 0; tentativa < 27; tentativa++) {
            if (document.visibilityState === 'hidden') {
                await new Promise(function (r) {
                    var volta = function () {
                        if (document.visibilityState !== 'hidden') { document.removeEventListener('visibilitychange', volta); r(); }
                    };
                    document.addEventListener('visibilitychange', volta);
                });
            }
            try {
                return await dotnet.invokeMethodAsync.apply(dotnet, [metodo].concat(args));
            } catch (e) {
                await esperar(750);
            }
        }
        throw new Error('sem conexão');
    }

    // Liga um <input type=file> ao componente Blazor (uma vez por input)
    // ---------------------------------------------------------------
    // Ajustar a foto (perfil): arrasta para posicionar e aproxima com
    // dois dedos, a roda do mouse ou a barrinha. Devolve um JPEG quadrado
    // (ou null se a pessoa cancelar). forma: 'circulo' | 'quadrado'
    // ---------------------------------------------------------------
    async function abrirImagem(arquivo) {
        try {
            return await createImageBitmap(arquivo, { imageOrientation: 'from-image' });
        } catch (e) {
            return await carregarImagem(arquivo);
        }
    }

    function recortar(arquivo, forma) {
        return new Promise(async function (resolve) {
            var img;
            try { img = await abrirImagem(arquivo); } catch (e) { return resolve(null); }
            var iw = img.width || img.naturalWidth, ih = img.height || img.naturalHeight;

            var tela = document.createElement('div');
            tela.className = 'recorte-tela';
            tela.innerHTML =
                '<div class="recorte-topo"><button type="button" class="recorte-cancelar" aria-label="Cancelar"><i class="bi bi-x-lg"></i></button>' +
                '<b>Ajustar foto</b><button type="button" class="recorte-usar">Usar</button></div>' +
                '<div class="recorte-area"><canvas></canvas><div class="recorte-mascara ' + (forma === 'circulo' ? 'circulo' : 'quadrado') + '"></div>' +
                '<div class="recorte-dica"><i class="bi bi-arrows-move"></i></div></div>' +
                '<div class="recorte-zoom"><i class="bi bi-zoom-out"></i><input type="range" min="0" max="100" value="0" aria-label="Zoom"><i class="bi bi-zoom-in"></i></div>';
            document.body.appendChild(tela);
            document.body.style.overflow = 'hidden';

            var area = tela.querySelector('.recorte-area');
            var canvas = tela.querySelector('canvas');
            var barra = tela.querySelector('input[type=range]');
            var ctx = canvas.getContext('2d');
            var dpr = Math.min(window.devicePixelRatio || 1, 3);
            var lado = 0, minimo = 1, escala = 1, x = 0, y = 0;

            function limitar() {
                var w = iw * escala, h = ih * escala;
                x = Math.min(0, Math.max(lado - w, x));
                y = Math.min(0, Math.max(lado - h, y));
            }
            function desenhar() {
                ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
                ctx.fillStyle = '#0A1A3A';
                ctx.fillRect(0, 0, lado, lado);
                ctx.drawImage(img, x, y, iw * escala, ih * escala);
            }
            function medir() {
                var antigo = lado;
                lado = area.clientWidth;
                canvas.width = Math.round(lado * dpr);
                canvas.height = Math.round(lado * dpr);
                canvas.style.width = lado + 'px';
                canvas.style.height = lado + 'px';
                var novoMinimo = lado / Math.min(iw, ih);
                if (!antigo) {
                    minimo = escala = novoMinimo;
                    x = (lado - iw * escala) / 2;
                    y = (lado - ih * escala) / 2;
                } else {
                    var f = lado / antigo;
                    minimo = novoMinimo; escala *= f; x *= f; y *= f;
                }
                limitar(); desenhar();
            }
            // Zoom mantendo o ponto (cx, cy) da tela no lugar
            function zoom(nova, cx, cy) {
                nova = Math.max(minimo, Math.min(minimo * 5, nova));
                x = cx - (cx - x) * (nova / escala);
                y = cy - (cy - y) * (nova / escala);
                escala = nova;
                limitar(); desenhar();
                barra.value = Math.round(Math.log(escala / minimo) / Math.log(5) * 100);
            }

            var dedos = {};
            var inicioPinca = null;
            area.addEventListener('pointerdown', function (e) {
                area.setPointerCapture(e.pointerId);
                dedos[e.pointerId] = { x: e.clientX, y: e.clientY };
                tela.querySelector('.recorte-dica').style.opacity = '0';
                inicioPinca = null;
            });
            area.addEventListener('pointermove', function (e) {
                var antes = dedos[e.pointerId];
                if (!antes) return;
                var ids = Object.keys(dedos);
                if (ids.length === 1) {
                    x += e.clientX - antes.x;
                    y += e.clientY - antes.y;
                    dedos[e.pointerId] = { x: e.clientX, y: e.clientY };
                    limitar(); desenhar();
                } else if (ids.length === 2) {
                    dedos[e.pointerId] = { x: e.clientX, y: e.clientY };
                    var a = dedos[ids[0]], b = dedos[ids[1]];
                    var dist = Math.hypot(a.x - b.x, a.y - b.y);
                    var r = area.getBoundingClientRect();
                    var cx = (a.x + b.x) / 2 - r.left, cy = (a.y + b.y) / 2 - r.top;
                    if (!inicioPinca) inicioPinca = { dist: dist, escala: escala };
                    else zoom(inicioPinca.escala * dist / inicioPinca.dist, cx, cy);
                }
            });
            function soltar(e) { delete dedos[e.pointerId]; inicioPinca = null; }
            area.addEventListener('pointerup', soltar);
            area.addEventListener('pointercancel', soltar);
            area.addEventListener('wheel', function (e) {
                e.preventDefault();
                var r = area.getBoundingClientRect();
                zoom(escala * (e.deltaY < 0 ? 1.1 : 1 / 1.1), e.clientX - r.left, e.clientY - r.top);
            }, { passive: false });
            barra.addEventListener('input', function () {
                zoom(minimo * Math.pow(5, barra.value / 100), lado / 2, lado / 2);
            });
            window.addEventListener('resize', medir);

            function fechar(resultado) {
                window.removeEventListener('resize', medir);
                document.body.style.overflow = '';
                tela.remove();
                if (img.close) img.close();
                resolve(resultado);
            }
            tela.querySelector('.recorte-cancelar').addEventListener('click', function () { fechar(null); });
            tela.querySelector('.recorte-usar').addEventListener('click', function () {
                var saida = 720;
                var c = document.createElement('canvas');
                c.width = saida; c.height = saida;
                var k = saida / lado;
                var cx2 = c.getContext('2d');
                cx2.fillStyle = '#ffffff';
                cx2.fillRect(0, 0, saida, saida);
                cx2.drawImage(img, x * k, y * k, iw * escala * k, ih * escala * k);
                c.toBlob(function (blob) { fechar(blob); }, 'image/jpeg', 0.9);
            });

            requestAnimationFrame(medir);
        });
    }

    app.ligarFotos = function (input, dotnet, maxLado, recorte) {
        if (!input || input.dataset.ligado) return;
        input.dataset.ligado = '1';

        input.addEventListener('change', async function () {
            var arquivos = Array.prototype.slice.call(input.files || []);
            input.value = '';
            if (!arquivos.length) return;

            // Foto de perfil: ajusta antes (se cancelar, nada muda)
            var recortada = null;
            if (recorte) {
                recortada = await recortar(arquivos[0], recorte);
                if (!recortada) return;
                arquivos = [arquivos[0]];
            }

            var cabe;
            try {
                cabe = await chamar(dotnet, 'Comecou', arquivos.length);
            } catch (e) {
                alert('Sem conexão com o servidor. Recarregue a página e tente de novo.');
                return;
            }
            arquivos = arquivos.slice(0, Math.max(0, cabe));

            for (var i = 0; i < arquivos.length; i++) {
                var id = ++contador;
                var resultado = null;
                try {
                    resultado = recortada ? { blob: recortada } : await reduzir(arquivos[i], maxLado || 2048);
                } catch (e) {
                    // Não conseguiu abrir aqui: manda o original e o servidor decide
                    resultado = { blob: arquivos[i], largura: 0, altura: 0 };
                }
                blobs[id] = resultado.blob;
                var previa = URL.createObjectURL(resultado.blob);
                var continuar = true;
                try {
                    continuar = await chamar(dotnet, 'FotoEscolhida', id, previa);
                } catch (e) {
                    continuar = false;
                }
                delete blobs[id];
                if (!continuar) break;
            }
            try { await chamar(dotnet, 'Terminou'); } catch (e) { }
        });
    };

    // O Blazor pede os bytes da foto (vai em partes pela conexão, sem limite de mensagem)
    app.dadosFoto = async function (id) {
        var blob = blobs[id];
        if (!blob) return new Uint8Array(0);
        return new Uint8Array(await blob.arrayBuffer());
    };

    app.soltarPrevia = function (url) {
        try { URL.revokeObjectURL(url); } catch (e) { }
    };

    app.clicar = function (elemento) {
        if (elemento) elemento.click();
    };

    // ---------------------------------------------------------------
    // Carrossel do post: contador "2/7" e bolinhas
    // ---------------------------------------------------------------
    function atualizarCarrossel(trilho) {
        var largura = trilho.clientWidth || 1;
        var total = trilho.children.length;
        var atual = Math.min(total - 1, Math.max(0, Math.round(trilho.scrollLeft / largura)));
        var caixa = trilho.closest('.post-midia');
        if (!caixa) return;
        var contadorEl = caixa.querySelector('.post-contador');
        if (contadorEl) contadorEl.textContent = (atual + 1) + '/' + total;
        var pontos = caixa.parentElement ? caixa.parentElement.querySelectorAll('.post-pontos i') : [];
        pontos.forEach(function (p, i) { p.classList.toggle('on', i === atual); });
    }

    var agendado = null;
    document.addEventListener('scroll', function (evento) {
        var alvo = evento.target;
        if (!alvo || !alvo.classList || !alvo.classList.contains('post-trilho')) return;
        if (agendado) return;
        agendado = requestAnimationFrame(function () {
            agendado = null;
            atualizarCarrossel(alvo);
        });
    }, true);

    document.addEventListener('click', function (evento) {
        var seta = evento.target.closest('[data-carrossel]');
        if (seta) {
            var caixa = seta.closest('.post-midia');
            var trilho = caixa && caixa.querySelector('.post-trilho');
            if (trilho) {
                var passo = trilho.clientWidth * (seta.dataset.carrossel === 'ant' ? -1 : 1);
                trilho.scrollBy({ left: passo, behavior: 'smooth' });
            }
            return;
        }

        // Dois toques na foto: curte (nunca descurte) e mostra o coração
        var foto = evento.target.closest('[data-toque-duplo]');
        if (foto && evento.target.closest('button, a')) return;
        if (!foto) return;
        var agora = Date.now();
        var ultimo = Number(foto.dataset.ultimoToque || 0);
        foto.dataset.ultimoToque = agora;
        if (agora - ultimo > 320) return;
        foto.dataset.ultimoToque = 0;

        var cartao = foto.closest('.post-cartao');
        var botao = cartao && cartao.querySelector('[data-botao-curtir]');
        if (botao && botao.getAttribute('aria-pressed') !== 'true') botao.click();

        var coracao = document.createElement('i');
        coracao.className = 'bi bi-heart-fill coracao-pulo';
        foto.appendChild(coracao);
        setTimeout(function () { coracao.remove(); }, 900);
    });

    // ---------------------------------------------------------------
    // Compartilhar o link (celular abre a janela; computador copia)
    // ---------------------------------------------------------------
    app.compartilharLink = async function (url, titulo) {
        var completo = new URL(url, document.baseURI).href;
        if (navigator.share) {
            try {
                await navigator.share({ title: titulo, url: completo });
                return 'ok';
            } catch (e) {
                if (e && e.name === 'AbortError') return 'ok';
            }
        }
        try {
            if (navigator.clipboard && window.isSecureContext) {
                await navigator.clipboard.writeText(completo);
            } else {
                var campo = document.createElement('textarea');
                campo.value = completo;
                document.body.appendChild(campo);
                campo.select();
                document.execCommand('copy');
                campo.remove();
            }
            return 'copiado';
        } catch (e) {
            return 'erro';
        }
    };

    // ---------------------------------------------------------------
    // Localização (só quando a pessoa toca em "Perto de mim")
    // ---------------------------------------------------------------
    app.localizacao = function () {
        return new Promise(function (resolve) {
            if (!navigator.geolocation || !window.isSecureContext) return resolve(null);
            navigator.geolocation.getCurrentPosition(function (p) {
                resolve([Number(p.coords.latitude.toFixed(3)), Number(p.coords.longitude.toFixed(3))]);
            }, function () { resolve(null); }, { enableHighAccuracy: false, timeout: 15000, maximumAge: 600000 });
        });
    };

    // Localização real, na hora (post e ponto exato da arena). Precisa de https.
    // Devolve { ok, latitude, longitude, precisao (metros), erro: negado | inseguro | indisponivel | tempo }
    app.localizacaoExata = function () {
        return new Promise(function (resolve) {
            if (!window.isSecureContext) return resolve({ ok: false, erro: 'inseguro' });
            if (!navigator.geolocation) return resolve({ ok: false, erro: 'indisponivel' });
            navigator.geolocation.getCurrentPosition(function (p) {
                resolve({
                    ok: true,
                    latitude: Number(p.coords.latitude.toFixed(6)),
                    longitude: Number(p.coords.longitude.toFixed(6)),
                    precisao: Math.round(p.coords.accuracy || 0)
                });
            }, function (e) {
                resolve({ ok: false, erro: e && e.code === 1 ? 'negado' : e && e.code === 3 ? 'tempo' : 'indisponivel' });
            }, { enableHighAccuracy: true, timeout: 20000, maximumAge: 0 });
        });
    };

    // ---------------------------------------------------------------
    // Fim da lista: pede mais posts sozinho
    // ---------------------------------------------------------------
    app.observarFim = function (elemento, dotnet) {
        if (!elemento || !('IntersectionObserver' in window)) return;
        if (elemento._observador) elemento._observador.disconnect();
        var ocupado = false;
        var obs = new IntersectionObserver(async function (itens) {
            if (ocupado || !itens.some(function (i) { return i.isIntersecting; })) return;
            ocupado = true;
            try { await dotnet.invokeMethodAsync('CarregarMais'); } catch (e) { obs.disconnect(); }
            ocupado = false;
        }, { rootMargin: '600px 0px' });
        obs.observe(elemento);
        elemento._observador = obs;
    };

    app.pararDeObservar = function (elemento) {
        if (elemento && elemento._observador) elemento._observador.disconnect();
    };
})(window.arenaApp);
