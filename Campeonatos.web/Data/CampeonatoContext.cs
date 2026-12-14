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
    }
}
