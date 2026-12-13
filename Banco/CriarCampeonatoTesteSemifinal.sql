/* =========================================================
   CAMPEONATO DE TESTE: 8 DUPLAS, SEMIFINAL E DISPUTA DE 3º
   - 16 usuários de TESTE (e-mail teste...@gmail.com) inscritos e 8 duplas sorteadas
   - 4 duplas por chave (2 chaves), 2 classificados por chave
   - Pódio completo: 1º, 2º e 3º, com jogo entre os perdedores da semi
   - Fica na etapa "Formação de duplas", pronto para montar as chaves no sistema
   - Sem cidade: NÃO aparece em "Campeonatos por perto" para o público

   SEGURO PARA PRODUÇÃO: só INSERE coisas novas. Não altera nem apaga nada que já existe.
   Usuários reais nunca entram (só contas teste...@gmail.com).
   Se der qualquer erro, desfaz tudo. Pode rodar de novo: cria "Teste Semifinal 2", "3"...
   ========================================================= */

USE Campeonatos;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;   -- qualquer erro desfaz tudo

-- Dono do campeonato: coloque o e-mail da SUA conta (em branco = o dono do campeonato 1)
DECLARE @EmailOrganizador NVARCHAR(256) = N'bielgsa2004@gmail.com';

DECLARE @Hoje DATE = CAST(GETDATE() AS date);
DECLARE @Organizador INT =
    CASE WHEN @EmailOrganizador = N''
         THEN (SELECT OrganizadorCodigo FROM Campeonato WHERE Codigo = 1)
         ELSE (SELECT Codigo FROM Usuario WHERE Email = @EmailOrganizador)
    END;

IF @Organizador IS NULL
BEGIN
    RAISERROR('Não achei o organizador. Preencha @EmailOrganizador com o e-mail da sua conta.', 16, 1);
    RETURN;
END

-- 16 jogadores: só contas de TESTE, sem o organizador
DECLARE @Jogadores TABLE (Posicao INT IDENTITY(1,1) PRIMARY KEY, UsuarioCodigo INT NOT NULL);

INSERT INTO @Jogadores (UsuarioCodigo)
SELECT TOP (16) u.Codigo
FROM Usuario u
WHERE u.Email LIKE N'teste%@gmail.com'
  AND u.Codigo <> @Organizador
ORDER BY u.Codigo;

IF (SELECT COUNT(*) FROM @Jogadores) < 16
BEGIN
    RAISERROR('Precisa de 16 usuários de teste (teste...@gmail.com) e só achei menos. Nada foi criado.', 16, 1);
    RETURN;
END

-- Nome e link livres: teste-semifinal, teste-semifinal-2...
DECLARE @Numero INT = 1;
DECLARE @Slug NVARCHAR(150) = N'teste-semifinal';
WHILE EXISTS (SELECT 1 FROM Campeonato WHERE Slug = @Slug)
BEGIN
    SET @Numero += 1;
    SET @Slug = CONCAT(N'teste-semifinal-', @Numero);
END
DECLARE @Nome NVARCHAR(150) = CASE WHEN @Numero = 1 THEN N'Teste Semifinal' ELSE CONCAT(N'Teste Semifinal ', @Numero) END;

BEGIN TRANSACTION;

-- 1. Campeonato (Status 2 = Formação de duplas; Modalidade 0 = Areia;
--    4 por chave, 2 classificados; pódio 1º/2º/3º com jogo pelo 3º)
INSERT INTO Campeonato (OrganizadorCodigo, Nome, Slug, Modalidade, Status, DuplasPorChave, ClassificadosPorChave,
                        DataCampeonato, DataLimiteInscricao, LugaresPremiados, DisputaTerceiro)
VALUES (@Organizador, @Nome, @Slug, 0, 2, 4, 2, @Hoje, @Hoje, 3, 1);

DECLARE @Campeonato INT = SCOPE_IDENTITY();

-- 2. Inscrições dos 16
INSERT INTO Jogador (CampeonatoCodigo, Nome, Idade, Cpf, Telefone, UsuarioCodigo)
SELECT
    @Campeonato,
    u.Nome,
    ISNULL(DATEDIFF(YEAR, u.DataNascimento, @Hoje)
        - CASE WHEN DATEADD(YEAR, DATEDIFF(YEAR, u.DataNascimento, @Hoje), u.DataNascimento) > @Hoje THEN 1 ELSE 0 END, 20),
    u.Cpf,
    u.Telefone,
    u.Codigo
FROM @Jogadores j
JOIN Usuario u ON u.Codigo = j.UsuarioCodigo;

-- 3. 8 duplas sorteadas (embaralha uma vez e junta 1º com 2º, 3º com 4º...)
DECLARE @Ordem TABLE (Posicao INT IDENTITY(1,1) PRIMARY KEY, JogadorCodigo INT NOT NULL);

INSERT INTO @Ordem (JogadorCodigo)
SELECT Codigo FROM Jogador WHERE CampeonatoCodigo = @Campeonato ORDER BY NEWID();

INSERT INTO Dupla (CampeonatoCodigo, Jogador1Codigo, Jogador2Codigo)
SELECT @Campeonato, a.JogadorCodigo, b.JogadorCodigo
FROM @Ordem a
JOIN @Ordem b ON b.Posicao = a.Posicao + 1
WHERE a.Posicao % 2 = 1;

COMMIT TRANSACTION;

-- 4. Conferência (precisa dar 16 inscritos, 8 duplas, 0 sem dupla)
SELECT
    c.Codigo  AS CodigoCampeonato,
    c.Nome    AS Campeonato,
    c.Slug    AS Link,
    u.Nome    AS Organizador,
    (SELECT COUNT(*) FROM Jogador WHERE CampeonatoCodigo = c.Codigo) AS Inscritos,
    (SELECT COUNT(*) FROM Dupla   WHERE CampeonatoCodigo = c.Codigo) AS Duplas,
    (SELECT COUNT(*) FROM Jogador j
      WHERE j.CampeonatoCodigo = c.Codigo
        AND NOT EXISTS (SELECT 1 FROM Dupla d WHERE d.Jogador1Codigo = j.Codigo OR d.Jogador2Codigo = j.Codigo)) AS SemDupla
FROM Campeonato c
JOIN Usuario u ON u.Codigo = c.OrganizadorCodigo
WHERE c.Codigo = @Campeonato;

SELECT d.Codigo AS Dupla, j1.Nome AS Jogador1, j2.Nome AS Jogador2
FROM Dupla d
JOIN Jogador j1 ON j1.Codigo = d.Jogador1Codigo
JOIN Jogador j2 ON j2.Codigo = d.Jogador2Codigo
WHERE d.CampeonatoCodigo = @Campeonato
ORDER BY d.Codigo;
GO
