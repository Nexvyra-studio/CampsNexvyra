/* =========================================================
   PROTEÇÕES: CONVITES E MATA-MATA
   Rode UMA vez no banco que já existe, ANTES de atualizar o sistema.
   Não apaga nada. Pode rodar de novo sem problema (confere antes de criar).

   - Arbitro.Removido: juiz tirado pelo organizador não entra de novo pelo mesmo link
   - Coorganizador.Situacao: 0 = pediu (esperando o criador aprovar) | 1 = organiza | 2 = tirado/recusado
     Quem já estava na tabela fica como "pediu": o criador aprova na página do campeonato.
   - Índice único do mata-mata: a mesma fase nunca ganha dois jogos na mesma posição
     (ex.: duas finais quando as duas semis acabam no mesmo segundo)
   ========================================================= */

USE Campeonatos;
GO

-- 1. Juiz tirado
IF COL_LENGTH('Arbitro', 'Removido') IS NULL
    ALTER TABLE Arbitro ADD Removido BIT NOT NULL
        CONSTRAINT DF_Arbitro_Removido DEFAULT 0;
GO

-- 2. Situação de quem ajuda a organizar
IF COL_LENGTH('Coorganizador', 'Situacao') IS NULL
    ALTER TABLE Coorganizador ADD Situacao INT NOT NULL
        CONSTRAINT DF_Coorganizador_Situacao DEFAULT 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Coorganizador_Situacao')
    ALTER TABLE Coorganizador ADD CONSTRAINT CK_Coorganizador_Situacao CHECK (Situacao IN (0, 1, 2));
GO

-- 3. Mata-mata sem jogo repetido na mesma posição.
--    Se já existir jogo repetido, NÃO cria o índice e mostra a lista (me mande essa lista).
IF EXISTS (SELECT 1 FROM Partida WHERE ChaveCodigo IS NULL GROUP BY FaseCodigo, Rodada HAVING COUNT(*) > 1)
BEGIN
    SELECT p.FaseCodigo, f.Nome AS Fase, f.CampeonatoCodigo, p.Rodada, COUNT(*) AS Jogos
    FROM Partida p
    JOIN Fase f ON f.Codigo = p.FaseCodigo
    WHERE p.ChaveCodigo IS NULL
    GROUP BY p.FaseCodigo, f.Nome, f.CampeonatoCodigo, p.Rodada
    HAVING COUNT(*) > 1;
    PRINT 'ATENÇÃO: existem jogos repetidos no mata-mata (lista acima). O índice não foi criado.';
END
ELSE IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Partida_MataMata_Posicao')
    CREATE UNIQUE INDEX UX_Partida_MataMata_Posicao ON Partida (FaseCodigo, Rodada) WHERE ChaveCodigo IS NULL;
GO

-- Conferência: as três linhas precisam dizer "ok"
SELECT 'Arbitro.Removido' AS Item, CASE WHEN COL_LENGTH('Arbitro', 'Removido') IS NULL THEN 'FALTA' ELSE 'ok' END AS Situacao
UNION ALL
SELECT 'Coorganizador.Situacao', CASE WHEN COL_LENGTH('Coorganizador', 'Situacao') IS NULL THEN 'FALTA' ELSE 'ok' END
UNION ALL
SELECT 'Índice do mata-mata', CASE WHEN EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Partida_MataMata_Posicao') THEN 'ok' ELSE 'FALTA' END;
GO
