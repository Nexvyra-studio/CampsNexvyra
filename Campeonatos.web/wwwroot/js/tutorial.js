// Passo a passo de primeiro uso.
// O servidor (GuiaTutorial.razor) manda, a cada render, o que acender e travar.
// Aqui NÃO guardamos em que parte estamos — só desenhamos o destaque, travamos a
// tela e avisamos o servidor quando a pessoa toca/preenche o que está aceso.
window.tutorial = (() => {
    // Lembra, até fechar o navegador ou sair da conta, que a pessoa respondeu "Não"
    const adiado = () => document.cookie.split('; ').includes('tutorial_adiado=1');
    const adiar = () => { document.cookie = 'tutorial_adiado=1; path=/; SameSite=Lax'; };

    // Sempre liberados: o cartão do tutorial e os avisos do próprio Blazor
    const SEMPRE = '.tutorial-cartao, .tutorial-fundo, #components-reconnect-modal, #blazor-error-ui';
    const FOLGA = 10;           // espaço em volta do que está aceso
    const ESPERA_SUMIDO = 1500; // se o alvo não aparece por esse tempo, pede para o servidor pular

    let donoId = null;   // qual instância do componente manda agora
    let dono = null;     // referência .NET dessa instância
    let seletor = '';
    let tipo = '';
    let travado = false;
    let podePular = false;
    let sombra = null;
    let quadro = 0;
    let sumidoDesde = 0;
    let focoLigado = false;

    // Existe de verdade na tela (não some atrás de 0x0 nem display:none)?
    const alvoVisivel = () => {
        if (!seletor) return false;
        return [...document.querySelectorAll(seletor)].some(el => {
            const r = el.getBoundingClientRect();
            return r.width > 0 && r.height > 0;
        });
    };

    const preenchido = (sel) => {
        const el = document.querySelector(sel);
        if (!el) return false;
        const campos = el.matches('input, select, textarea') ? [el] : [...el.querySelectorAll('input, select, textarea')];
        const radios = campos.filter(c => c.type === 'radio');
        if (radios.length) return radios.some(r => r.checked);
        return campos.length > 0 && campos.every(c => String(c.value ?? '').trim() !== '');
    };

    const chacoalhar = (sel) => {
        const el = document.querySelector(sel);
        if (!el) return;
        el.classList.remove('tutorial-chacoalha');
        void el.offsetWidth;
        el.classList.add('tutorial-chacoalha');
        el.querySelector('input, select, textarea')?.focus();
    };

    // Acende o alvo e, se mudou, rola a tela até ele e põe o cursor no campo
    const marcar = (rolar) => {
        document.querySelectorAll('.tutorial-alvo').forEach(e => e.classList.remove('tutorial-alvo'));
        if (!seletor) return;
        const els = document.querySelectorAll(seletor);
        els.forEach(e => e.classList.add('tutorial-alvo'));
        if (rolar && els[0]) {
            const r = els[0].getBoundingClientRect();
            if (r.top < 70 || r.bottom > window.innerHeight * 0.6)
                els[0].scrollIntoView({ behavior: 'smooth', block: 'center' });
            if (tipo === 'campo') {
                const campo = els[0].matches('input, select, textarea')
                    ? els[0] : els[0].querySelector('input:not([type=radio]), select, textarea');
                campo?.focus({ preventScroll: true });
            }
        }
    };

    // Chamado pelo servidor a cada render
    const focar = (id, sel, tp, lock, rolar, pular, ref) => {
        donoId = id;
        if (ref) dono = ref;
        const mudou = (sel || '') !== seletor || (tp || '') !== tipo;
        seletor = sel || '';
        tipo = tp || '';
        travado = !!lock;
        podePular = !!pular;
        sumidoDesde = 0;
        criarSombra();
        marcar(rolar || mudou);
        if (!focoLigado) {
            focoLigado = true;
            // Volta de foco (ex.: depois do WhatsApp): pede ao servidor para conferir
            window.addEventListener('focus', () => { if (dono) dono.invokeMethodAsync('ReconferirAsync'); });
        }
    };

    const destravar = (id) => {
        // Se uma instância mais nova já assumiu, uma instância antiga morrendo não desliga nada
        if (id && donoId && id !== donoId) return;
        seletor = '';
        tipo = '';
        travado = false;
        donoId = null;
        dono = null;
        if (quadro) cancelAnimationFrame(quadro);
        quadro = 0;
        sombra?.remove();
        sombra = null;
        document.querySelectorAll('.tutorial-alvo').forEach(e => e.classList.remove('tutorial-alvo'));
    };

    // ---------- Trava ----------
    const permitido = (alvo) => {
        if (!(alvo instanceof Element)) return true;
        if (alvo.closest(SEMPRE)) return true;
        if (!travado || !seletor) return true;
        // Se o que deveria estar aceso não está na tela, NÃO trava nada,
        // senão a tela congela e a pessoa não consegue fazer o passo
        if (!alvoVisivel()) return true;
        return !!alvo.closest(seletor);
    };

    const aoEvento = (e) => {
        const origem = e.type === 'submit' ? (e.submitter || e.target) : e.target;

        if (!permitido(origem)) {
            if (e.type === 'change') return; // o Blazor precisa das mudanças de valor
            if (e.type === 'keydown' && !['Enter', ' ', 'Spacebar'].includes(e.key)) return;
            e.preventDefault();
            e.stopPropagation();
            e.stopImmediatePropagation();
            return;
        }

        if (!seletor || !dono) return;
        if (e.target instanceof Element && e.target.closest(SEMPRE)) return;

        // Tocou/preencheu o que está aceso? Avisa o servidor (ele decide avançar)
        const dentro = origem instanceof Element && origem.closest(seletor);
        if (!dentro) return;
        const s = seletor;

        if (tipo === 'tocar' && e.type === 'click') {
            setTimeout(() => dono?.invokeMethodAsync('AutoAvancarAsync', s), 150);
        } else if (tipo === 'campo') {
            if (e.type === 'keydown' && e.key === 'Enter' && !(e.target instanceof HTMLTextAreaElement)) {
                e.preventDefault();
                e.stopPropagation();
                if (preenchido(s)) dono?.invokeMethodAsync('AutoAvancarAsync', s); else chacoalhar(s);
            } else if (e.type === 'change' && preenchido(s)) {
                setTimeout(() => dono?.invokeMethodAsync('AutoAvancarAsync', s), 200);
            }
        }
    };

    ['mousedown', 'click', 'dblclick', 'submit', 'keydown', 'contextmenu', 'change']
        .forEach(t => document.addEventListener(t, aoEvento, true));

    // ---------- Tela escurecida com "buraco" no alvo ----------
    const criarSombra = () => {
        if (!sombra) {
            sombra = document.createElement('div');
            sombra.className = 'tutorial-sombra';
            document.body.appendChild(sombra);
        }
        if (!quadro) quadro = requestAnimationFrame(desenhar);
    };

    const desenhar = () => {
        quadro = requestAnimationFrame(desenhar);
        if (!sombra) return;

        const w = window.innerWidth, h = window.innerHeight;
        let caminho = `M0 0H${w}V${h}H0Z`;
        let achou = false;
        if (seletor && travado) {
            document.querySelectorAll(seletor).forEach(el => {
                const r = el.getBoundingClientRect();
                if (r.width === 0 || r.height === 0) return;
                achou = true;
                if (!el.classList.contains('tutorial-alvo')) el.classList.add('tutorial-alvo');
                const x = r.left - FOLGA, y = r.top - FOLGA;
                const lw = r.width + FOLGA * 2, lh = r.height + FOLGA * 2;
                const c = Math.min(18, lw / 2, lh / 2);
                caminho += `M${x + c} ${y}h${lw - 2 * c}a${c} ${c} 0 0 1 ${c} ${c}v${lh - 2 * c}` +
                    `a${c} ${c} 0 0 1 ${-c} ${c}h${-(lw - 2 * c)}a${c} ${c} 0 0 1 ${-c} ${-c}` +
                    `v${-(lh - 2 * c)}a${c} ${c} 0 0 1 ${c} ${-c}Z`;
            });
        }
        sombra.style.clipPath = `path(evenodd, "${caminho}")`;
        // Sem alvo visível, não escurece (senão fica tela escura sem buraco, parecendo travada)
        sombra.style.display = (seletor && travado && !achou) ? 'none' : (travado ? 'block' : 'none');

        // O alvo não existe nesta tela: pede ao servidor para pular (se não for a última parte)
        if (seletor && travado && !achou && podePular && dono) {
            if (!sumidoDesde) sumidoDesde = performance.now();
            else if (performance.now() - sumidoDesde > ESPERA_SUMIDO) {
                sumidoDesde = 0;
                const s = seletor;
                dono.invokeMethodAsync('AutoAvancarAsync', s);
            }
        } else {
            sumidoDesde = 0;
        }
    };

    return { adiado, adiar, focar, destravar, preenchido, chacoalhar };
})();
