using Campeonatos.web.Data;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Uma parte de um passo: um campo ou botão por vez.
// Tipo:
//   "campo"   -> preencher/escolher; avança quando o campo tem valor (ao sair dele, Enter ou "Próximo")
//   "tocar"   -> avança quando a pessoa toca no que está aceso
//   "ver"     -> só mostrar; avança no botão "Próximo"
//   "esperar" -> última parte; o passo muda sozinho quando o sistema percebe que foi feito
public record SubPasso(string Alvo, string Texto, string Tipo);

// Um passo do tutorial.
// Link: a página onde o passo é feito.
// Paginas: para cada página (caminho sem "/" no começo), as partes em ordem.
//          A chave "*" vale para qualquer outra página.
public record PassoTutorial(int Numero, string Titulo, string Link, IReadOnlyDictionary<string, SubPasso[]> Paginas);

// O passo a passo de primeiro uso.
// Cada passo é descoberto pelo que já existe no banco: o passo só muda
// quando o organizador realmente faz o que foi pedido.
public class TutorialService
{
    public const int TotalPassos = 7;

    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public TutorialService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<SituacaoTutorial> ObterSituacaoAsync(int organizadorCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Usuarios
            .Where(o => o.Codigo == organizadorCodigo)
            .Select(o => o.TutorialSituacao)
            .FirstOrDefaultAsync();
    }

