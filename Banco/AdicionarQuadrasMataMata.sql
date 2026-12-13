/* =========================================================
   Quadras no mata-mata: quadra ativa/inativa e pergunta por fase.
   Roda em cima do banco atual, sem apagar dados.
   (O RecriarBanco.sql já tem estas colunas.)
   ========================================================= */

USE Campeonatos;
GO

ALTER TABLE Quadra ADD Ativa BIT NOT NULL CONSTRAINT DF_Quadra_Ativa DEFAULT 1;
GO

ALTER TABLE Fase ADD QuadrasDefinidas BIT NOT NULL CONSTRAINT DF_Fase_QuadrasDefinidas DEFAULT 0;
GO
