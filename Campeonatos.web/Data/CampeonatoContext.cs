using Campeonatos.web.Models;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Data;

public class CampeonatoContext : DbContext
{
    public CampeonatoContext(DbContextOptions<CampeonatoContext> options) : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Arbitro> Arbitros => Set<Arbitro>();
    public DbSet<Coorganizador> Coorganizadores => Set<Coorganizador>();
    public DbSet<Campeonato> Campeonatos => Set<Campeonato>();
    public DbSet<Jogador> Jogadores => Set<Jogador>();
    public DbSet<Dupla> Duplas => Set<Dupla>();
    public DbSet<Chave> Chaves => Set<Chave>();
    public DbSet<Fase> Fases => Set<Fase>();
    public DbSet<Quadra> Quadras => Set<Quadra>();
    public DbSet<Partida> Partidas => Set<Partida>();
    public DbSet<SetPartida> SetsPartida => Set<SetPartida>();

    // Perfis de arenas (schema "arena")
    public DbSet<Arena> Arenas => Set<Arena>();
    public DbSet<ArenaSeguidor> ArenaSeguidores => Set<ArenaSeguidor>();
    public DbSet<ArenaPost> ArenaPosts => Set<ArenaPost>();
    public DbSet<ArenaFoto> ArenaFotos => Set<ArenaFoto>();
    public DbSet<ArenaCurtida> ArenaCurtidas => Set<ArenaCurtida>();
    public DbSet<ArenaComentario> ArenaComentarios => Set<ArenaComentario>();
    public DbSet<ArenaBloqueio> ArenaBloqueios => Set<ArenaBloqueio>();
    public DbSet<ArenaDenuncia> ArenaDenuncias => Set<ArenaDenuncia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ---------- Usuario ----------
        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("Usuario");
            e.HasKey(u => u.Codigo);
            e.Property(u => u.Nome).HasMaxLength(150);
            e.Property(u => u.Email).HasMaxLength(200);
            e.Property(u => u.SenhaHash).HasMaxLength(500);
            e.Property(u => u.Cpf).HasMaxLength(11).IsFixedLength().IsUnicode(false);
            e.Property(u => u.Telefone).HasMaxLength(11).IsUnicode(false);
            e.Property(u => u.Foto).HasMaxLength(60).IsUnicode(false);
            e.Property(u => u.Uf).HasMaxLength(2).IsFixedLength().IsUnicode(false);
            e.Property(u => u.Cidade).HasMaxLength(100);
            e.Property(u => u.Bio).HasMaxLength(150);
            e.Property(u => u.Instagram).HasMaxLength(30).IsUnicode(false);
            e.HasIndex(u => u.Email).IsUnique();
            e.HasIndex(u => u.Cpf).IsUnique();

