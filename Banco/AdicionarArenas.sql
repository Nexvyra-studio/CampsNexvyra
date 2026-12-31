-- =====================================================================
-- Perfis de arenas: perfil, seguidores, posts com fotos, curtidas,
-- comentários, bloqueios e denúncias. Tudo num schema novo: "arena".
--
-- Só ACRESCENTA: tabelas novas + uma coluna opcional em camp.Campeonato
-- (a arena onde o campeonato acontece). Nada que já existe é alterado.
-- Pode rodar de novo sem problema.
-- Rodar ANTES de atualizar o sistema (Atualizar.cmd).
-- =====================================================================
SET NOCOUNT ON;
USE Campeonatos;
GO

IF SCHEMA_ID(N'arena') IS NULL
    EXEC(N'CREATE SCHEMA arena');
GO

-- ---------- Arena ----------
IF OBJECT_ID(N'arena.Arena', N'U') IS NULL
CREATE TABLE arena.Arena
(
    Codigo       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Arena PRIMARY KEY,
    DonoCodigo   INT            NOT NULL CONSTRAINT FK_Arena_Dono REFERENCES dbo.Usuario (Codigo),
    Nome         NVARCHAR(80)   NOT NULL,
    NomeChave    VARCHAR(80)    NOT NULL,          -- nome sem acento/símbolo: não deixa repetir na mesma cidade
    Slug         VARCHAR(40)    NOT NULL,          -- o @ da arena e o link: /arena/{Slug}
    Bio          NVARCHAR(300)  NULL,
    Uf           CHAR(2)        NOT NULL,
    Cidade       NVARCHAR(100)  NOT NULL,
    Endereco     NVARCHAR(150)  NULL,
    Latitude     DECIMAL(9,6)   NULL,
    Longitude    DECIMAL(9,6)   NULL,
    Tipo         TINYINT        NOT NULL CONSTRAINT DF_Arena_Tipo DEFAULT 1,   -- 1 areia | 2 quadra | 3 as duas
    Quadras      TINYINT        NULL,
    Horario      NVARCHAR(30)   NULL,
    WhatsApp     VARCHAR(11)    NOT NULL,
    Instagram    VARCHAR(30)    NULL,
    Foto         VARCHAR(60)    NULL,
    Capa         VARCHAR(60)    NULL,
    Verificada   BIT            NOT NULL CONSTRAINT DF_Arena_Verificada DEFAULT 0,
    Suspensa     BIT            NOT NULL CONSTRAINT DF_Arena_Suspensa DEFAULT 0,
    DataCriacao  DATETIME2(0)   NOT NULL CONSTRAINT DF_Arena_DataCriacao DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Arena_Slug UNIQUE (Slug),
    CONSTRAINT UQ_Arena_NomeCidade UNIQUE (Uf, Cidade, NomeChave),
    CONSTRAINT CK_Arena_Tipo CHECK (Tipo IN (1, 2, 3))
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Arena_Dono' AND object_id = OBJECT_ID(N'arena.Arena'))
    CREATE INDEX IX_Arena_Dono ON arena.Arena (DonoCodigo);
GO

-- ---------- Seguidor ----------
IF OBJECT_ID(N'arena.Seguidor', N'U') IS NULL
CREATE TABLE arena.Seguidor
(
    ArenaCodigo   INT          NOT NULL CONSTRAINT FK_Seguidor_Arena REFERENCES arena.Arena (Codigo) ON DELETE CASCADE,
    UsuarioCodigo INT          NOT NULL CONSTRAINT FK_Seguidor_Usuario REFERENCES dbo.Usuario (Codigo),
    Data          DATETIME2(0) NOT NULL CONSTRAINT DF_Seguidor_Data DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_Seguidor PRIMARY KEY (ArenaCodigo, UsuarioCodigo)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Seguidor_Usuario' AND object_id = OBJECT_ID(N'arena.Seguidor'))
    CREATE INDEX IX_Seguidor_Usuario ON arena.Seguidor (UsuarioCodigo);
GO

-- ---------- Post ----------
IF OBJECT_ID(N'arena.Post', N'U') IS NULL
CREATE TABLE arena.Post
(
    Codigo            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Post PRIMARY KEY,
    ArenaCodigo       INT            NOT NULL CONSTRAINT FK_Post_Arena REFERENCES arena.Arena (Codigo) ON DELETE CASCADE,
    Texto             NVARCHAR(2200) NULL,
    CampeonatoCodigo  INT            NULL CONSTRAINT FK_Post_Campeonato REFERENCES camp.Campeonato (Codigo),
    Comentarios       TINYINT        NOT NULL CONSTRAINT DF_Post_Comentarios DEFAULT 0,   -- 0 todos | 1 seguidores | 2 ninguém
    Data              DATETIME2(0)   NOT NULL CONSTRAINT DF_Post_Data DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Post_Comentarios CHECK (Comentarios IN (0, 1, 2))
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Post_Arena_Data' AND object_id = OBJECT_ID(N'arena.Post'))
    CREATE INDEX IX_Post_Arena_Data ON arena.Post (ArenaCodigo, Data DESC);
GO

-- ---------- Foto (de um post) ----------
IF OBJECT_ID(N'arena.Foto', N'U') IS NULL
CREATE TABLE arena.Foto
(
    Codigo      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Foto PRIMARY KEY,
    PostCodigo  INT          NOT NULL CONSTRAINT FK_Foto_Post REFERENCES arena.Post (Codigo) ON DELETE CASCADE,
    Arquivo     VARCHAR(60)  NOT NULL,
    Ordem       TINYINT      NOT NULL,
    Largura     SMALLINT     NOT NULL,
    Altura      SMALLINT     NOT NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Foto_Post' AND object_id = OBJECT_ID(N'arena.Foto'))
    CREATE INDEX IX_Foto_Post ON arena.Foto (PostCodigo, Ordem);
GO

-- ---------- Curtida ----------
IF OBJECT_ID(N'arena.Curtida', N'U') IS NULL
CREATE TABLE arena.Curtida
(
    PostCodigo    INT          NOT NULL CONSTRAINT FK_Curtida_Post REFERENCES arena.Post (Codigo) ON DELETE CASCADE,
    UsuarioCodigo INT          NOT NULL CONSTRAINT FK_Curtida_Usuario REFERENCES dbo.Usuario (Codigo),
    Data          DATETIME2(0) NOT NULL CONSTRAINT DF_Curtida_Data DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_Curtida PRIMARY KEY (PostCodigo, UsuarioCodigo)
);
GO

-- ---------- Comentario ----------
IF OBJECT_ID(N'arena.Comentario', N'U') IS NULL
CREATE TABLE arena.Comentario
(
    Codigo        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Comentario PRIMARY KEY,
    PostCodigo    INT           NOT NULL CONSTRAINT FK_Comentario_Post REFERENCES arena.Post (Codigo) ON DELETE CASCADE,
    UsuarioCodigo INT           NOT NULL CONSTRAINT FK_Comentario_Usuario REFERENCES dbo.Usuario (Codigo),
    Texto         NVARCHAR(500) NOT NULL,
    Data          DATETIME2(0)  NOT NULL CONSTRAINT DF_Comentario_Data DEFAULT SYSUTCDATETIME()
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Comentario_Post' AND object_id = OBJECT_ID(N'arena.Comentario'))
    CREATE INDEX IX_Comentario_Post ON arena.Comentario (PostCodigo, Data);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Comentario_Usuario' AND object_id = OBJECT_ID(N'arena.Comentario'))
    CREATE INDEX IX_Comentario_Usuario ON arena.Comentario (UsuarioCodigo, Data);
GO

-- ---------- Bloqueio (a arena não deixa a pessoa comentar) ----------
IF OBJECT_ID(N'arena.Bloqueio', N'U') IS NULL
CREATE TABLE arena.Bloqueio
(
    ArenaCodigo   INT          NOT NULL CONSTRAINT FK_Bloqueio_Arena REFERENCES arena.Arena (Codigo) ON DELETE CASCADE,
    UsuarioCodigo INT          NOT NULL CONSTRAINT FK_Bloqueio_Usuario REFERENCES dbo.Usuario (Codigo),
    Data          DATETIME2(0) NOT NULL CONSTRAINT DF_Bloqueio_Data DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_Bloqueio PRIMARY KEY (ArenaCodigo, UsuarioCodigo)
);
GO

-- ---------- Denuncia (vai para o /admin) ----------
-- PostCodigo/ComentarioCodigo sem chave estrangeira de propósito (o SQL Server não aceita
-- dois caminhos de exclusão em cascata); o sistema apaga as denúncias junto com o conteúdo.
IF OBJECT_ID(N'arena.Denuncia', N'U') IS NULL
CREATE TABLE arena.Denuncia
(
    Codigo           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Denuncia PRIMARY KEY,
    ArenaCodigo      INT          NOT NULL CONSTRAINT FK_Denuncia_Arena REFERENCES arena.Arena (Codigo) ON DELETE CASCADE,
    PostCodigo       INT          NULL,
    ComentarioCodigo INT          NULL,
    UsuarioCodigo    INT          NOT NULL CONSTRAINT FK_Denuncia_Usuario REFERENCES dbo.Usuario (Codigo),
    Motivo           TINYINT      NOT NULL,
    Data             DATETIME2(0) NOT NULL CONSTRAINT DF_Denuncia_Data DEFAULT SYSUTCDATETIME(),
    Resolvida        BIT          NOT NULL CONSTRAINT DF_Denuncia_Resolvida DEFAULT 0,
    CONSTRAINT UQ_Denuncia_Uma UNIQUE (UsuarioCodigo, ArenaCodigo, PostCodigo, ComentarioCodigo)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Denuncia_Pendente' AND object_id = OBJECT_ID(N'arena.Denuncia'))
    CREATE INDEX IX_Denuncia_Pendente ON arena.Denuncia (Resolvida, Data);
GO

-- ---------- Campeonato: em qual arena acontece (opcional) ----------
IF COL_LENGTH('camp.Campeonato', 'ArenaCodigo') IS NULL
    ALTER TABLE camp.Campeonato ADD ArenaCodigo INT NULL;
GO
IF OBJECT_ID(N'camp.FK_Campeonato_Arena', N'F') IS NULL
    ALTER TABLE camp.Campeonato ADD CONSTRAINT FK_Campeonato_Arena FOREIGN KEY (ArenaCodigo) REFERENCES arena.Arena (Codigo);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Campeonato_Arena' AND object_id = OBJECT_ID(N'camp.Campeonato'))
    CREATE INDEX IX_Campeonato_Arena ON camp.Campeonato (ArenaCodigo) WHERE ArenaCodigo IS NOT NULL;
GO

-- ---------- Localização real (29/12): onde o post foi feito e o ponto exato da arena ----------
IF COL_LENGTH('arena.Post', 'Latitude') IS NULL
    ALTER TABLE arena.Post ADD Latitude DECIMAL(9,6) NULL;
GO
IF COL_LENGTH('arena.Post', 'Longitude') IS NULL
    ALTER TABLE arena.Post ADD Longitude DECIMAL(9,6) NULL;
GO
IF COL_LENGTH('arena.Post', 'Local') IS NULL
    ALTER TABLE arena.Post ADD Local NVARCHAR(80) NULL;
GO
-- 1 = Latitude/Longitude da arena é o ponto exato (GPS); 0 = centro da cidade
IF COL_LENGTH('arena.Arena', 'LocalExato') IS NULL
    ALTER TABLE arena.Arena ADD LocalExato BIT NOT NULL CONSTRAINT DF_Arena_LocalExato DEFAULT 0;
GO

-- Conferência: todas as linhas têm que dizer "ok"
SELECT Item, CASE WHEN Existe = 1 THEN 'ok' ELSE 'FALTOU' END AS Situacao
FROM (VALUES
    ('schema arena',          CASE WHEN SCHEMA_ID(N'arena') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Arena',           CASE WHEN OBJECT_ID(N'arena.Arena', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Seguidor',        CASE WHEN OBJECT_ID(N'arena.Seguidor', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Post',            CASE WHEN OBJECT_ID(N'arena.Post', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Foto',            CASE WHEN OBJECT_ID(N'arena.Foto', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Curtida',         CASE WHEN OBJECT_ID(N'arena.Curtida', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Comentario',      CASE WHEN OBJECT_ID(N'arena.Comentario', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Bloqueio',        CASE WHEN OBJECT_ID(N'arena.Bloqueio', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('arena.Denuncia',        CASE WHEN OBJECT_ID(N'arena.Denuncia', N'U') IS NOT NULL THEN 1 ELSE 0 END),
    ('Campeonato.ArenaCodigo', CASE WHEN COL_LENGTH('camp.Campeonato', 'ArenaCodigo') IS NOT NULL
                                    AND OBJECT_ID(N'camp.FK_Campeonato_Arena', N'F') IS NOT NULL THEN 1 ELSE 0 END),
    ('Post: localização',     CASE WHEN COL_LENGTH('arena.Post', 'Latitude') IS NOT NULL AND COL_LENGTH('arena.Post', 'Longitude') IS NOT NULL
                                    AND COL_LENGTH('arena.Post', 'Local') IS NOT NULL THEN 1 ELSE 0 END),
    ('Arena: local exato',    CASE WHEN COL_LENGTH('arena.Arena', 'LocalExato') IS NOT NULL THEN 1 ELSE 0 END)
) AS t (Item, Existe);
GO
