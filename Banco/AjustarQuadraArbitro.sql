/* Código do árbitro fica visível para o professor (6 números) */
USE Campeonatos;
GO

EXEC sp_rename 'Quadra.SenhaArbitroHash', 'SenhaArbitro', 'COLUMN';
GO

ALTER TABLE Quadra ALTER COLUMN SenhaArbitro VARCHAR(10) NOT NULL;
GO

ALTER TABLE Quadra ADD CONSTRAINT UQ_Quadra_Campeonato_Senha UNIQUE (CampeonatoCodigo, SenhaArbitro);
GO
