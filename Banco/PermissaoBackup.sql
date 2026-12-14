-- Deixa o sistema (serviço "Campeonatos") criar backup do banco pela área do administrador.
-- Só acrescenta a permissão de BACKUP: continua sem poder apagar tabela, restaurar ou mexer na estrutura.
-- Pode rodar quantas vezes quiser.

USE Campeonatos;
GO

ALTER ROLE db_backupoperator ADD MEMBER [NT SERVICE\Campeonatos];
GO

-- Conferência: tem que aparecer "ok"
SELECT CASE WHEN IS_ROLEMEMBER('db_backupoperator', 'NT SERVICE\Campeonatos') = 1
            THEN 'ok' ELSE 'FALTOU' END AS PermissaoBackup;
