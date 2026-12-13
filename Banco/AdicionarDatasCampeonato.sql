/* Data do campeonato e data limite de inscrição */
USE Campeonatos;
GO

ALTER TABLE Campeonato ADD
    DataCampeonato      DATE NULL,
    DataLimiteInscricao DATE NULL;
GO
