/* =========================================================
   Sistema de Campeonatos - Recriação do banco
   Codigo = número inteiro que começa em 1 e aumenta sozinho
   ATENÇÃO: apaga o banco atual e todos os dados de teste
   ========================================================= */

USE master;
GO

IF DB_ID('Campeonatos') IS NOT NULL
BEGIN
    ALTER DATABASE Campeonatos SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE Campeonatos;
END
GO

CREATE DATABASE Campeonatos;
GO

USE Campeonatos;
GO

/* ---------------------------------------------------------
   Usuario: uma conta só para todo mundo.
   A mesma pessoa pode organizar campeonatos, se inscrever como atleta
   e apitar (quando convidada como juiz).
   PlanoAtivo: 0 = Gratuito | 1 = Avulso | 2 = Mensal (para organizar)
   TutorialSituacao: 0 = Perguntar | 1 = Não mostrar | 2 = Em andamento | 3 = Concluído
   --------------------------------------------------------- */
CREATE TABLE Usuario (
    Codigo                    INT IDENTITY(1,1) NOT NULL,
    Nome                      NVARCHAR(150)    NOT NULL,
    Email                     NVARCHAR(200)    NOT NULL,
    Cpf                       CHAR(11)         NOT NULL,   -- somente números
    Telefone                  VARCHAR(11)      NOT NULL,   -- somente números, com DDD
    DataNascimento            DATE             NOT NULL,
    SenhaHash                 NVARCHAR(500)    NOT NULL,
    DataCadastro              DATETIME2        NOT NULL CONSTRAINT DF_Usuario_DataCadastro DEFAULT SYSUTCDATETIME(),
    PlanoAtivo                INT              NOT NULL CONSTRAINT DF_Usuario_PlanoAtivo DEFAULT 0,
    PlanoValidoAte            DATETIME2        NULL,
    CampeonatoPermitidoCodigo INT              NULL,   -- só no plano Avulso (FK criada no final)
    TutorialSituacao          INT              NOT NULL CONSTRAINT DF_Usuario_TutorialSituacao DEFAULT 0,
    TutorialCampeonatoCodigo  INT              NULL,   -- campeonato usado no passo a passo
    TutorialPasso             INT              NOT NULL CONSTRAINT DF_Usuario_TutorialPasso DEFAULT 0,  -- passo pulado na mão (0 = nenhum)

    CONSTRAINT PK_Usuario PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Usuario_Email UNIQUE (Email),
    CONSTRAINT UQ_Usuario_Cpf UNIQUE (Cpf),
    CONSTRAINT CK_Usuario_Cpf CHECK (LEN(Cpf) = 11 AND Cpf NOT LIKE '%[^0-9]%'),
    CONSTRAINT CK_Usuario_Telefone CHECK (Telefone NOT LIKE '%[^0-9]%'),
    CONSTRAINT CK_Usuario_PlanoAtivo CHECK (PlanoAtivo IN (0, 1, 2)),
    CONSTRAINT CK_Usuario_TutorialSituacao CHECK (TutorialSituacao IN (0, 1, 2, 3))
);
GO

/* ---------------------------------------------------------
   Campeonato
   Modalidade: 0 = Areia | 1 = Quadra
   Status:     0 = Rascunho | 1 = Inscricoes | 2 = FormacaoDuplas
               3 = EmAndamento | 4 = Encerrado
   --------------------------------------------------------- */
