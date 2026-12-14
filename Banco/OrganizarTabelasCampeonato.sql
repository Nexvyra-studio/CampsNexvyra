-- =====================================================================
-- Organiza as tabelas do campeonato na pasta (schema) "camp".
-- NÃO apaga nada: cada tabela muda de pasta com todos os dados dentro.
--
--   dbo.Campeonato     -> camp.Campeonato
--   dbo.Jogador        -> camp.Inscricao     (novo nome)
--   dbo.Chave          -> camp.Chave
--   dbo.Dupla          -> camp.Dupla
--   dbo.Fase           -> camp.Fase
--   dbo.Quadra         -> camp.Quadra
--   dbo.Arbitro        -> camp.Arbitro
--   dbo.Coorganizador  -> camp.Coorganizador
--
-- Os nomes antigos continuam existindo como ATALHO (sinônimo): dbo.Dupla aponta
-- para camp.Dupla. Assim os scripts antigos e a versão anterior do sistema
-- continuam funcionando se precisar voltar.
--
-- Tudo numa transação: se der qualquer erro, nada muda.
-- Pode rodar de novo sem problema (o que já foi feito é pulado).
--
-- ANTES: crie um backup (Administração > Criar backup agora).
-- DEPOIS: Servidor\Atualizar.cmd (o sistema novo já usa camp.*) e Ctrl+F5.
--
-- Os scripts antigos Adicionar*.sql / Proteger*.sql / SalvarChaveamento.sql
-- precisam ter rodado ANTES (este script confere). Depois disto eles não rodam
-- mais, e nem precisam, porque já estão aplicados.
-- =====================================================================
SET NOCOUNT ON;
USE Campeonatos;
GO

-- Trava: só segue se os scripts anteriores já rodaram
IF OBJECT_ID('dbo.Campeonato', 'U') IS NOT NULL
   AND (   COL_LENGTH('dbo.Campeonato', 'Divisoes') IS NULL       -- AdicionarDivisoes.sql
        OR COL_LENGTH('dbo.Fase', 'Divisao') IS NULL             -- AdicionarDivisoes.sql
        OR COL_LENGTH('dbo.Fase', 'Chaveamento') IS NULL         -- SalvarChaveamento.sql
        OR OBJECT_ID('dbo.Coorganizador', 'U') IS NULL)          -- AdicionarCoorganizador.sql
BEGIN
    RAISERROR('PAREI: rode antes Banco\AdicionarDivisoes.sql (e os outros que faltarem). Nada foi alterado.', 16, 1);
    SET NOEXEC ON;
END
GO

-- Quantas linhas cada tabela tem ANTES (para conferir no fim)
IF OBJECT_ID('tempdb..#antes') IS NOT NULL DROP TABLE #antes;
CREATE TABLE #antes (Tabela SYSNAME, Linhas BIGINT);
INSERT #antes
SELECT t.name, SUM(p.rows)
FROM sys.tables t
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE SCHEMA_NAME(t.schema_id) IN ('dbo', 'camp')
  AND t.name IN ('Campeonato', 'Jogador', 'Inscricao', 'Chave', 'Dupla', 'Fase', 'Quadra', 'Arbitro', 'Coorganizador')
GROUP BY t.name;
GO

IF SCHEMA_ID('camp') IS NULL
    EXEC ('CREATE SCHEMA camp AUTHORIZATION dbo');
GO

SET XACT_ABORT ON;
BEGIN TRY
BEGIN TRANSACTION;

DECLARE @mover TABLE (Ordem INT, Antigo SYSNAME, Novo SYSNAME);
INSERT @mover VALUES
    (1, 'Campeonato',    'Campeonato'),
    (2, 'Jogador',       'Inscricao'),      -- muda o nome: é a inscrição de um usuário no campeonato
    (3, 'Chave',         'Chave'),
    (4, 'Dupla',         'Dupla'),          -- o gatilho TR_Dupla_JogadorUnico vai junto
    (5, 'Fase',          'Fase'),
    (6, 'Quadra',        'Quadra'),
    (7, 'Arbitro',       'Arbitro'),        -- depois vira camp.Equipe (outra etapa)
    (8, 'Coorganizador', 'Coorganizador');  -- depois vira camp.Equipe (outra etapa)

