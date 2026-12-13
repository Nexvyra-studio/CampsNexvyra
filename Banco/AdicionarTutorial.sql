-- Passo a passo de primeiro uso do organizador
ALTER TABLE Organizador ADD
    TutorialSituacao INT NOT NULL CONSTRAINT DF_Organizador_TutorialSituacao DEFAULT 0,
    TutorialCampeonatoCodigo INT NULL;
GO

ALTER TABLE Organizador ADD
    CONSTRAINT CK_Organizador_TutorialSituacao CHECK (TutorialSituacao IN (0, 1, 2, 3));
GO
