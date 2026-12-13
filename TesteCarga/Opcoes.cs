namespace Campeonatos.TesteCarga;

internal sealed class Opcoes
{
    public Uri Url { get; private set; } = new("http://localhost:5080/");
    public string? Campeonato { get; private set; }
    public int[] Etapas { get; private set; } = { 50, 100, 250, 500, 750, 1000 };
    public int Duracao { get; private set; } = 60;
    public bool Juizes { get; private set; }
    public double PontoACada { get; private set; } = 5;
    public int? Teloes { get; private set; }
    public bool Rotatividade { get; private set; } = true;
    public bool NaoParar { get; private set; }
    public bool Detalhes { get; private set; }
    public string Banco { get; private set; } =
        "Server=localhost;Database=Campeonatos;Trusted_Connection=True;TrustServerCertificate=True";

    public static Opcoes Ler(string[] args)
    {
        var op = new Opcoes();
        for (var i = 0; i < args.Length; i++)
        {
            string Valor() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Faltou o valor de {args[i]}");

            switch (args[i].ToLowerInvariant())
            {
                case "--url":
                    var url = Valor();
                    op.Url = new Uri(url.EndsWith('/') ? url : url + "/");
                    break;
                case "--campeonato":
                    op.Campeonato = Valor();
                    break;
                case "--etapas":
                    op.Etapas = Valor().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(int.Parse).Where(n => n > 0).Order().ToArray();
                    break;
                case "--duracao":
                    op.Duracao = Math.Max(10, int.Parse(Valor()));
                    break;
                case "--juizes":
                    op.Juizes = true;
                    break;
                case "--ponto-a-cada":
                    op.PontoACada = Math.Max(0.5, double.Parse(Valor().Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture));
                    break;
                case "--teloes":
                    op.Teloes = Math.Max(0, int.Parse(Valor()));
                    break;
                case "--sem-rotatividade":
                    op.Rotatividade = false;
                    break;
                case "--nao-parar":
                    op.NaoParar = true;
                    break;
                case "--detalhes":
                    op.Detalhes = true;
                    break;
                case "--banco":
                    op.Banco = Valor();
                    break;
                case "--ajuda":
                case "-h":
                case "--help":
                    op.Campeonato = null;
                    return op;
                default:
                    throw new ArgumentException($"Opção desconhecida: {args[i]}");
            }
        }

        if (op.Etapas.Length == 0)
            throw new ArgumentException("Informe ao menos uma etapa em --etapas");
        return op;
    }

    public static void MostrarAjuda()
    {
        Console.WriteLine("""

        TESTE DE CARGA — Campeonatos
        Simula pessoas com o placar aberto no celular, a tabela ao vivo e os telões,
        aumentando por etapas, e mostra até onde o seu PC aguenta.

        Uso:
          dotnet run -c Release -- --campeonato <slug> [opções]

        Obrigatório:
          --campeonato <slug>     o "nome no link" do campeonato (ex.: torneio-de-verao)

        Opções:
          --url <endereço>        onde está o sistema (padrão: http://localhost:5080)
                                  use https://campeonatos.nexvyra.com.br para testar pela Cloudflare
          --etapas 50,100,250     quantas pessoas em cada etapa (padrão: 50,100,250,500,750,1000)
          --duracao 60            segundos medindo cada etapa (padrão: 60)
          --juizes                juízes virtuais MARCAM PONTOS de verdade nos jogos (pede confirmação)
          --ponto-a-cada 5        segundos entre pontos de cada juiz virtual (padrão: 5)
          --teloes N              quantos telões abertos (padrão: 1 por quadra ativa)
          --sem-rotatividade      as pessoas não entram e saem (ficam até o fim)
          --nao-parar             não para quando passar do limite
          --detalhes              mostra a conversa com o servidor (para achar problemas)
          --banco "<conexão>"     connection string do SQL Server (padrão: localhost, Campeonatos)

        Exemplos:
          dotnet run -c Release -- --campeonato torneio-de-verao --etapas 10,50
          dotnet run -c Release -- --campeonato torneio-de-verao --juizes
          dotnet run -c Release -- --campeonato torneio-de-verao --url https://campeonatos.nexvyra.com.br --etapas 50,100,200

        """);
    }
}
