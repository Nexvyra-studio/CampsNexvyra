namespace Campeonatos.web.Models.Enums;

// Quem abriu o link de convite para ajudar a organizar
public enum SituacaoCoorganizador
{
    Pendente = 0,   // pediu: esperando o criador aprovar (ainda não mexe em nada)
    Ativo = 1,      // aprovado: organiza o campeonato
    Removido = 2    // tirado ou recusado pelo criador: não entra de novo pelo link
}