CREATE TABLE Campeonato (
    Codigo                INT IDENTITY(1,1) NOT NULL,
    OrganizadorCodigo     INT              NOT NULL,
    Nome                  NVARCHAR(150)    NOT NULL,
    Slug                  NVARCHAR(150)    NOT NULL,
    Modalidade            INT              NOT NULL CONSTRAINT DF_Campeonato_Modalidade DEFAULT 0,
    Status                INT              NOT NULL CONSTRAINT DF_Campeonato_Status DEFAULT 0,
    DuplasPorChave        INT              NOT NULL,
    ClassificadosPorChave INT              NOT NULL,
    DataCampeonato        DATE             NULL,
    DataLimiteInscricao   DATE             NULL,   -- depois dessa data só o professor inscreve
    Cidade                NVARCHAR(100)    NULL,
    Uf                    CHAR(2)          NULL,
    Local                 NVARCHAR(150)    NULL,   -- quadra, clube ou endereço (opcional)
    Latitude              DECIMAL(9,6)     NULL,   -- centro da cidade, para o "perto de mim"
    Longitude             DECIMAL(9,6)     NULL,
    ConviteArbitro        VARCHAR(32)      NULL,   -- código do link de convite de juiz (gerar outro invalida o antigo)
    ConviteOrganizador    VARCHAR(32)      NULL,   -- código do link de convite para ajudar a organizar
    LugaresPremiados      INT              NOT NULL CONSTRAINT DF_Campeonato_LugaresPremiados DEFAULT 1,   -- 1 = só campeão | 2 = 1º e 2º | 3 = 1º, 2º e 3º
    DisputaTerceiro       BIT              NOT NULL CONSTRAINT DF_Campeonato_DisputaTerceiro DEFAULT 1,    -- 3º lugar: 1 = jogo entre os perdedores da semi | 0 = os dois em 3º
    Divisoes              INT              NOT NULL CONSTRAINT DF_Campeonato_Divisoes DEFAULT 1,           -- 1 = só Ouro | 2 = Ouro e Prata | 3 = Ouro, Prata e Bronze
    CriterioDesempate     INT              NOT NULL CONSTRAINT DF_Campeonato_CriterioDesempate DEFAULT 1,  -- 0 = antiga (saldo de sets...) | 1 = saldo entre as empatadas

    CONSTRAINT PK_Campeonato PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Campeonato_Slug UNIQUE (Slug),
    CONSTRAINT FK_Campeonato_Organizador FOREIGN KEY (OrganizadorCodigo)
        REFERENCES Usuario (Codigo) ON DELETE CASCADE,   -- OrganizadorCodigo = usuário dono do campeonato
    CONSTRAINT CK_Campeonato_Modalidade CHECK (Modalidade IN (0, 1)),
    CONSTRAINT CK_Campeonato_Status CHECK (Status BETWEEN 0 AND 4),
    CONSTRAINT CK_Campeonato_Classificados CHECK (ClassificadosPorChave > 0 AND ClassificadosPorChave <= DuplasPorChave),
    CONSTRAINT CK_Campeonato_LugaresPremiados CHECK (LugaresPremiados BETWEEN 1 AND 3),
    CONSTRAINT CK_Campeonato_Divisoes CHECK (Divisoes BETWEEN 1 AND 3),
    CONSTRAINT CK_Campeonato_CriterioDesempate CHECK (CriterioDesempate IN (0, 1))
);
GO

/* ---------------------------------------------------------
   Jogador (participante individual)
   Cpf: somente números, único dentro do mesmo campeonato
   --------------------------------------------------------- */
CREATE TABLE Jogador (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    Nome             NVARCHAR(150)    NOT NULL,
    Idade            INT              NOT NULL,
    Cpf              CHAR(11)         NOT NULL,
    Telefone         VARCHAR(20)      NOT NULL,
    UsuarioCodigo    INT              NULL,   -- conta de quem joga (nulo se o professor inscreveu sem conta)

    CONSTRAINT PK_Jogador PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Jogador_Campeonato_Cpf UNIQUE (CampeonatoCodigo, Cpf),
    CONSTRAINT FK_Jogador_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
    -- NO ACTION: o SQL Server não aceita dois caminhos de cascata (Usuario -> Campeonato -> Jogador e Usuario -> Jogador)
    CONSTRAINT FK_Jogador_Usuario FOREIGN KEY (UsuarioCodigo)
        REFERENCES Usuario (Codigo) ON DELETE NO ACTION,
    CONSTRAINT CK_Jogador_Idade CHECK (Idade > 0)
);
GO

/* ---------------------------------------------------------
   Chave (ex: "Chave A")
   --------------------------------------------------------- */
CREATE TABLE Chave (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    Nome             NVARCHAR(50)     NOT NULL,

    CONSTRAINT PK_Chave PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Chave_Campeonato_Nome UNIQUE (CampeonatoCodigo, Nome),
    CONSTRAINT FK_Chave_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE
);
GO

/* ---------------------------------------------------------
   Dupla
   ChaveCodigo fica nulo até as chaves serem montadas
   --------------------------------------------------------- */
