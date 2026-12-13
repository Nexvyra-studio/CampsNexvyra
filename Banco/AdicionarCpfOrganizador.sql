/* =========================================================
   Adiciona o CPF na tabela Organizador
   ATENÇÃO: contas criadas antes desta mudança (sem CPF) são
   apagadas, junto com os campeonatos delas. São só de teste.
   ========================================================= */

USE Campeonatos;
GO

ALTER TABLE Organizador ADD Cpf CHAR(11) NULL;
GO

DELETE FROM Organizador WHERE Cpf IS NULL;
GO

ALTER TABLE Organizador ALTER COLUMN Cpf CHAR(11) NOT NULL;
GO

ALTER TABLE Organizador ADD
    CONSTRAINT UQ_Organizador_Cpf UNIQUE (Cpf),
    CONSTRAINT CK_Organizador_Cpf CHECK (LEN(Cpf) = 11 AND Cpf NOT LIKE '%[^0-9]%');
GO
