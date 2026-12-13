/* =========================================================
   VÁRIOS ORGANIZADORES NO MESMO CAMPEONATO
   Rode UMA vez no banco que já existe, ANTES de atualizar o sistema.
   Não apaga nada. Pode rodar de novo sem problema (confere antes de criar).

   - Campeonato.ConviteOrganizador: código do link de convite para ajudar a organizar
   - Tabela Coorganizador: quem aceitou o convite
   ========================================================= */

USE Campeonatos;
GO

IF COL_LENGTH('Campeonato', 'ConviteOrganizador') IS NULL
    ALTER TABLE Campeonato ADD ConviteOrganizador VARCHAR(32) NULL;
GO

IF OBJECT_ID('Coorganizador', 'U') IS NULL
BEGIN
    CREATE TABLE Coorganizador (
        Codigo           INT IDENTITY(1,1) NOT NULL,
        CampeonatoCodigo INT              NOT NULL,
        UsuarioCodigo    INT              NOT NULL,
        DataAceite       DATETIME2        NOT NULL CONSTRAINT DF_Coorganizador_DataAceite DEFAULT SYSUTCDATETIME(),

        CONSTRAINT PK_Coorganizador PRIMARY KEY (Codigo),
        CONSTRAINT UQ_Coorganizador_Campeonato_Usuario UNIQUE (CampeonatoCodigo, UsuarioCodigo),
        CONSTRAINT FK_Coorganizador_Campeonato FOREIGN KEY (CampeonatoCodigo)
            REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
        CONSTRAINT FK_Coorganizador_Usuario FOREIGN KEY (UsuarioCodigo)
            REFERENCES Usuario (Codigo) ON DELETE NO ACTION
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Coorganizador_UsuarioCodigo')
    CREATE INDEX IX_Coorganizador_UsuarioCodigo ON Coorganizador (UsuarioCodigo);
GO

-- Conferência: as duas linhas precisam aparecer
SELECT 'Campeonato.ConviteOrganizador' AS Item, CASE WHEN COL_LENGTH('Campeonato', 'ConviteOrganizador') IS NULL THEN 'FALTA' ELSE 'ok' END AS Situacao
UNION ALL
SELECT 'Tabela Coorganizador', CASE WHEN OBJECT_ID('Coorganizador', 'U') IS NULL THEN 'FALTA' ELSE 'ok' END;
GO
