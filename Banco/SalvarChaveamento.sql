/* =========================================================
   CHAVEAMENTO DO MATA-MATA GUARDADO
   Rode UMA vez no banco que já existe, ANTES de atualizar o sistema.
   Não apaga nada. Pode rodar de novo sem problema (confere antes de criar).

   - Fase.Chaveamento: confrontos da 1ª fase do mata-mata, guardados quando os jogos
     dela são criados. Depois disso o chaveamento nunca muda (nem se o sistema mudar).
     Mata-matas que já começaram continuam como estão.
   ========================================================= */

USE Campeonatos;
GO

IF COL_LENGTH('Fase', 'Chaveamento') IS NULL
    ALTER TABLE Fase ADD Chaveamento VARCHAR(MAX) NULL;
GO

-- Conferência: precisa dizer "ok"
SELECT 'Fase.Chaveamento' AS Item, CASE WHEN COL_LENGTH('Fase', 'Chaveamento') IS NULL THEN 'FALTA' ELSE 'ok' END AS Situacao;
GO
