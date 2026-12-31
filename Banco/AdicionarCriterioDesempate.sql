-- =====================================================================
-- Regra de desempate da classificação dos grupos, guardada em cada campeonato.
--   0 = regra antiga: vitórias > saldo de sets > saldo de pontos > confronto direto
--   1 = regra nova:   vitórias > saldo de pontos entre as empatadas > saldo no grupo > sorteio
--
-- Só ACRESCENTA uma coluna. Os campeonatos que já têm jogos ficam com a regra antiga
-- (continuam exatamente como foram jogados); os que ainda não têm jogos e os novos usam a nova.
-- Pode rodar de novo sem problema.
-- Rodar ANTES de atualizar o sistema (Atualizar.cmd).
-- =====================================================================
SET NOCOUNT ON;
USE Campeonatos;
GO

IF COL_LENGTH('camp.Campeonato', 'CriterioDesempate') IS NULL
    ALTER TABLE camp.Campeonato ADD CriterioDesempate INT NOT NULL
        CONSTRAINT DF_Campeonato_CriterioDesempate DEFAULT 0 WITH VALUES;   -- os que já existem: regra antiga
GO

-- Daqui para frente o padrão é a regra nova
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_Campeonato_CriterioDesempate' AND definition = N'((0))')
BEGIN
    ALTER TABLE camp.Campeonato DROP CONSTRAINT DF_Campeonato_CriterioDesempate;
    ALTER TABLE camp.Campeonato ADD CONSTRAINT DF_Campeonato_CriterioDesempate DEFAULT 1 FOR CriterioDesempate;
END
GO

IF OBJECT_ID(N'camp.CK_Campeonato_CriterioDesempate', N'C') IS NULL
    ALTER TABLE camp.Campeonato ADD CONSTRAINT CK_Campeonato_CriterioDesempate CHECK (CriterioDesempate IN (0, 1));
GO

-- Campeonatos que ainda não têm nenhum jogo gerado já usam a regra nova
UPDATE c SET CriterioDesempate = 1
FROM camp.Campeonato c
WHERE c.CriterioDesempate = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.Partida p JOIN camp.Fase f ON f.Codigo = p.FaseCodigo WHERE f.CampeonatoCodigo = c.Codigo);
GO

-- Conferência: a 1ª linha tem que dizer "ok"; a 2ª mostra quantos ficaram com cada regra
SELECT CASE WHEN COL_LENGTH('camp.Campeonato', 'CriterioDesempate') IS NOT NULL
             AND OBJECT_ID(N'camp.CK_Campeonato_CriterioDesempate', N'C') IS NOT NULL
            THEN 'ok' ELSE 'FALTOU' END AS CriterioDesempate;

SELECT CASE CriterioDesempate WHEN 0 THEN 'regra antiga (já jogados)' ELSE 'regra nova' END AS Regra,
       COUNT(*) AS Campeonatos
FROM camp.Campeonato
GROUP BY CriterioDesempate;
