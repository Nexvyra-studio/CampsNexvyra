// Fogos de artifício no telão quando sai a dupla campeã.
// Canvas em tela cheia, atrás do texto. iniciar() e parar() são idempotentes.
window.fogos = (() => {
    let canvas = null;
    let ctx = null;
    let quadro = 0;
    let foguetes = [];
    let particulas = [];
    let proximoLancamento = 0;
    let ligado = false;

    const aleatorio = (min, max) => min + Math.random() * (max - min);

    const redimensionar = () => {
        if (!canvas) return;
        canvas.width = window.innerWidth;
        canvas.height = window.innerHeight;
    };

    // Sobe um foguete que explode lá em cima
    const lancar = () => {
        const x = aleatorio(canvas.width * 0.15, canvas.width * 0.85);
        const alvoY = aleatorio(canvas.height * 0.12, canvas.height * 0.45);
        foguetes.push({
            x, y: canvas.height,
            vx: aleatorio(-0.6, 0.6),
            vy: -aleatorio(9, 12),
            alvoY,
            cor: aleatorio(0, 360) // matiz base da explosão
        });
    };

    // Explode em muitas partículas da mesma cor-base
    const explodir = (x, y, corBase) => {
        const quantidade = Math.floor(aleatorio(45, 80));
        for (let i = 0; i < quantidade; i++) {
            const ang = (Math.PI * 2 * i) / quantidade + aleatorio(-0.1, 0.1);
            const vel = aleatorio(2, 7);
            particulas.push({
                x, y,
                vx: Math.cos(ang) * vel,
                vy: Math.sin(ang) * vel,
                px: x, py: y,
                vida: 1,
                queda: aleatorio(0.008, 0.018),
                cor: corBase + aleatorio(-20, 20)
            });
        }
    };

    const passo = (agora) => {
        if (!ligado) return;
        quadro = requestAnimationFrame(passo);

        // Rastro: pinta um véu quase transparente em vez de limpar, para os fogos deixarem risco
        ctx.globalCompositeOperation = 'destination-out';
        ctx.fillStyle = 'rgba(0, 0, 0, 0.18)';
        ctx.fillRect(0, 0, canvas.width, canvas.height);
        ctx.globalCompositeOperation = 'lighter';

        if (agora >= proximoLancamento) {
            lancar();
            if (Math.random() < 0.35) lancar(); // às vezes dois juntos
            proximoLancamento = agora + aleatorio(550, 1100);
        }

        // Foguetes subindo
        for (let i = foguetes.length - 1; i >= 0; i--) {
            const f = foguetes[i];
            f.x += f.vx;
            f.y += f.vy;
            f.vy += 0.12; // gravidade freia a subida

            ctx.beginPath();
            ctx.arc(f.x, f.y, 2.5, 0, Math.PI * 2);
            ctx.fillStyle = `hsl(${f.cor}, 100%, 75%)`;
            ctx.fill();

            if (f.vy >= 0 || f.y <= f.alvoY) {
                explodir(f.x, f.y, f.cor);
                foguetes.splice(i, 1);
            }
        }

        // Partículas da explosão
        for (let i = particulas.length - 1; i >= 0; i--) {
            const p = particulas[i];
            p.px = p.x; p.py = p.y;
            p.x += p.vx;
            p.y += p.vy;
            p.vx *= 0.985; // atrito
            p.vy *= 0.985;
            p.vy += 0.06;  // gravidade
            p.vida -= p.queda;

            if (p.vida <= 0) {
                particulas.splice(i, 1);
                continue;
            }

            ctx.beginPath();
            ctx.moveTo(p.px, p.py);
            ctx.lineTo(p.x, p.y);
            ctx.strokeStyle = `hsla(${p.cor}, 100%, ${55 + p.vida * 20}%, ${p.vida})`;
            ctx.lineWidth = 2.5;
            ctx.stroke();
        }

        ctx.globalCompositeOperation = 'source-over';
    };

    const iniciar = () => {
        if (ligado) return;
        if (!canvas) {
            canvas = document.createElement('canvas');
            canvas.id = 'fogos-canvas';
            document.body.appendChild(canvas);
            ctx = canvas.getContext('2d');
            window.addEventListener('resize', redimensionar);
        }
        redimensionar();
        canvas.style.display = 'block';
        foguetes = [];
        particulas = [];
        proximoLancamento = 0;
        ligado = true;
        quadro = requestAnimationFrame(passo);
    };

    const parar = () => {
        ligado = false;
        if (quadro) cancelAnimationFrame(quadro);
        quadro = 0;
        if (canvas) {
            ctx.clearRect(0, 0, canvas.width, canvas.height);
            canvas.style.display = 'none';
        }
    };

    return { iniciar, parar };
})();
