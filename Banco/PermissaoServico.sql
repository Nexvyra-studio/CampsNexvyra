-- Dá ao serviço do Windows "Campeonatos" acesso ao banco: só ler e gravar dados
-- (não pode apagar tabela nem mexer na estrutura).
-- O InstalarServico.ps1 já tenta rodar este arquivo. Rode de novo sempre que
-- recriar o banco (RecriarBanco.sql apaga os usuários do banco).

USE master;
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'NT SERVICE\Campeonatos')
    CREATE LOGIN [NT SERVICE\Campeonatos] FROM WINDOWS;
GO

USE Campeonatos;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'NT SERVICE\Campeonatos')
    CREATE USER [NT SERVICE\Campeonatos] FOR LOGIN [NT SERVICE\Campeonatos];
ALTER ROLE db_datareader ADD MEMBER [NT SERVICE\Campeonatos];
ALTER ROLE db_datawriter ADD MEMBER [NT SERVICE\Campeonatos];
-- Só para o botão "Criar backup" da área do administrador
ALTER ROLE db_backupoperator ADD MEMBER [NT SERVICE\Campeonatos];
GO

PRINT 'Acesso do serviço Campeonatos liberado.';
