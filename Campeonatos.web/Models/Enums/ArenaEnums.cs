namespace Campeonatos.web.Models.Enums;

// O que a arena tem (coluna arena.Arena.Tipo)
public enum TipoArena : byte
{
    Areia = 1,
    Quadra = 2,
    AreiaEQuadra = 3
}

// Quem pode comentar num post (coluna arena.Post.Comentarios)
public enum QuemComenta : byte
{
    Todos = 0,
    Seguidores = 1,
    Ninguem = 2
}

// Motivo de uma denúncia (vai para o /admin)
public enum MotivoDenuncia : byte
{
    Spam = 1,
    Ofensivo = 2,
    Falso = 3,
    Outro = 4
}
