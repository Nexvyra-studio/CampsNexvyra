/* =========================================================
   CAMPEONATO PARA TESTE DE CARGA
   Cria um campeonato novo, inscreve todos os usuários de teste e já forma
   as duplas (sorteadas). Fica pronto na etapa "Formação de duplas".

   Depois de rodar, no sistema:
     1. Abra o campeonato "Teste de Carga" e clique em "Montar chaves e jogos".
     2. Em "Quadras e juízes", defina 3 quadras.
     3. NÃO jogue nada: o teste de carga com --juizes joga por você.

   Pode rodar de novo quando quiser outro campeonato zerado:
   ele cria "teste-de-carga-2", "teste-de-carga-3"... sem mexer nos anteriores.
   O AABB e os outros campeonatos não são tocados.
   ========================================================= */

USE Campeonatos;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;   -- se der qualquer erro, desfaz tudo

DECLARE @Hoje DATE = CAST(GETDATE() AS date);

-- Dono: o mesmo organizador do campeonato 1 (a sua conta), para aparecer em "Que organizo"
DECLARE @Organizador INT = (SELECT OrganizadorCodigo FROM Campeonato WHERE Codigo = 1);
IF @Organizador IS NULL
BEGIN
    RAISERROR('Não achei o campeonato 1 para descobrir o organizador. Coloque o código da sua conta em @Organizador.', 16, 1);
    RETURN;
END

-- Slug livre: teste-de-carga, teste-de-carga-2, teste-de-carga-3...
DECLARE @Numero INT = 1;
DECLARE @Slug NVARCHAR(150) = N'teste-de-carga';
WHILE EXISTS (SELECT 1 FROM Campeonato WHERE Slug = @Slug)
BEGIN
    SET @Numero += 1;
    SET @Slug = CONCAT(N'teste-de-carga-', @Numero);
END
DECLARE @Nome NVARCHAR(150) = CASE WHEN @Numero = 1 THEN N'Teste de Carga' ELSE CONCAT(N'Teste de Carga ', @Numero) END;

BEGIN TRANSACTION;

-- 1. Campeonato (Status 2 = Formação de duplas; Modalidade 0 = Areia;
--    pódio completo com jogo pelo 3º lugar: LugaresPremiados 3, DisputaTerceiro 1)
INSERT INTO Campeonato (OrganizadorCodigo, Nome, Slug, Modalidade, Status, DuplasPorChave, ClassificadosPorChave,
                        DataCampeonato, DataLimiteInscricao, LugaresPremiados, DisputaTerceiro)
VALUES (@Organizador, @Nome, @Slug, 0, 2, 4, 2, @Hoje, @Hoje, 3, 1);

DECLARE @Campeonato INT = SCOPE_IDENTITY();

-- 2. Inscrições: todos os usuários, menos o organizador
INSERT INTO Jogador (CampeonatoCodigo, Nome, Idade, Cpf, Telefone, UsuarioCodigo)
SELECT
    @Campeonato,
    u.Nome,
    DATEDIFF(YEAR, u.DataNascimento, @Hoje)
        - CASE WHEN DATEADD(YEAR, DATEDIFF(YEAR, u.DataNascimento, @Hoje), u.DataNascimento) > @Hoje THEN 1 ELSE 0 END,
    u.Cpf,
    u.Telefone,
    u.Codigo
FROM Usuario u
WHERE u.Codigo <> @Organizador;

-- Número ímpar? Tira o último inscrito para ninguém ficar sem dupla
IF (SELECT COUNT(*) FROM Jogador WHERE CampeonatoCodigo = @Campeonato) % 2 = 1
    DELETE FROM Jogador
    WHERE Codigo = (SELECT MAX(Codigo) FROM Jogador WHERE CampeonatoCodigo = @Campeonato);

-- 3. Duplas sorteadas (embaralha UMA vez numa tabela, depois junta 1º com 2º, 3º com 4º...)
DECLARE @Ordem TABLE (Posicao INT IDENTITY(1,1) PRIMARY KEY, JogadorCodigo INT NOT NULL);

INSERT INTO @Ordem (JogadorCodigo)
SELECT Codigo FROM Jogador WHERE CampeonatoCodigo = @Campeonato ORDER BY NEWID();

INSERT INTO Dupla (CampeonatoCodigo, Jogador1Codigo, Jogador2Codigo)
SELECT @Campeonato, a.JogadorCodigo, b.JogadorCodigo
FROM @Ordem a
JOIN @Ordem b ON b.Posicao = a.Posicao + 1
WHERE a.Posicao % 2 = 1;

COMMIT TRANSACTION;

-- 4. Conferência
SELECT
    c.Codigo        AS CodigoCampeonato,
    c.Nome          AS Campeonato,
    c.Slug          AS SlugParaOTeste,
    (SELECT COUNT(*) FROM Jogador WHERE CampeonatoCodigo = c.Codigo) AS Inscritos,
    (SELECT COUNT(*) FROM Dupla   WHERE CampeonatoCodigo = c.Codigo) AS Duplas,
    (SELECT COUNT(*) FROM Jogador j
      WHERE j.CampeonatoCodigo = c.Codigo
        AND NOT EXISTS (SELECT 1 FROM Dupla d WHERE d.Jogador1Codigo = j.Codigo OR d.Jogador2Codigo = j.Codigo)) AS SemDupla
FROM Campeonato c
WHERE c.Codigo = @Campeonato;

SELECT d.Codigo AS Dupla, j1.Nome AS Jogador1, j2.Nome AS Jogador2
FROM Dupla d
JOIN Jogador j1 ON j1.Codigo = d.Jogador1Codigo
JOIN Jogador j2 ON j2.Codigo = d.Jogador2Codigo
WHERE d.CampeonatoCodigo = @Campeonato
ORDER BY d.Codigo;
GO
