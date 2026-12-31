using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models;

public class Campeonato
{
    public int Codigo { get; set; }
    public int OrganizadorCodigo { get; set; }
    public string Nome { get; set; } = string.Empty;

    // Usado no link público, ex: "torneio-verao-2026"
    public string Slug { get; set; } = string.Empty;

    public Modalidade Modalidade { get; set; } = Modalidade.Areia;
    public StatusCampeonato Status { get; set; } = StatusCampeonato.Rascunho;
    public int DuplasPorChave { get; set; }
    public int ClassificadosPorChave { get; set; }

    // Dia em que o campeonato acontece
    public DateOnly? DataCampeonato { get; set; }

    // Último dia em que o participante consegue se inscrever pelo link.
    // Depois disso só o professor inscreve, pelo painel.
    public DateOnly? DataLimiteInscricao { get; set; }

    // Onde acontece. Cidade/UF vêm da lista do IBGE (Dados/municipios.csv);
    // Latitude/Longitude são o centro da cidade, usados no "perto de mim".
    public string? Cidade { get; set; }
    public string? Uf { get; set; }
    public string? Local { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    // Código do link de convite de juiz. Gerar outro faz o link antigo parar de funcionar.
    public string? ConviteArbitro { get; set; }

    // Código do link de convite para ajudar a organizar. Gerar outro faz o link antigo parar de funcionar.
    public string? ConviteOrganizador { get; set; }

    // Premiação: quantos lugares recebem medalha.
    // 1 = só o campeão (ouro) | 2 = 1º e 2º (ouro e prata) | 3 = 1º, 2º e 3º (ouro, prata e bronze)
    public int LugaresPremiados { get; set; } = 3;

    // Com 3 lugares e semifinal: true = os perdedores da semifinal jogam pelo 3º lugar;
    // false = os dois ficam em 3º (sem jogo).
    public bool DisputaTerceiro { get; set; } = true;

    // Divisões do mata-mata pela colocação nos grupos, cada uma com o seu pódio:
    // 1 = só Ouro (um mata-mata, como sempre foi) | 2 = Ouro e Prata | 3 = Ouro, Prata e Bronze.
    // Com mais de uma, todo pódio tem 1º, 2º e 3º.
    public int Divisoes { get; set; } = 1;

    // Desempate da classificação dos grupos (campeonato novo já nasce com a regra nova)
    public CriterioDesempate CriterioDesempate { get; set; } = CriterioDesempate.SaldoEntreEmpatadas;

    // Arena onde o campeonato acontece (opcional). Aparece no perfil da arena.
    public int? ArenaCodigo { get; set; }
    public Arena? Arena { get; set; }

    // Usuário dono do campeonato (quem organiza)
    public Usuario Organizador { get; set; } = null!;
    public ICollection<Fase> Fases { get; set; } = new List<Fase>();
    public ICollection<Chave> Chaves { get; set; } = new List<Chave>();
    public ICollection<Quadra> Quadras { get; set; } = new List<Quadra>();
    public ICollection<Jogador> Jogadores { get; set; } = new List<Jogador>();
    public ICollection<Dupla> Duplas { get; set; } = new List<Dupla>();
    public ICollection<Arbitro> Arbitros { get; set; } = new List<Arbitro>();
    public ICollection<Coorganizador> Coorganizadores { get; set; } = new List<Coorganizador>();
}
