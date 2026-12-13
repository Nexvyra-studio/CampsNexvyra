/* =========================================================
   DIVISÕES OURO, PRATA E BRONZE
   Rode UMA vez no banco que já existe, ANTES de atualizar o sistema.
   Só ACRESCENTA colunas: não apaga nem muda nada do que já existe.
   Pode rodar de novo sem problema (confere antes de criar).

   - Campeonato.Divisoes: 1 = só Ouro | 2 = Ouro e Prata | 3 = Ouro, Prata e Bronze
     Todos os campeonatos que já existem ficam com 1 (exatamente como estão hoje).
   - Fase.Divisao: de qual divisão é a fase do mata-mata (0 = Ouro, 1 = Prata, 2 = Bronze).
     Todas as fases que já existem ficam com 0.
   ========================================================= */

USE Campeonatos;
GO

IF COL_LENGTH('Campeonato', 'Divisoes') IS NULL
    ALTER TABLE Campeonato ADD Divisoes INT NOT NULL
        CONSTRAINT DF_Campeonato_Divisoes DEFAULT 1;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Campeonato_Divisoes')
    ALTER TABLE Campeonato ADD CONSTRAINT CK_Campeonato_Divisoes CHECK (Divisoes BETWEEN 1 AND 3);
GO

IF COL_LENGTH('Fase', 'Divisao') IS NULL
    ALTER TABLE Fase ADD Divisao INT NOT NULL
        CONSTRAINT DF_Fase_Divisao DEFAULT 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Fase_Divisao')
    ALTER TABLE Fase ADD CONSTRAINT CK_Fase_Divisao CHECK (Divisao BETWEEN 0 AND 2);
GO

-- Conferência: as duas linhas precisam dizer "ok"
SELECT 'Campeonato.Divisoes' AS Item, CASE WHEN COL_LENGTH('Campeonato', 'Divisoes') IS NULL THEN 'FALTA' ELSE 'ok' END AS Situacao
UNION ALL
SELECT 'Fase.Divisao', CASE WHEN COL_LENGTH('Fase', 'Divisao') IS NULL THEN 'FALTA' ELSE 'ok' END;
GO
