/* =========================================================
   Teste: inscreve todos os usuários num campeonato (pula quem já está inscrito).
   Troque o código do campeonato em @Campeonato.
   ========================================================= */

USE Campeonatos;
GO

DECLARE @Campeonato INT = 1;
DECLARE @Hoje DATE = CAST(GETDATE() AS date);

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
WHERE u.Codigo <> (SELECT OrganizadorCodigo FROM Campeonato WHERE Codigo = @Campeonato)   -- o organizador não se inscreve
  AND NOT EXISTS (SELECT 1 FROM Jogador j WHERE j.CampeonatoCodigo = @Campeonato AND j.Cpf = u.Cpf);
GO
