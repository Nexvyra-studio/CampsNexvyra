using System.Text.RegularExpressions;
using Campeonatos.web.Data;
using Campeonatos.web.Models.Enums;
using Campeonatos.web.Models.Formularios;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

public record ResumoPerfil(
    int Codigo, string Nome, string? Foto, string? Cidade, string? Uf, string? Bio, string? Instagram,
    int Inscricoes, int InscricoesAtivas, int Organizo, int OrganizoAoVivo, int ArenasSeguidas,
    ArenaMini? MinhaArena, bool EhAdmin, bool EhEu);

// Perfil da pessoa: foto, nome, cidade, frase (bio) e Instagram.
// Outras pessoas veem só foto, nome, cidade, bio, Instagram e os números. Telefone, e-mail e CPF nunca.
public partial class PerfilService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;
    private readonly UsuarioAtual _usuarioAtual;
    private readonly AdministracaoService _administracao;
    private readonly MunicipioService _municipios;
    private readonly FotoService _fotos;

    // O topo, o menu de baixo e o menu lateral pedem a foto na mesma página: busca uma vez só
    private (string Nome, string? Foto)? _minha;
    private bool _minhaLida;

    public PerfilService(IDbContextFactory<CampeonatoContext> dbFactory, UsuarioAtual usuarioAtual, AdministracaoService administracao,
                         MunicipioService municipios, FotoService fotos)
    {
        _dbFactory = dbFactory;
        _usuarioAtual = usuarioAtual;
        _administracao = administracao;
        _municipios = municipios;
        _fotos = fotos;
    }

    [GeneratedRegex("^[A-Za-z0-9._]{1,30}$")]
    private static partial Regex InstagramValido();

    // Nome e foto de quem está logado (topo e menus)
    public async Task<(string Nome, string? Foto)?> MinhaFotoAsync()
    {
        if (_minhaLida) return _minha;
        _minhaLida = true;

        var codigo = await _usuarioAtual.ObterCodigoAsync();
        if (codigo is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync();
        var u = await db.Usuarios.AsNoTracking().Where(x => x.Codigo == codigo)
            .Select(x => new { x.Nome, x.Foto }).FirstOrDefaultAsync();
        _minha = u is null ? null : (u.Nome, u.Foto);
        return _minha;
    }

    // Perfil de alguém (null = de quem está logado)
    public async Task<ResumoPerfil?> ResumoAsync(int? codigo = null)
    {
        var eu = await _usuarioAtual.ObterCodigoAsync();
        var alvo = codigo ?? eu;
        if (alvo is null) return null;
        var a = alvo.Value;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var u = await db.Usuarios.AsNoTracking().Where(x => x.Codigo == a)
            .Select(x => new { x.Codigo, x.Nome, x.Foto, x.Cidade, x.Uf, x.Bio, x.Instagram })
            .FirstOrDefaultAsync();
        if (u is null) return null;

        var inscricoes = await db.Jogadores.CountAsync(j => j.UsuarioCodigo == a);
        var ativas = await db.Jogadores.CountAsync(j => j.UsuarioCodigo == a && j.Campeonato.Status != StatusCampeonato.Encerrado
                                                        && j.Campeonato.Status != StatusCampeonato.Rascunho);
        var organizo = await db.Campeonatos.Where(OrganizacaoService.QuemOrganiza(a)).CountAsync();
        var aoVivo = await db.Campeonatos.Where(OrganizacaoService.QuemOrganiza(a)).CountAsync(c => c.Status == StatusCampeonato.EmAndamento);
        var seguidas = await db.ArenaSeguidores.CountAsync(s => s.UsuarioCodigo == a && !s.Arena.Suspensa);
        var arena = await db.Arenas.AsNoTracking().Where(x => x.DonoCodigo == a).OrderBy(x => x.Codigo)
            .Select(x => new ArenaMini(x.Codigo, x.Slug, x.Nome, x.Foto, x.Verificada)).FirstOrDefaultAsync();

        var ehEu = eu == a;
        return new ResumoPerfil(u.Codigo, u.Nome, u.Foto, u.Cidade, u.Uf, u.Bio, u.Instagram,
            inscricoes, ativas, organizo, aoVivo, seguidas, arena,
            ehEu && await _administracao.EhAdministradorAsync(), ehEu);
    }

    public async Task<PerfilFormulario?> FormularioAsync()
    {
        var codigo = await _usuarioAtual.ObterCodigoAsync();
        if (codigo is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync();
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == codigo);
        if (u is null) return null;
        return new PerfilFormulario
        {
            Nome = u.Nome,
            Telefone = u.Telefone,
            Uf = u.Uf,
            Cidade = u.Cidade,
            Bio = u.Bio,
            Instagram = u.Instagram,
            FotoAtual = u.Foto
        };
    }

    // Devolve (erro, nomeMudou). erro null = salvou.
    public async Task<(string? Erro, bool NomeMudou)> SalvarAsync(PerfilFormulario f)
    {
        var codigo = await _usuarioAtual.ObterCodigoAsync();
        if (codigo is null) return ("Sua sessão expirou. Entre de novo.", false);

        var nome = NomeCurto.Limpar(f.Nome);
        if (!NomeCurto.Completo(nome)) return ("Informe nome e sobrenome.", false);

        var telefone = new string((f.Telefone ?? "").Where(char.IsDigit).ToArray());
        if (telefone.StartsWith("55") && telefone.Length is 12 or 13) telefone = telefone[2..];
        if (telefone.Length is < 10 or > 11) return ("Telefone inválido. Use o DDD + número.", false);

        string? uf = null, cidade = null;
        if (!string.IsNullOrEmpty(f.Cidade))
        {
            var m = _municipios.Encontrar(f.Uf, f.Cidade);
            if (m is null) return ("Escolha a cidade da lista.", false);
            uf = m.Uf;
            cidade = m.Nome;
        }

        string? insta = null;
        if (!string.IsNullOrWhiteSpace(f.Instagram))
        {
            var t = f.Instagram.Trim();
            var i = t.IndexOf("instagram.com/", StringComparison.OrdinalIgnoreCase);
            if (i >= 0) t = t[(i + "instagram.com/".Length)..];
            t = t.Split('/', '?', '#')[0].TrimStart('@').Trim();
            if (!InstagramValido().IsMatch(t)) return ("Instagram inválido. Use só o @.", false);
            insta = t;
        }

        var bio = string.IsNullOrWhiteSpace(f.Bio) ? null : string.Join(' ', f.Bio.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (bio is { Length: > 150 }) bio = bio[..150];

        await using var db = await _dbFactory.CreateDbContextAsync();
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Codigo == codigo);
        if (u is null) return ("Conta não encontrada.", false);

        var fotoAntiga = u.Foto;
        if (f.FotoNova is not null)
        {
            var arquivo = _fotos.Confirmar(f.FotoNova);
            if (arquivo is null) return ("A foto expirou. Escolha de novo.", false);
            u.Foto = arquivo;
            f.FotoNova = null;
        }
        else if (f.RemoverFoto)
        {
            u.Foto = null;
        }

        var nomeMudou = u.Nome != nome;
        u.Nome = nome;
        u.Telefone = telefone;
        u.Uf = uf;
        u.Cidade = cidade;
        u.Bio = bio;
        u.Instagram = insta;

        // Nome igual nas inscrições (como no "completar nome")
        if (nomeMudou)
        {
            var inscricoes = await db.Jogadores.Where(j => j.UsuarioCodigo == codigo).ToListAsync();
            foreach (var inscricao in inscricoes)
                inscricao.Nome = nome;
        }

        await db.SaveChangesAsync();
        if (u.Foto != fotoAntiga) _fotos.Apagar(fotoAntiga);

        f.FotoAtual = u.Foto;
        f.RemoverFoto = false;
        _minhaLida = false;
        return (null, nomeMudou);
    }
}