CREATE TABLE Dupla (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    Jogador1Codigo   INT              NOT NULL,
    Jogador2Codigo   INT              NOT NULL,
    ChaveCodigo      INT              NULL,

    CONSTRAINT PK_Dupla PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Dupla_Jogador1 UNIQUE (Jogador1Codigo),   -- um jogador só pode estar em uma dupla
    CONSTRAINT UQ_Dupla_Jogador2 UNIQUE (Jogador2Codigo),
    CONSTRAINT FK_Dupla_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
    CONSTRAINT FK_Dupla_Jogador1 FOREIGN KEY (Jogador1Codigo)
        REFERENCES Jogador (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_Dupla_Jogador2 FOREIGN KEY (Jogador2Codigo)
        REFERENCES Jogador (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_Dupla_Chave FOREIGN KEY (ChaveCodigo)
        REFERENCES Chave (Codigo) ON DELETE NO ACTION,
    CONSTRAINT CK_Dupla_JogadoresDiferentes CHECK (Jogador1Codigo <> Jogador2Codigo)
);
GO

/* ---------------------------------------------------------
   Proteção: um jogador só pode estar em UMA dupla.
   As regras UNIQUE de Jogador1Codigo e Jogador2Codigo valem cada uma na sua coluna,
   então sozinhas não impedem o mesmo jogador de ser Jogador1 numa dupla e Jogador2 em outra
   (ex.: duas escolhas ao mesmo tempo, ou um script). Este gatilho barra isso em qualquer caso:
   a gravação inteira é desfeita e o sistema recebe um erro.
   --------------------------------------------------------- */
CREATE OR ALTER TRIGGER TR_Dupla_JogadorUnico
ON Dupla
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM (
            SELECT Jogador1Codigo AS JogadorCodigo FROM inserted
            UNION ALL
            SELECT Jogador2Codigo FROM inserted
        ) novos
        CROSS APPLY (
            SELECT COUNT(*) AS Quantas
            FROM Dupla d
            WHERE d.Jogador1Codigo = novos.JogadorCodigo
               OR d.Jogador2Codigo = novos.JogadorCodigo
        ) c
        WHERE c.Quantas > 1
    )
    BEGIN
        THROW 50001, 'Jogador já está em outra dupla.', 1;
    END
END;
GO

/* ---------------------------------------------------------
   Fase
   Tipo: 0 = Grupos | 1 = Eliminatoria
   --------------------------------------------------------- */
CREATE TABLE Fase (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    Nome             NVARCHAR(50)     NOT NULL,
    Tipo             INT              NOT NULL,
    PontosPorSet     INT              NOT NULL CONSTRAINT DF_Fase_PontosPorSet DEFAULT 21,
    DiferencaMinima  BIT              NOT NULL CONSTRAINT DF_Fase_DiferencaMinima DEFAULT 1,
    MelhorDe         INT              NOT NULL CONSTRAINT DF_Fase_MelhorDe DEFAULT 1,
    Ordem            INT              NOT NULL,
    QuadrasDefinidas BIT              NOT NULL CONSTRAINT DF_Fase_QuadrasDefinidas DEFAULT 0,   -- já responderam quantas quadras usar nesta fase do mata-mata
    Chaveamento      VARCHAR(MAX)     NULL,   -- 1ª fase do mata-mata: confrontos guardados ao criar os jogos ("12,,7,9")
    Divisao          INT              NOT NULL CONSTRAINT DF_Fase_Divisao DEFAULT 0,   -- mata-mata: 0 = Ouro | 1 = Prata | 2 = Bronze

    CONSTRAINT PK_Fase PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Fase_Campeonato_Ordem UNIQUE (CampeonatoCodigo, Ordem),
    CONSTRAINT FK_Fase_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
    CONSTRAINT CK_Fase_Tipo CHECK (Tipo IN (0, 1, 2)),   -- 0 = grupos | 1 = mata-mata | 2 = disputa de 3º lugar
    CONSTRAINT CK_Fase_PontosPorSet CHECK (PontosPorSet > 0),
    CONSTRAINT CK_Fase_MelhorDe CHECK (MelhorDe IN (1, 3, 5)),
    CONSTRAINT CK_Fase_Divisao CHECK (Divisao BETWEEN 0 AND 2)
);
GO

/* ---------------------------------------------------------
   Quadra
   --------------------------------------------------------- */
CREATE TABLE Quadra (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    Nome             NVARCHAR(50)     NOT NULL,
    Ativa            BIT              NOT NULL CONSTRAINT DF_Quadra_Ativa DEFAULT 1,   -- 0 = deixou de ser usada (ex.: mata-mata com menos quadras)

    CONSTRAINT PK_Quadra PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Quadra_Campeonato_Nome UNIQUE (CampeonatoCodigo, Nome),
    CONSTRAINT FK_Quadra_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE
);
GO

/* ---------------------------------------------------------
   Arbitro: quem aceitou o convite de juiz de um campeonato.
   O juiz entra com a própria conta e apita em qualquer quadra do campeonato.
   --------------------------------------------------------- */
CREATE TABLE Arbitro (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    UsuarioCodigo    INT              NOT NULL,
    DataAceite       DATETIME2        NOT NULL CONSTRAINT DF_Arbitro_DataAceite DEFAULT SYSUTCDATETIME(),
    Removido         BIT              NOT NULL CONSTRAINT DF_Arbitro_Removido DEFAULT 0,   -- 1 = tirado: não entra de novo pelo link

    CONSTRAINT PK_Arbitro PRIMARY KEY (Codigo),
    CONSTRAINT UQ_Arbitro_Campeonato_Usuario UNIQUE (CampeonatoCodigo, UsuarioCodigo),
    CONSTRAINT FK_Arbitro_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
    -- NO ACTION pelo mesmo motivo do Jogador (dois caminhos de cascata a partir de Usuario)
    CONSTRAINT FK_Arbitro_Usuario FOREIGN KEY (UsuarioCodigo)
        REFERENCES Usuario (Codigo) ON DELETE NO ACTION
);
GO

/* ---------------------------------------------------------
   Coorganizador: quem pediu, pelo link de convite, para ajudar a organizar um campeonato.
   Situacao: 0 = pediu (esperando o criador aprovar) | 1 = organiza | 2 = tirado/recusado
   Quem organiza pode fazer tudo no campeonato; só o criador (Campeonato.OrganizadorCodigo)
   convida, aprova, recusa e tira organizadores.
   --------------------------------------------------------- */
CREATE TABLE Coorganizador (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT              NOT NULL,
    UsuarioCodigo    INT              NOT NULL,
    DataAceite       DATETIME2        NOT NULL CONSTRAINT DF_Coorganizador_DataAceite DEFAULT SYSUTCDATETIME(),
    Situacao         INT              NOT NULL CONSTRAINT DF_Coorganizador_Situacao DEFAULT 0,

    CONSTRAINT PK_Coorganizador PRIMARY KEY (Codigo),
    CONSTRAINT CK_Coorganizador_Situacao CHECK (Situacao IN (0, 1, 2)),
    CONSTRAINT UQ_Coorganizador_Campeonato_Usuario UNIQUE (CampeonatoCodigo, UsuarioCodigo),
    CONSTRAINT FK_Coorganizador_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
    -- NO ACTION pelo mesmo motivo do Jogador (dois caminhos de cascata a partir de Usuario)
    CONSTRAINT FK_Coorganizador_Usuario FOREIGN KEY (UsuarioCodigo)
        REFERENCES Usuario (Codigo) ON DELETE NO ACTION
);
GO

/* ---------------------------------------------------------
   Partida
   Status: 0 = Aguardando | 1 = EmAndamento | 2 = Encerrada
   ChaveCodigo nulo no mata-mata
   --------------------------------------------------------- */
CREATE TABLE Partida (
    Codigo               INT IDENTITY(1,1) NOT NULL,
    FaseCodigo           INT              NOT NULL,
    ChaveCodigo          INT              NULL,
    QuadraCodigo         INT              NULL,
    DuplaACodigo         INT              NOT NULL,
    DuplaBCodigo         INT              NOT NULL,
    Status               INT              NOT NULL CONSTRAINT DF_Partida_Status DEFAULT 0,
    DuplaVencedoraCodigo INT              NULL,
    Rodada               INT              NOT NULL,

    CONSTRAINT PK_Partida PRIMARY KEY (Codigo),
    CONSTRAINT FK_Partida_Fase FOREIGN KEY (FaseCodigo)
        REFERENCES Fase (Codigo) ON DELETE CASCADE,
    CONSTRAINT FK_Partida_Chave FOREIGN KEY (ChaveCodigo)
        REFERENCES Chave (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_Partida_Quadra FOREIGN KEY (QuadraCodigo)
        REFERENCES Quadra (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_Partida_DuplaA FOREIGN KEY (DuplaACodigo)
        REFERENCES Dupla (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_Partida_DuplaB FOREIGN KEY (DuplaBCodigo)
        REFERENCES Dupla (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_Partida_DuplaVencedora FOREIGN KEY (DuplaVencedoraCodigo)
        REFERENCES Dupla (Codigo) ON DELETE NO ACTION,
    CONSTRAINT CK_Partida_Status CHECK (Status IN (0, 1, 2)),
    CONSTRAINT CK_Partida_DuplasDiferentes CHECK (DuplaACodigo <> DuplaBCodigo),
    CONSTRAINT CK_Partida_Vencedora CHECK (
        DuplaVencedoraCodigo IS NULL
        OR DuplaVencedoraCodigo = DuplaACodigo
        OR DuplaVencedoraCodigo = DuplaBCodigo
    )
);
GO

/* ---------------------------------------------------------
   SetPartida
   --------------------------------------------------------- */
CREATE TABLE SetPartida (
    Codigo        INT IDENTITY(1,1) NOT NULL,
    PartidaCodigo INT              NOT NULL,
    Numero        INT              NOT NULL,
    PontosDuplaA  INT              NOT NULL CONSTRAINT DF_SetPartida_PontosDuplaA DEFAULT 0,
    PontosDuplaB  INT              NOT NULL CONSTRAINT DF_SetPartida_PontosDuplaB DEFAULT 0,

    CONSTRAINT PK_SetPartida PRIMARY KEY (Codigo),
    CONSTRAINT UQ_SetPartida_Partida_Numero UNIQUE (PartidaCodigo, Numero),
    CONSTRAINT FK_SetPartida_Partida FOREIGN KEY (PartidaCodigo)
        REFERENCES Partida (Codigo) ON DELETE CASCADE,
    CONSTRAINT CK_SetPartida_Numero CHECK (Numero BETWEEN 1 AND 5),
    CONSTRAINT CK_SetPartida_Pontos CHECK (PontosDuplaA >= 0 AND PontosDuplaB >= 0)
);
GO

/* ---------------------------------------------------------
   FK que faltava: Usuario -> Campeonato (plano Avulso)
   Criada no final porque Campeonato ainda não existia
   --------------------------------------------------------- */
ALTER TABLE Usuario
    ADD CONSTRAINT FK_Usuario_CampeonatoPermitido FOREIGN KEY (CampeonatoPermitidoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE NO ACTION;
GO

/* ---------------------------------------------------------
   Índices nas FKs mais consultadas
   --------------------------------------------------------- */
CREATE INDEX IX_Campeonato_OrganizadorCodigo ON Campeonato (OrganizadorCodigo);
CREATE INDEX IX_Campeonato_Status            ON Campeonato (Status);
CREATE INDEX IX_Jogador_UsuarioCodigo        ON Jogador (UsuarioCodigo);
CREATE INDEX IX_Arbitro_UsuarioCodigo        ON Arbitro (UsuarioCodigo);
CREATE INDEX IX_Coorganizador_UsuarioCodigo  ON Coorganizador (UsuarioCodigo);
CREATE INDEX IX_Dupla_CampeonatoCodigo       ON Dupla (CampeonatoCodigo);
CREATE INDEX IX_Dupla_ChaveCodigo            ON Dupla (ChaveCodigo);
CREATE INDEX IX_Partida_FaseCodigo           ON Partida (FaseCodigo);
CREATE INDEX IX_Partida_ChaveCodigo          ON Partida (ChaveCodigo);
CREATE INDEX IX_Partida_QuadraCodigo         ON Partida (QuadraCodigo);
CREATE INDEX IX_Partida_DuplaACodigo         ON Partida (DuplaACodigo);
CREATE INDEX IX_Partida_DuplaBCodigo         ON Partida (DuplaBCodigo);

-- Mata-mata (ChaveCodigo nulo): nunca dois jogos na mesma posição da mesma fase
CREATE UNIQUE INDEX UX_Partida_MataMata_Posicao ON Partida (FaseCodigo, Rodada) WHERE ChaveCodigo IS NULL;
GO

/* ---------------------------------------------------------
   Pastas (schemas): as tabelas do campeonato ficam em "camp"
   (igual ao OrganizarTabelasCampeonato.sql). Os nomes antigos
   continuam como atalho (sinônimo) para os scripts de teste.
   --------------------------------------------------------- */
IF SCHEMA_ID('camp') IS NULL
    EXEC ('CREATE SCHEMA camp AUTHORIZATION dbo');
GO

DECLARE @mover TABLE (Ordem INT, Antigo SYSNAME, Novo SYSNAME);
INSERT @mover VALUES
    (1, 'Campeonato',    'Campeonato'),
    (2, 'Jogador',       'Inscricao'),      -- muda o nome: é a inscrição de um usuário no campeonato
    (3, 'Chave',         'Chave'),
    (4, 'Dupla',         'Dupla'),          -- o gatilho TR_Dupla_JogadorUnico vai junto
    (5, 'Fase',          'Fase'),
    (6, 'Quadra',        'Quadra'),
    (7, 'Arbitro',       'Arbitro'),        -- depois vira camp.Equipe (outra etapa)
    (8, 'Coorganizador', 'Coorganizador');  -- depois vira camp.Equipe (outra etapa)

DECLARE @antigo SYSNAME, @novo SYSNAME, @sql NVARCHAR(MAX), @msg NVARCHAR(400);
DECLARE tabelas CURSOR LOCAL FAST_FORWARD FOR SELECT Antigo, Novo FROM @mover ORDER BY Ordem;
OPEN tabelas;
FETCH NEXT FROM tabelas INTO @antigo, @novo;
WHILE @@FETCH_STATUS = 0
BEGIN
    -- Ainda está em dbo: muda de pasta (com dados, índices, ligações e gatilhos) e, se for o caso, de nome
    IF OBJECT_ID(N'dbo.' + QUOTENAME(@antigo), N'U') IS NOT NULL
    BEGIN
        IF OBJECT_ID(N'camp.' + QUOTENAME(@novo)) IS NOT NULL
        BEGIN
            SET @msg = N'Já existe camp.' + @novo + N' e também dbo.' + @antigo + N'. Nada foi alterado.';
            RAISERROR(@msg, 16, 1);
        END

        SET @sql = N'ALTER SCHEMA camp TRANSFER dbo.' + QUOTENAME(@antigo) + N';';
        EXEC (@sql);

        IF @novo <> @antigo
        BEGIN
            SET @sql = N'camp.' + QUOTENAME(@antigo);
            EXEC sp_rename @sql, @novo, 'OBJECT';
        END

        PRINT N'dbo.' + @antigo + N'  ->  camp.' + @novo;
    END

    -- Atalho com o nome antigo: scripts antigos e a versão anterior do sistema continuam funcionando
    IF OBJECT_ID(N'dbo.' + QUOTENAME(@antigo)) IS NULL
    BEGIN
        SET @sql = N'CREATE SYNONYM dbo.' + QUOTENAME(@antigo) + N' FOR camp.' + QUOTENAME(@novo) + N';';
        EXEC (@sql);
    END

    FETCH NEXT FROM tabelas INTO @antigo, @novo;
END
CLOSE tabelas;
DEALLOCATE tabelas;
GO

-- =====================================================================
-- Perfis de arenas (igual ao Banco/AdicionarArenas.sql)
-- =====================================================================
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

-- =====================================================================
-- Perfil da pessoa (igual ao Banco/AdicionarPerfil.sql)
-- =====================================================================
IF COL_LENGTH('dbo.Usuario', 'Foto') IS NULL
    ALTER TABLE dbo.Usuario ADD Foto VARCHAR(60) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Uf') IS NULL
    ALTER TABLE dbo.Usuario ADD Uf CHAR(2) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Cidade') IS NULL
    ALTER TABLE dbo.Usuario ADD Cidade NVARCHAR(100) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Bio') IS NULL
    ALTER TABLE dbo.Usuario ADD Bio NVARCHAR(150) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Instagram') IS NULL
    ALTER TABLE dbo.Usuario ADD Instagram VARCHAR(30) NULL;
GO
