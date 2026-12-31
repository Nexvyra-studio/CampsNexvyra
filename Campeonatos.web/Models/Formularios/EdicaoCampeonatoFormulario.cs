using System.ComponentModel.DataAnnotations;
using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models.Formularios;

// Dados que o professor pode alterar depois de criar o campeonato.
// Igual ao formulário de criação, mas com datas e cidade opcionais
// (campeonatos antigos podem não ter) e com as regras das fases.
public class EdicaoCampeonatoFormulario
{
    [Required(ErrorMessage = "Informe o nome do campeonato.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    public Modalidade Modalidade { get; set; } = Modalidade.Areia;

    public string? Uf { get; set; }
    public string? Cidade { get; set; }

    [StringLength(150, ErrorMessage = "O local deve ter até 150 caracteres.")]
    public string? Local { get; set; }

    // Arena onde acontece (opcional; tem que ser da mesma cidade)
    public int? ArenaCodigo { get; set; }

    public DateOnly? DataCampeonato { get; set; }
    public DateOnly? DataLimiteInscricao { get; set; }

    [Range(3, 10, ErrorMessage = "Cada chave deve ter entre 3 e 10 duplas.")]
    public int DuplasPorChave { get; set; } = 4;

    [Range(1, 10, ErrorMessage = "Informe quantas duplas se classificam por chave.")]
    public int ClassificadosPorChave { get; set; } = 2;

    [Range(1, 3, ErrorMessage = "Escolha a premiação.")]
    public int LugaresPremiados { get; set; } = 3;

    public bool DisputaTerceiro { get; set; } = true;

    // Pódios: 1 = um só (como sempre foi) | 2 = Ouro e Prata | 3 = Ouro, Prata e Bronze
    [Range(1, 3, ErrorMessage = "Escolha quantos pódios.")]
    public int Divisoes { get; set; } = 1;

    public List<RegraFaseFormulario> Regras { get; set; } = new();
}

// Regras de uma fase já criada (pontos por set, sets e vantagem de 2)
public class RegraFaseFormulario
{
    public int FaseCodigo { get; set; }
    public string Nome { get; set; } = string.Empty;
    public int PontosPorSet { get; set; } = 21;
    public int MelhorDe { get; set; } = 1;
    public bool DiferencaMinima { get; set; } = true;

    // Algum jogo da fase já começou: as regras não mudam mais
    public bool Bloqueada { get; set; }
}
