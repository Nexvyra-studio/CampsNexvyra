USE Campeonatos;
GO

/* ---------------------------------------------------------
   ConviteDupla: "Convidante quer fazer dupla com Convidado"
   Cada jogador só tem um convite enviado por vez
   --------------------------------------------------------- */
CREATE TABLE ConviteDupla (
    Codigo           INT IDENTITY(1,1) NOT NULL,
    CampeonatoCodigo INT               NOT NULL,
    ConvidanteCodigo INT               NOT NULL,
    ConvidadoCodigo  INT               NOT NULL,
    DataCriacao      DATETIME2         NOT NULL,

    CONSTRAINT PK_ConviteDupla PRIMARY KEY (Codigo),
    CONSTRAINT UQ_ConviteDupla_Convidante UNIQUE (ConvidanteCodigo),
    CONSTRAINT FK_ConviteDupla_Campeonato FOREIGN KEY (CampeonatoCodigo)
        REFERENCES Campeonato (Codigo) ON DELETE CASCADE,
    CONSTRAINT FK_ConviteDupla_Convidante FOREIGN KEY (ConvidanteCodigo)
        REFERENCES Jogador (Codigo) ON DELETE NO ACTION,
    CONSTRAINT FK_ConviteDupla_Convidado FOREIGN KEY (ConvidadoCodigo)
        REFERENCES Jogador (Codigo) ON DELETE NO ACTION,
    CONSTRAINT CK_ConviteDupla_Diferentes CHECK (ConvidanteCodigo <> ConvidadoCodigo)
);
GO

CREATE INDEX IX_ConviteDupla_ConvidadoCodigo ON ConviteDupla (ConvidadoCodigo);
GO
