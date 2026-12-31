using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models;

// Perfil de uma arena (schema "arena"). Qualquer conta cria na hora, sem aprovação;
// o administrador do sistema pode dar o selo (Verificada) ou suspender pelo /admin.
public class Arena
{
    public int Codigo { get; set; }
    public int DonoCodigo { get; set; }
    public string Nome { get; set; } = string.Empty;

    // Nome sem acento e sem símbolo: não deixa criar duas arenas com o mesmo nome na mesma cidade
    public string NomeChave { get; set; } = string.Empty;

    // O @ da arena e o link: /arena/{Slug}
    public string Slug { get; set; } = string.Empty;

    public string? Bio { get; set; }
    public string Uf { get; set; } = string.Empty;
    public string Cidade { get; set; } = string.Empty;
    public string? Endereco { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    // true = Latitude/Longitude é o ponto exato (GPS do dono); false = centro da cidade
    public bool LocalExato { get; set; }

    public TipoArena Tipo { get; set; } = TipoArena.Areia;
    public byte? Quadras { get; set; }
    public string? Horario { get; set; }

    // Somente números, com DDD
    public string WhatsApp { get; set; } = string.Empty;

    // Sem o @
    public string? Instagram { get; set; }

    // Arquivos em /fotos (ver FotoService)
    public string? Foto { get; set; }
    public string? Capa { get; set; }

    public bool Verificada { get; set; }
    public bool Suspensa { get; set; }
    public DateTime DataCriacao { get; set; } = DateTime.UtcNow;

    public Usuario Dono { get; set; } = null!;
    public ICollection<ArenaPost> Posts { get; set; } = new List<ArenaPost>();
    public ICollection<ArenaSeguidor> Seguidores { get; set; } = new List<ArenaSeguidor>();
}

public class ArenaSeguidor
{
    public int ArenaCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public DateTime Data { get; set; } = DateTime.UtcNow;

    public Arena Arena { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}

public class ArenaPost
{
    public int Codigo { get; set; }
    public int ArenaCodigo { get; set; }
    public string? Texto { get; set; }

    // Campeonato marcado no post (opcional)
    public int? CampeonatoCodigo { get; set; }

    public QuemComenta QuemComenta { get; set; } = QuemComenta.Todos;
    public DateTime Data { get; set; } = DateTime.UtcNow;

    // Onde o post foi feito (GPS na hora de postar, opcional)
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? Local { get; set; }

    public Arena Arena { get; set; } = null!;
    public Campeonato? Campeonato { get; set; }
    public ICollection<ArenaFoto> Fotos { get; set; } = new List<ArenaFoto>();
    public ICollection<ArenaCurtida> Curtidas { get; set; } = new List<ArenaCurtida>();
    public ICollection<ArenaComentario> Comentarios { get; set; } = new List<ArenaComentario>();
}

public class ArenaFoto
{
    public int Codigo { get; set; }
    public int PostCodigo { get; set; }
    public string Arquivo { get; set; } = string.Empty;
    public byte Ordem { get; set; }
    public short Largura { get; set; }
    public short Altura { get; set; }

    public ArenaPost Post { get; set; } = null!;
}

public class ArenaCurtida
{
    public int PostCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public DateTime Data { get; set; } = DateTime.UtcNow;

    public ArenaPost Post { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}

public class ArenaComentario
{
    public int Codigo { get; set; }
    public int PostCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public string Texto { get; set; } = string.Empty;
    public DateTime Data { get; set; } = DateTime.UtcNow;

    public ArenaPost Post { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}

// A arena não deixa esta pessoa comentar nos posts dela
public class ArenaBloqueio
{
    public int ArenaCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public DateTime Data { get; set; } = DateTime.UtcNow;
}

public class ArenaDenuncia
{
    public int Codigo { get; set; }
    public int ArenaCodigo { get; set; }
    public int? PostCodigo { get; set; }
    public int? ComentarioCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public MotivoDenuncia Motivo { get; set; }
    public DateTime Data { get; set; } = DateTime.UtcNow;
    public bool Resolvida { get; set; }

    public Arena Arena { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}