    public async Task AlterarSituacaoAsync(int organizadorCodigo, SituacaoTutorial situacao)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        await db.Usuarios
            .Where(o => o.Codigo == organizadorCodigo)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.TutorialSituacao, situacao)
                .SetProperty(o => o.TutorialCampeonatoCodigo, (int?)null)
                .SetProperty(o => o.TutorialPasso, 0));
    }

    // Pula para o próximo passo mesmo sem ter feito (útil em teste solo, ex.: formar duplas sem ninguém)
    public async Task PularAsync(int organizadorCodigo, int passoAtual)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        await db.Usuarios
            .Where(o => o.Codigo == organizadorCodigo && o.TutorialPasso < passoAtual + 1)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.TutorialPasso, passoAtual + 1));
    }

    // Chamado quando um campeonato é criado: se o tutorial está esperando um, usa este
    public async Task VincularCampeonatoAsync(int organizadorCodigo, int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        await db.Usuarios
            .Where(o => o.Codigo == organizadorCodigo
                        && o.TutorialSituacao == SituacaoTutorial.EmAndamento
                        && o.TutorialCampeonatoCodigo == null)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.TutorialCampeonatoCodigo, campeonatoCodigo));
    }

    // Devolve o passo atual. Separa o passo "natural" (pelo estado do banco) do passo
    // que a pessoa pulou na mão (TutorialPasso). Mostra o maior dos dois.
    public async Task<PassoTutorial?> ObterPassoAsync(int organizadorCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var organizador = await db.Usuarios
            .Where(o => o.Codigo == organizadorCodigo)
            .Select(o => new { o.TutorialSituacao, o.TutorialCampeonatoCodigo, o.TutorialPasso })
            .FirstOrDefaultAsync();

        if (organizador is null || organizador.TutorialSituacao != SituacaoTutorial.EmAndamento)
            return null;

        var campeonato = organizador.TutorialCampeonatoCodigo is int codigo
            ? await db.Campeonatos.AsNoTracking()
                .Where(c => c.Codigo == codigo && c.OrganizadorCodigo == organizadorCodigo)
                .Select(c => new { c.Codigo, c.Status })
                .FirstOrDefaultAsync()
            : null;

        // Sem campeonato ainda: passo 1 (criar). O "pular" não vale aqui, porque os
        // próximos passos precisam de um campeonato para existir.
        if (campeonato is null)
            return MontarPasso(1, 0);

        // Passo natural, descoberto pelo que já existe no banco
        int natural;
        switch (campeonato.Status)
        {
            case StatusCampeonato.Rascunho:
                natural = 2;
                break;
            case StatusCampeonato.Inscricoes:
                natural = 3;
                break;
            case StatusCampeonato.FormacaoDuplas:
                var jogadores = await db.Jogadores.CountAsync(j => j.CampeonatoCodigo == campeonato.Codigo);
                var duplas = await db.Duplas.CountAsync(d => d.CampeonatoCodigo == campeonato.Codigo);
                natural = (duplas < 2 || jogadores > duplas * 2) ? 4 : 5;
                break;
            case StatusCampeonato.EmAndamento:
                var temQuadra = await db.Quadras.AnyAsync(q => q.CampeonatoCodigo == campeonato.Codigo);
                if (!temQuadra)
                {
                    natural = 6;
                    break;
                }
                var jogoComecou = await db.Partidas.AnyAsync(p =>
                    p.Fase.CampeonatoCodigo == campeonato.Codigo && p.Status != StatusPartida.Aguardando);
                natural = jogoComecou ? 8 : 7;
                break;
            default: // Encerrado
                natural = 8;
                break;
        }

        // O maior entre o natural e o que a pessoa pulou na mão
        var passo = Math.Max(natural, organizador.TutorialPasso);

        if (passo >= 8)
        {
            await db.Usuarios
                .Where(o => o.Codigo == organizadorCodigo)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.TutorialSituacao, SituacaoTutorial.Concluido));
            return null;
        }

        return MontarPasso(passo, campeonato.Codigo);
    }

    // Monta um passo pelo número, usando o campeonato como contexto
    private static PassoTutorial MontarPasso(int numero, int campeonatoCodigo)
    {
        var pagina = $"campeonatos/{campeonatoCodigo}";
        var chaves = $"{pagina}/chaves";
        var quadras = $"{pagina}/quadras";

        return numero switch
        {
            1 => new PassoTutorial(1, "Crie um campeonato", "campeonatos/novo",
                new Dictionary<string, SubPasso[]>
                {
                    ["campeonatos/novo"] =
                    [
                        new("#campo-nome", "Digite o nome do campeonato. Pode ser um de teste.", "campo"),
                        new("#campo-modalidade", "Escolha onde vai ser: areia ou quadra.", "campo"),
                        new("#campo-data", "Escolha o dia do campeonato.", "campo"),
                        new("#campo-limite", "Escolha até que dia as pessoas podem se inscrever.", "campo"),
                        new("#campo-porchave", "Quantas duplas ficam em cada chave? Cada dupla joga contra todas as outras da chave.", "campo"),
                        new("#campo-classificados", "Quantas duplas de cada chave passam para o mata-mata?", "campo"),
                        new("#botao-criar", "Tudo certo? Toque em Criar campeonato.", "esperar")
                    ],
                    ["*"] =
                    [
                        new(".sidebar .item-destaque, .menu-inferior .item-novo .bolha", "Toque em Novo campeonato.", "tocar")
                    ]
                }),

            2 => new PassoTutorial(2, "Abra as inscrições", pagina,
                new Dictionary<string, SubPasso[]>
                {
                    [pagina] =
                    [
                        new(".etapas", "Esta trilha mostra em que etapa o campeonato está.", "ver"),
                        new("#botao-abrir-inscricoes", "Toque em Abrir inscrições para o link de inscrição começar a funcionar.", "esperar")
                    ]
                }),

            3 => new PassoTutorial(3, "Receba as inscrições", pagina,
                new Dictionary<string, SubPasso[]>
                {
                    [pagina] =
                    [
                        new("#botao-enviar-link", "Toque aqui para mandar o link de inscrição no grupo do WhatsApp.", "tocar"),
                        new("#participantes", "Quem se inscreve aparece aqui. Para testar, você pode adicionar pessoas você mesmo.", "ver"),
                        new("#botao-encerrar", "Quando todos estiverem inscritos, toque em Encerrar inscrições.", "esperar")
                    ]
                }),

            4 => new PassoTutorial(4, "Forme as duplas", pagina,
                new Dictionary<string, SubPasso[]>
                {
                    [pagina] =
                    [
                        new("#botao-link-duplas", "Toque aqui para mandar o link: cada pessoa escolhe o próprio parceiro.", "tocar"),
                        new("#duplas", "Ou forme as duplas você mesmo aqui. Quando todos tiverem dupla, o tutorial segue.", "esperar")
                    ]
                }),

            5 => new PassoTutorial(5, "Sorteie as chaves", chaves,
                new Dictionary<string, SubPasso[]>
                {
                    [pagina] =
                    [
                        new("#botao-sortear-chaves", "Todas as duplas estão prontas. Toque em Sortear chaves e gerar jogos.", "tocar")
                    ],
                    [chaves] =
                    [
                        new("#regras", "Estas são as regras dos jogos: pontos por set e quantos sets. Já vêm no padrão.", "ver"),
                        new("#botao-sortear", "Toque em Sortear chaves.", "tocar"),
                        new("#sorteio", "Confira as chaves. Para trocar uma dupla de chave, mude a letra ao lado do nome.", "ver"),
                        new("#botao-confirmar", "Tudo certo? Toque em Confirmar para gerar os jogos.", "esperar")
                    ]
                }),

            6 => new PassoTutorial(6, "Cadastre as quadras", quadras,
                new Dictionary<string, SubPasso[]>
                {
                    [pagina] =
                    [
                        new("#botao-quadras", "Os jogos estão prontos. Toque em Quadras e árbitros.", "tocar")
                    ],
                    [quadras] =
                    [
                        new("#campo-quantidade", "Digite quantas quadras vão ser usadas.", "campo"),
                        new("#botao-criar-quadras", "Toque em Criar quadras. Os jogos vão para as quadras sozinhos.", "esperar")
                    ]
                }),

            _ => new PassoTutorial(7, "Comece o primeiro jogo", quadras,
                new Dictionary<string, SubPasso[]>
                {
                    [pagina] =
                    [
                        new("#botao-quadras", "Toque em Quadras e árbitros.", "tocar")
                    ],
                    [quadras] =
                    [
                        new(".codigo-arbitro", "Este é o código do árbitro. Com ele, o árbitro marca o placar pelo celular.", "ver"),
                        new(".botao-enviar-arbitro", "Toque aqui para mandar o código para o árbitro pelo WhatsApp.", "tocar"),
                        new("#telao", "Se tiver uma TV, abra o telão nela: mostra o placar ao vivo e os próximos jogos.", "ver"),
                        new("#quadras-ao-vivo", "O placar aparece aqui. Quando o árbitro começar o jogo, o tutorial termina.", "esperar")
                    ]
                })
        };
    }
}