DECLARE @antigo SYSNAME, @novo SYSNAME, @sql NVARCHAR(MAX), @msg NVARCHAR(400);
DECLARE tabelas CURSOR LOCAL FAST_FORWARD FOR SELECT Antigo, Novo FROM @mover ORDER BY Ordem;
OPEN tabelas;
FETCH NEXT FROM tabelas INTO @antigo, @novo;
WHILE @@FETCH_STATUS = 0
BEGIN
    -- Ainda está em dbo: muda de pasta (com dados, índices, ligações e gatilhos) e, se for o caso, de nome
    IF OBJECT_ID(N'dbo.' + QUOTENAME(@antigo), N'U') IS NOT NULL
    BEGIN
        IF OBJECT_ID(N'camp.' + QUOTENAME(@novo)) IS NOT NULL
        BEGIN
            SET @msg = N'Já existe camp.' + @novo + N' e também dbo.' + @antigo + N'. Nada foi alterado.';
            RAISERROR(@msg, 16, 1);
        END

        SET @sql = N'ALTER SCHEMA camp TRANSFER dbo.' + QUOTENAME(@antigo) + N';';
        EXEC (@sql);

        IF @novo <> @antigo
        BEGIN
            SET @sql = N'camp.' + QUOTENAME(@antigo);
            EXEC sp_rename @sql, @novo, 'OBJECT';
        END

        PRINT N'dbo.' + @antigo + N'  ->  camp.' + @novo;
    END

    -- Atalho com o nome antigo: scripts antigos e a versão anterior do sistema continuam funcionando
    IF OBJECT_ID(N'dbo.' + QUOTENAME(@antigo)) IS NULL
    BEGIN
        SET @sql = N'CREATE SYNONYM dbo.' + QUOTENAME(@antigo) + N' FOR camp.' + QUOTENAME(@novo) + N';';
        EXEC (@sql);
    END

    FETCH NEXT FROM tabelas INTO @antigo, @novo;
END
CLOSE tabelas;
DEALLOCATE tabelas;

COMMIT TRANSACTION;
PRINT 'Pronto: tabelas do campeonato organizadas em camp.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    PRINT 'ERRO: nada foi alterado.';
    THROW;
END CATCH;
GO

-- =====================================================================
-- Conferência: todas as linhas têm que dizer "ok"
-- =====================================================================
SELECT n.Antigo + ' -> camp.' + n.Novo AS Tabela,
       CASE WHEN OBJECT_ID('camp.' + QUOTENAME(n.Novo), 'U') IS NOT NULL THEN 'ok' ELSE 'FALTOU' END AS NaPastaCamp,
       CASE WHEN OBJECT_ID('dbo.' + QUOTENAME(n.Antigo), 'SN') IS NOT NULL THEN 'ok' ELSE 'FALTOU' END AS AtalhoAntigo,
       a.Linhas AS LinhasAntes,
       d.Linhas AS LinhasAgora,
       CASE WHEN ISNULL(a.Linhas, -1) = ISNULL(d.Linhas, -2) THEN 'ok' ELSE 'CONFERIR' END AS Dados
FROM (VALUES ('Campeonato', 'Campeonato'), ('Jogador', 'Inscricao'), ('Chave', 'Chave'), ('Dupla', 'Dupla'),
             ('Fase', 'Fase'), ('Quadra', 'Quadra'), ('Arbitro', 'Arbitro'), ('Coorganizador', 'Coorganizador')) n(Antigo, Novo)
LEFT JOIN #antes a ON a.Tabela IN (n.Antigo, n.Novo)
OUTER APPLY (SELECT SUM(p.rows) AS Linhas FROM sys.partitions p
             WHERE p.object_id = OBJECT_ID('camp.' + QUOTENAME(n.Novo)) AND p.index_id IN (0, 1)) d;

SELECT CASE WHEN OBJECT_SCHEMA_NAME(OBJECT_ID('camp.TR_Dupla_JogadorUnico')) = 'camp'
            THEN 'ok' ELSE 'FALTOU' END AS GatilhoDuplaRepetida;

DROP TABLE #antes;
GO
SET NOEXEC OFF;
