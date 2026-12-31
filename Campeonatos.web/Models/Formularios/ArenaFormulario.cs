using System.ComponentModel.DataAnnotations;
using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models.Formularios;

// O que o dono preenche ao criar/editar o perfil da arena.
// Separado da classe Arena para a tela não mexer em Verificada, Suspensa ou DonoCodigo.
public class ArenaFormulario
{
    [Required(ErrorMessage = "Informe o nome da arena.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 80 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    // O @ (opcional: se vazio, é gerado pelo nome)
    [StringLength(30, ErrorMessage = "O @ deve ter até 30 caracteres.")]
    public string? Slug { get; set; }

    [StringLength(300, ErrorMessage = "A descrição deve ter até 300 caracteres.")]
    public string? Bio { get; set; }

    [Required(ErrorMessage = "Escolha o estado.")]
    public string? Uf { get; set; }

    [Required(ErrorMessage = "Escolha a cidade.")]
    public string? Cidade { get; set; }

    [StringLength(150, ErrorMessage = "O endereço deve ter até 150 caracteres.")]
    public string? Endereco { get; set; }

    // Ponto exato pelo GPS ("Usar minha localização agora"); vazio = centro da cidade
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public TipoArena Tipo { get; set; } = TipoArena.Areia;

    [Range(1, 99, ErrorMessage = "Quadras: de 1 a 99.")]
    public int? Quadras { get; set; }

    [StringLength(30, ErrorMessage = "O horário deve ter até 30 caracteres.")]
    public string? Horario { get; set; }

    [Required(ErrorMessage = "Informe o WhatsApp da arena.")]
    [StringLength(20, ErrorMessage = "WhatsApp inválido.")]
    public string WhatsApp { get; set; } = string.Empty;

    [StringLength(60, ErrorMessage = "Instagram inválido.")]
    public string? Instagram { get; set; }

    // Fotos novas escolhidas (nome na pasta temp) e as que já estão publicadas
    public string? FotoNova { get; set; }
    public string? CapaNova { get; set; }
    public string? FotoAtual { get; set; }
    public string? CapaAtual { get; set; }
    public bool RemoverFoto { get; set; }
    public bool RemoverCapa { get; set; }
}
