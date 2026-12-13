-- Passo que a pessoa pulou na mão no tutorial (0 = nenhum).
-- Usado no botão "Já fiz, conferir" para avançar passos que não dá para completar sozinho.
ALTER TABLE Organizador ADD
    TutorialPasso INT NOT NULL CONSTRAINT DF_Organizador_TutorialPasso DEFAULT 0;
GO
