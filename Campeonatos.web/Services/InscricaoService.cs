using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Campeonatos.web.Models.Formularios;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

public class InscricaoService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public InscricaoService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // Regra do link público: status "Inscrições abertas" e dentro do prazo
    public static bool InscricoesAbertasParaPublico(Campeonato campeonato) =>
        campeonato.Status == StatusCampeonato.Inscricoes
        && (campeonato.DataLimiteInscricao is null || Relogio.Hoje <= campeonato.DataLimiteInscricao);

    // Devolve null quando deu certo, ou a mensagem de erro para mostrar na tela.
    // peloProfessor = true ignora o prazo (o professor pode inscrever depois da data limite).
    public async Task<string?> InscreverAsync(int campeonatoCodigo, InscricaoFormulario dados, bool peloProfessor)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var campeonato = await db.Campeonatos.FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return "Campeonato não encontrado.";

        if (peloProfessor)
        {
            if (campeonato.Status is StatusCampeonato.EmAndamento or StatusCampeonato.Encerrado)
                return "Não é possível inscrever participantes depois que o campeonato começou.";
        }
        else if (!InscricoesAbertasParaPublico(campeonato))
        {
            return "As inscrições deste campeonato estão encerradas.";
        }

        var cpf = CpfValidador.SomenteNumeros(dados.Cpf);

        if (await db.Jogadores.AnyAsync(j => j.CampeonatoCodigo == campeonatoCodigo && j.Cpf == cpf))
            return "Este CPF já está inscrito neste campeonato.";

        db.Jogadores.Add(new Jogador
        {
            CampeonatoCodigo = campeonatoCodigo,
            Nome = dados.Nome.Trim(),
            Idade = dados.Idade ?? 0,
            Cpf = cpf,
            Telefone = CpfValidador.SomenteNumeros(dados.Telefone)
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Duas pessoas enviando o mesmo CPF ao mesmo tempo: o índice único do banco barra a segunda
            return "Este CPF já está inscrito neste campeonato.";
        }

        return null;
    }

    // ============ Inscrição com a conta do usuário ============

    // Inscrição com um toque: os dados vêm da conta do atleta.
    // Devolve null quando deu certo, ou a mensagem de erro para mostrar na tela.
    public async Task<string?> InscreverAtletaAsync(int campeonatoCodigo, int atletaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var campeonato = await db.Campeonatos.FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return "Campeonato não encontrado.";

        if (!InscricoesAbertasParaPublico(campeonato))
            return "As inscrições deste campeonato estão encerradas.";

        var atleta = await db.Usuarios.FirstOrDefaultAsync(a => a.Codigo == atletaCodigo);
        if (atleta is null)
            return "Sua conta não foi encontrada. Entre de novo.";

        var existente = await db.Jogadores
            .FirstOrDefaultAsync(j => j.CampeonatoCodigo == campeonatoCodigo && j.Cpf == atleta.Cpf);

        if (existente is not null)
        {
            if (existente.UsuarioCodigo == atleta.Codigo)
                return null; // já estava inscrito (ex.: tocou duas vezes no botão)

            // O professor já tinha inscrito esta pessoa sem conta: só liga à conta
            if (existente.UsuarioCodigo is null && existente.Telefone == atleta.Telefone)
            {
                existente.UsuarioCodigo = atleta.Codigo;
                await db.SaveChangesAsync();
                return null;
            }

            return "Já existe uma inscrição com o seu CPF neste campeonato. Fale com o organizador.";
        }

        var idade = atleta.IdadeEm(Relogio.Hoje);

        db.Jogadores.Add(new Jogador
        {
            CampeonatoCodigo = campeonatoCodigo,
            UsuarioCodigo = atleta.Codigo,
            Nome = atleta.Nome,
            Idade = idade > 0 ? idade : 1,
            Cpf = atleta.Cpf,
            Telefone = atleta.Telefone
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Dois toques ao mesmo tempo: o índice único (campeonato + CPF) barra o segundo
            return null;
        }

        return null;
    }

    public async Task<bool> EstaInscritoAsync(int campeonatoCodigo, int atletaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Jogadores.AnyAsync(j => j.CampeonatoCodigo == campeonatoCodigo && j.UsuarioCodigo == atletaCodigo);
    }

    // Liga à conta as inscrições que o professor fez antes (ou depois) de a pessoa criar a conta.
    // Só liga quando CPF E telefone batem, para ninguém "puxar" a inscrição de outra pessoa
    // só por saber o CPF dela.
    public async Task VincularInscricoesAsync(int atletaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var atleta = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(a => a.Codigo == atletaCodigo);
        if (atleta is null)
            return;

        var soltas = await db.Jogadores
            .Where(j => j.UsuarioCodigo == null && j.Cpf == atleta.Cpf && j.Telefone == atleta.Telefone)
            .ToListAsync();

        if (soltas.Count == 0)
            return;

        foreach (var jogador in soltas)
            jogador.UsuarioCodigo = atleta.Codigo;

        await db.SaveChangesAsync();
    }
}
