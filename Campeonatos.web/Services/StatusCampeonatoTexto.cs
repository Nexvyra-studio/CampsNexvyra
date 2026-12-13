using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Services;

// Textos e cores do status, usados em várias telas
public static class StatusCampeonatoTexto
{
    public static string Texto(StatusCampeonato status) => status switch
    {
        StatusCampeonato.Rascunho => "Rascunho",
        StatusCampeonato.Inscricoes => "Inscrições abertas",
        StatusCampeonato.FormacaoDuplas => "Formação de duplas",
        StatusCampeonato.EmAndamento => "Em andamento",
        StatusCampeonato.Encerrado => "Encerrado",
        _ => status.ToString()
    };

    public static string Cor(StatusCampeonato status) => status switch
    {
        StatusCampeonato.Rascunho => "status-rascunho",
        StatusCampeonato.Inscricoes => "status-inscricoes",
        StatusCampeonato.FormacaoDuplas => "status-duplas",
        StatusCampeonato.EmAndamento => "status-andamento",
        StatusCampeonato.Encerrado => "status-encerrado",
        _ => "status-rascunho"
    };

    // Frase curta do que o professor precisa fazer agora (usada na lista de campeonatos)
    public static string ProximaAcao(StatusCampeonato status) => status switch
    {
        StatusCampeonato.Rascunho => "Abrir as inscrições",
        StatusCampeonato.Inscricoes => "Receber inscrições",
        StatusCampeonato.FormacaoDuplas => "Formar duplas e sortear as chaves",
        StatusCampeonato.EmAndamento => "Acompanhar os jogos",
        StatusCampeonato.Encerrado => "Ver o resultado",
        _ => ""
    };
}