            // Campeonato liberado no plano Avulso (sem navegação na classe)
            e.HasOne<Campeonato>()
                .WithMany()
                .HasForeignKey(u => u.CampeonatoPermitidoCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- Arbitro ----------
        modelBuilder.Entity<Arbitro>(e =>
        {
            e.ToTable("Arbitro", "camp");
            e.HasKey(a => a.Codigo);
            e.HasIndex(a => new { a.CampeonatoCodigo, a.UsuarioCodigo }).IsUnique();

            e.HasOne(a => a.Campeonato)
                .WithMany(c => c.Arbitros)
                .HasForeignKey(a => a.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(a => a.Usuario)
                .WithMany()
                .HasForeignKey(a => a.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- Coorganizador ----------
        modelBuilder.Entity<Coorganizador>(e =>
        {
            e.ToTable("Coorganizador", "camp");
            e.HasKey(o => o.Codigo);
            e.HasIndex(o => new { o.CampeonatoCodigo, o.UsuarioCodigo }).IsUnique();

            e.HasOne(o => o.Campeonato)
                .WithMany(c => c.Coorganizadores)
                .HasForeignKey(o => o.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(o => o.Usuario)
                .WithMany()
                .HasForeignKey(o => o.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- Campeonato ----------
        modelBuilder.Entity<Campeonato>(e =>
        {
            e.ToTable("Campeonato", "camp");
            e.HasKey(c => c.Codigo);
            e.Property(c => c.Nome).HasMaxLength(150);
            e.Property(c => c.Slug).HasMaxLength(150);
            e.Property(c => c.Cidade).HasMaxLength(100);
            e.Property(c => c.Uf).HasMaxLength(2).IsFixedLength().IsUnicode(false);
            e.Property(c => c.Local).HasMaxLength(150);
            e.Property(c => c.Latitude).HasPrecision(9, 6);
            e.Property(c => c.Longitude).HasPrecision(9, 6);
            e.Property(c => c.ConviteArbitro).HasMaxLength(32).IsUnicode(false);
            e.Property(c => c.ConviteOrganizador).HasMaxLength(32).IsUnicode(false);
            e.HasIndex(c => c.Slug).IsUnique();

            e.HasOne(c => c.Organizador)
                .WithMany(o => o.Campeonatos)
                .HasForeignKey(c => c.OrganizadorCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(c => c.Arena)
                .WithMany()
                .HasForeignKey(c => c.ArenaCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- Jogador ----------
        modelBuilder.Entity<Jogador>(e =>
        {
            e.ToTable("Inscricao", "camp");   // tabela era "Jogador"
            e.HasKey(j => j.Codigo);
            e.Property(j => j.Nome).HasMaxLength(150);
            e.Property(j => j.Cpf).HasMaxLength(11).IsFixedLength().IsUnicode(false);
            e.Property(j => j.Telefone).HasMaxLength(20).IsUnicode(false);
            e.HasIndex(j => new { j.CampeonatoCodigo, j.Cpf }).IsUnique();

            e.HasOne(j => j.Campeonato)
                .WithMany(c => c.Jogadores)
                .HasForeignKey(j => j.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(j => j.Usuario)
                .WithMany(u => u.Inscricoes)
                .HasForeignKey(j => j.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- Chave ----------
        modelBuilder.Entity<Chave>(e =>
        {
            e.ToTable("Chave", "camp");
            e.HasKey(c => c.Codigo);
            e.Property(c => c.Nome).HasMaxLength(50);

            e.HasOne(c => c.Campeonato)
                .WithMany(c => c.Chaves)
                .HasForeignKey(c => c.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Dupla ----------
        modelBuilder.Entity<Dupla>(e =>
        {
            // Avisa o EF que a tabela tem gatilho (TR_Dupla_JogadorUnico: jogador em uma dupla só).
            // Sem isso o EF grava com OUTPUT e o SQL Server recusa em tabela com gatilho.
            e.ToTable("Dupla", "camp", t => t.HasTrigger("TR_Dupla_JogadorUnico"));
            e.HasKey(d => d.Codigo);

            e.HasOne(d => d.Campeonato)
                .WithMany(c => c.Duplas)
                .HasForeignKey(d => d.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(d => d.Jogador1)
                .WithMany()
                .HasForeignKey(d => d.Jogador1Codigo)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasOne(d => d.Jogador2)
                .WithMany()
                .HasForeignKey(d => d.Jogador2Codigo)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasOne(d => d.Chave)
                .WithMany(c => c.Duplas)
                .HasForeignKey(d => d.ChaveCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- Fase ----------
        modelBuilder.Entity<Fase>(e =>
        {
            e.ToTable("Fase", "camp");
            e.HasKey(f => f.Codigo);
            e.Property(f => f.Nome).HasMaxLength(50);
            e.Property(f => f.Chaveamento).IsUnicode(false);   // varchar(max): cabe qualquer tamanho de mata-mata

            e.HasOne(f => f.Campeonato)
                .WithMany(c => c.Fases)
                .HasForeignKey(f => f.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Quadra ----------
        modelBuilder.Entity<Quadra>(e =>
        {
            e.ToTable("Quadra", "camp");
            e.HasKey(q => q.Codigo);
            e.Property(q => q.Nome).HasMaxLength(50);

            e.HasOne(q => q.Campeonato)
                .WithMany(c => c.Quadras)
                .HasForeignKey(q => q.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Partida ----------
        modelBuilder.Entity<Partida>(e =>
        {
            e.ToTable("Partida");
            e.HasKey(p => p.Codigo);

            e.HasOne(p => p.Fase)
                .WithMany(f => f.Partidas)
                .HasForeignKey(p => p.FaseCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(p => p.Chave)
                .WithMany(c => c.Partidas)
                .HasForeignKey(p => p.ChaveCodigo)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasOne(p => p.Quadra)
                .WithMany(q => q.Partidas)
                .HasForeignKey(p => p.QuadraCodigo)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasOne(p => p.DuplaA)
                .WithMany()
                .HasForeignKey(p => p.DuplaACodigo)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasOne(p => p.DuplaB)
                .WithMany()
                .HasForeignKey(p => p.DuplaBCodigo)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasOne(p => p.DuplaVencedora)
                .WithMany()
                .HasForeignKey(p => p.DuplaVencedoraCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        // ---------- SetPartida ----------
        modelBuilder.Entity<SetPartida>(e =>
        {
            e.ToTable("SetPartida");
            e.HasKey(s => s.Codigo);

            e.HasOne(s => s.Partida)
                .WithMany(p => p.Sets)
                .HasForeignKey(s => s.PartidaCodigo)
                .OnDelete(DeleteBehavior.Cascade);
        });

        ConfigurarArenas(modelBuilder);
    }

    // ---------- Arenas (schema "arena", script Banco/AdicionarArenas.sql) ----------
    private static void ConfigurarArenas(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Arena>(e =>
        {
            e.ToTable("Arena", "arena");
            e.HasKey(a => a.Codigo);
            e.Property(a => a.Nome).HasMaxLength(80);
            e.Property(a => a.NomeChave).HasMaxLength(80).IsUnicode(false);
            e.Property(a => a.Slug).HasMaxLength(40).IsUnicode(false);
            e.Property(a => a.Bio).HasMaxLength(300);
            e.Property(a => a.Uf).HasMaxLength(2).IsFixedLength().IsUnicode(false);
            e.Property(a => a.Cidade).HasMaxLength(100);
            e.Property(a => a.Endereco).HasMaxLength(150);
            e.Property(a => a.Latitude).HasPrecision(9, 6);
            e.Property(a => a.Longitude).HasPrecision(9, 6);
            e.Property(a => a.Horario).HasMaxLength(30);
            e.Property(a => a.WhatsApp).HasMaxLength(11).IsUnicode(false);
            e.Property(a => a.Instagram).HasMaxLength(30).IsUnicode(false);
            e.Property(a => a.Foto).HasMaxLength(60).IsUnicode(false);
            e.Property(a => a.Capa).HasMaxLength(60).IsUnicode(false);
            e.HasIndex(a => a.Slug).IsUnique();
            e.HasIndex(a => new { a.Uf, a.Cidade, a.NomeChave }).IsUnique();

            e.HasOne(a => a.Dono)
                .WithMany()
                .HasForeignKey(a => a.DonoCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ArenaSeguidor>(e =>
        {
            e.ToTable("Seguidor", "arena");
            e.HasKey(s => new { s.ArenaCodigo, s.UsuarioCodigo });

            e.HasOne(s => s.Arena)
                .WithMany(a => a.Seguidores)
                .HasForeignKey(s => s.ArenaCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(s => s.Usuario)
                .WithMany()
                .HasForeignKey(s => s.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ArenaPost>(e =>
        {
            e.ToTable("Post", "arena");
            e.HasKey(p => p.Codigo);
            e.Property(p => p.Texto).HasMaxLength(2200);
            e.Property(p => p.QuemComenta).HasColumnName("Comentarios");
            e.Property(p => p.Latitude).HasPrecision(9, 6);
            e.Property(p => p.Longitude).HasPrecision(9, 6);
            e.Property(p => p.Local).HasMaxLength(80);

            e.HasOne(p => p.Arena)
                .WithMany(a => a.Posts)
                .HasForeignKey(p => p.ArenaCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(p => p.Campeonato)
                .WithMany()
                .HasForeignKey(p => p.CampeonatoCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ArenaFoto>(e =>
        {
            e.ToTable("Foto", "arena");
            e.HasKey(f => f.Codigo);
            e.Property(f => f.Arquivo).HasMaxLength(60).IsUnicode(false);

            e.HasOne(f => f.Post)
                .WithMany(p => p.Fotos)
                .HasForeignKey(f => f.PostCodigo)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ArenaCurtida>(e =>
        {
            e.ToTable("Curtida", "arena");
            e.HasKey(c => new { c.PostCodigo, c.UsuarioCodigo });

            e.HasOne(c => c.Post)
                .WithMany(p => p.Curtidas)
                .HasForeignKey(c => c.PostCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(c => c.Usuario)
                .WithMany()
                .HasForeignKey(c => c.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ArenaComentario>(e =>
        {
            e.ToTable("Comentario", "arena");
            e.HasKey(c => c.Codigo);
            e.Property(c => c.Texto).HasMaxLength(500);

            e.HasOne(c => c.Post)
                .WithMany(p => p.Comentarios)
                .HasForeignKey(c => c.PostCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(c => c.Usuario)
                .WithMany()
                .HasForeignKey(c => c.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ArenaBloqueio>(e =>
        {
            e.ToTable("Bloqueio", "arena");
            e.HasKey(b => new { b.ArenaCodigo, b.UsuarioCodigo });
        });

        modelBuilder.Entity<ArenaDenuncia>(e =>
        {
            e.ToTable("Denuncia", "arena");
            e.HasKey(d => d.Codigo);

            e.HasOne(d => d.Arena)
                .WithMany()
                .HasForeignKey(d => d.ArenaCodigo)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.UsuarioCodigo)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }
}
