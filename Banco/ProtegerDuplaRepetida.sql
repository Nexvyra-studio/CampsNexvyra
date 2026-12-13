/* =========================================================
   Coloca a proteção contra jogador em duas duplas no banco ATUAL
   (o RecriarBanco.sql já cria este gatilho).
   Antes: corrija as duplas repetidas (o gatilho não confere o que já está gravado).
   ========================================================= */

USE Campeonatos;
GO

/* ---------------------------------------------------------
   Proteção: um jogador só pode estar em UMA dupla.
   As regras UNIQUE de Jogador1Codigo e Jogador2Codigo valem cada uma na sua coluna,
   então sozinhas não impedem o mesmo jogador de ser Jogador1 numa dupla e Jogador2 em outra
   (ex.: duas escolhas ao mesmo tempo, ou um script). Este gatilho barra isso em qualquer caso:
   a gravação inteira é desfeita e o sistema recebe um erro.
   --------------------------------------------------------- */
CREATE OR ALTER TRIGGER TR_Dupla_JogadorUnico
ON Dupla
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM (
            SELECT Jogador1Codigo AS JogadorCodigo FROM inserted
            UNION ALL
            SELECT Jogador2Codigo FROM inserted
        ) novos
        CROSS APPLY (
            SELECT COUNT(*) AS Quantas
            FROM Dupla d
            WHERE d.Jogador1Codigo = novos.JogadorCodigo
               OR d.Jogador2Codigo = novos.JogadorCodigo
        ) c
        WHERE c.Quantas > 1
    )
    BEGIN
        THROW 50001, 'Jogador já está em outra dupla.', 1;
    END
END;
GO

/* Conferir se sobrou alguém em mais de uma dupla (deve voltar vazio) */
SELECT j.CampeonatoCodigo, j.Nome, COUNT(*) AS QtdDuplas
FROM Jogador j
JOIN Dupla d ON d.Jogador1Codigo = j.Codigo OR d.Jogador2Codigo = j.Codigo
GROUP BY j.CampeonatoCodigo, j.Nome
HAVING COUNT(*) > 1;
