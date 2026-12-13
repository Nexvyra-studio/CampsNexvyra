// Leva a tela até um elemento (usado ao trocar de página nas listas)
window.campeonatos = window.campeonatos || {};

window.campeonatos.rolarAte = function (elemento) {
    if (!elemento || !elemento.getBoundingClientRect) return;
    // Só rola se o topo do elemento estiver fora da tela
    const topo = elemento.getBoundingClientRect().top;
    if (topo < 70 || topo > window.innerHeight * 0.6) {
        elemento.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
};

// Tela de celular? (para mostrar menos itens por página)
window.campeonatos.ehCelular = function () {
    return window.matchMedia('(max-width: 575.98px)').matches;
};
