namespace Campeonatos.web.Models.Enums;

public enum SituacaoTutorial
{
    Perguntar = 0,    // ainda não respondeu se quer o passo a passo
    NaoMostrar = 1,   // marcou "não mostrar novamente" ou saiu do tutorial
    EmAndamento = 2,  // está fazendo o passo a passo
    Concluido = 3     // terminou o passo a passo
}
