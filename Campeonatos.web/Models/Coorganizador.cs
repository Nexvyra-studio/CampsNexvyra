using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models;

// Quem ajuda a organizar um campeonato: um usuário que abriu o link de convite do criador
// e pediu para entrar. Só organiza depois que o criador aprova (Situacao = Ativo);
// aí pode fazer tudo no campeonato. Só o criador convida, aprova, recusa e tira organizadores.
public class Coorganizador
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public DateTime DataAceite { get; set; } = DateTime.UtcNow;   // quando pediu
    public SituacaoCoorganizador Situacao { get; set; } = SituacaoCoorganizador.Pendente;

    public Campeonato Campeonato { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}
