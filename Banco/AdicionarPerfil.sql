-- =====================================================================
-- Perfil da pessoa: foto, cidade, frase curta (bio) e Instagram na conta.
-- Só ACRESCENTA colunas opcionais em dbo.Usuario. Pode rodar de novo sem problema.
-- Rodar ANTES de atualizar o sistema (Atualizar.cmd).
-- =====================================================================
SET NOCOUNT ON;
USE Campeonatos;
GO

IF COL_LENGTH('dbo.Usuario', 'Foto') IS NULL
    ALTER TABLE dbo.Usuario ADD Foto VARCHAR(60) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Uf') IS NULL
    ALTER TABLE dbo.Usuario ADD Uf CHAR(2) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Cidade') IS NULL
    ALTER TABLE dbo.Usuario ADD Cidade NVARCHAR(100) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Bio') IS NULL
    ALTER TABLE dbo.Usuario ADD Bio NVARCHAR(150) NULL;
GO
IF COL_LENGTH('dbo.Usuario', 'Instagram') IS NULL
    ALTER TABLE dbo.Usuario ADD Instagram VARCHAR(30) NULL;
GO

-- Conferência: todas as linhas têm que dizer "ok"
SELECT Item, CASE WHEN Existe = 1 THEN 'ok' ELSE 'FALTOU' END AS Situacao
FROM (VALUES
    ('Usuario.Foto',      CASE WHEN COL_LENGTH('dbo.Usuario', 'Foto') IS NOT NULL THEN 1 ELSE 0 END),
    ('Usuario.Uf',        CASE WHEN COL_LENGTH('dbo.Usuario', 'Uf') IS NOT NULL THEN 1 ELSE 0 END),
    ('Usuario.Cidade',    CASE WHEN COL_LENGTH('dbo.Usuario', 'Cidade') IS NOT NULL THEN 1 ELSE 0 END),
    ('Usuario.Bio',       CASE WHEN COL_LENGTH('dbo.Usuario', 'Bio') IS NOT NULL THEN 1 ELSE 0 END),
    ('Usuario.Instagram', CASE WHEN COL_LENGTH('dbo.Usuario', 'Instagram') IS NOT NULL THEN 1 ELSE 0 END)
) AS t (Item, Existe);
GO
