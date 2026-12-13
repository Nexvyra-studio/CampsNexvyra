/* =========================================================
   Usuários de teste (conta única): teste 1 a teste 26.
   Todos com a MESMA senha (a combinada no chat).
   Hash no formato do ASP.NET Identity v3 (PBKDF2-SHA512, 100.000 iterações).
   Rodar DEPOIS do RecriarBanco.sql. Só para o banco de teste!
   ========================================================= */

USE Campeonatos;
GO

INSERT INTO Usuario (Nome, Email, Cpf, Telefone, DataNascimento, SenhaHash)
VALUES
    (N'teste 1', N'gabrielgamer4270@gmail.com', '48952903870', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEBCQZUD9UiydSY2abKWl0UOpb2k+VZiOXJDQE3iYkuxGbOGd8TRMhSySuSzZCKbAhw=='),
    (N'teste2', N'teste2@gmail.com', '09731535390', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEFD+0w6WtM44TKAvwLGhad2v+hn4PYMH03ffwEbhO+H70rP+YmpmThRE31/raREVmA=='),
    (N'teste 3', N'teste3@gmail.com', '90198973306', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEM692uf51JrL0UBi05fxKVJWLIvGTYA9gtIP0cSIhNU8s9jGMLB+RVUMybpP3cMiLg=='),
    (N'teste 4', N'teste4@gmail.com', '49958992787', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEAf5+3srWx866ufYzNkNDuIB5rewK6GFSDzuzV6gt0ad4HaeiJxy5aavPMTh5nIeEw=='),
    (N'teste 5', N'teste5@gmail.com', '65598971925', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEEQw7dT1VJkFn4YOuMztzdZnT+FxIiMwsZbeVagDnIjBXW72BgdpDzP98x4VRC1KXw=='),
    (N'teste 6', N'teste6@gmail.com', '85581373078', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEHiWl7xqvvilzLlhDnlnpQf600+HGfOaSW6P/BHwo+zRxAof+/NdRH3tzZs4CZLUAw=='),
    (N'teste 7', N'teste7@gmail.com', '52688835505', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEHvF87yQDt3Itz87Aa8bL6ij+Lp46yqq9BBZ+g1R33z0QnwjBFdJU+9EtrjTnfi32Q=='),
    (N'teste 8', N'teste8@gmail.com', '48747115700', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAECJzYXuxvw9ewv8RuJicbmZdzCnWSceOwK1tVINTCBpPOeuIGvpHCPyiUIz8/atF+Q=='),
    (N'teste 9', N'teste9@gmail.com', '04008362380', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEJPoHX7ozlUEi6sBAD4BvVn37609xEwu80k9RyEJEH1iN+a14HOAlG9voUDaRte39w=='),
    (N'teste 10', N'teste10@gmail.com', '11952737621', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEH6vTYLfypK0rUzGOWSUlnSnoHIKKhmv/rKGGTNs2Pai1iEWJbOomj2EA5J5hv3VdQ=='),
    (N'teste 11', N'teste11@gmail.com', '86805598222', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEPUmB6PLlkPV+gWKbPRzJvy4KI7xM6pV6Huo6JPnRnONEPA3MPRMNe+gTp7gdmMTvQ=='),
    (N'teste 12', N'teste12@gmail.com', '00840808178', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEB4JmgfFBgCk7iyc687rNyjrHfCUQTVEOsTPerweWAtorclck4IwTHyFnCXJ6QrExQ=='),
    (N'teste 13', N'teste13@gmail.com', '39215365532', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEFNGQqFdeO+gD92bzwD9vHpd9CJn3PhPhb3WaB17zsRfuygR3BgdeSq2KnWjpCgD5Q=='),
    (N'teste 14', N'teste14@gmail.com', '00976643910', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEHBbGNZN1i2CFDfmaPJKT3oMnonNhQhO0JRhwl9Gx1tJhB+YXsPit4I9TAqIyLPOgw=='),
    (N'teste 15', N'teste15@gmail.com', '00625058828', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEErYBa3iKCDoy0tXOY1/lxQeagnStaQn/bRyJWUSIzV4Vqg905Qtqx8/qpnZOfn40g=='),
    (N'teste 16', N'teste16@gmail.com', '51325347167', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAECGuXDG0VKutoGaaflqZvDi91BpWunr+So4zhAmMp5Bjn/CZMfvMn9f29p0T7GxEpw=='),
    (N'teste 17', N'teste17@gmail.com', '85800541922', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEEEPMtzprtieFcBaDnOTcKUJDX1tQcEDvtYCDyJdLfGG0x2+z+NipZ2SzkWonBoJAg=='),
    (N'teste 18', N'teste18@gmail.com', '08211416352', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEEXJl1dJf4eSvdeNEeOY6ytf1hJh35w961ShMajulCoXGwIcPCG6nMM5zhKbLbZRcQ=='),
    (N'teste 19', N'teste19@gmail.com', '98270986321', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAELq8mgTtTzsAG5P6Ud07YIYW26IQi76hY7R9WjhPe3FV1Co459gGAbRJioEGvO0i6Q=='),
    (N'teste 20', N'teste20@gmail.com', '77512112963', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEKNZnEkZCqUw5cgbD/tVRfoed5C/GbF4OOY5nY8Mpqvw8o64YvT+r4QKrp+hqEsvEg=='),
    (N'teste 21', N'teste21@gmail.com', '37917683605', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEIidi/Tfo/CPgKbPhk86X7+EfP41vJn9MQ2CLVqZG5VYDKBerrU95uUSNXOn9WgKLA=='),
    (N'teste 22', N'teste22@gmail.com', '78855279130', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEIpbqxLcZMXN7W/3q3uzDC5qM/e1PqDrQ5PLfi99J8RiDn7vxz/1fMBffkbwaaUeag=='),
    (N'teste 23', N'teste23@gmail.com', '24602188427', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEOJqtKoGe+rgSznSQcJtq+rGT32xlaGPnmqOeFSilLI0mXuXgx2k3HFzVlA4ky+oUA=='),
    (N'teste 24', N'teste24@gmail.com', '15385744204', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEB5zxaVUgqxgGIFQ2awlpBmZNZ9SR3ZgVxKdnTkK+89P0KHUMJ8S35ht/OfvMhLBIA=='),
    (N'teste 25', N'teste25@gmail.com', '08139391433', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEMKqJ9jo1Z/WDG4X2S54AC92wuJ6t/zCMu+E2lDBRuJJ5iRiun3+OOM0/ZMXMdCvng=='),
    (N'teste 26', N'teste26@gmail.com', '02505547041', '17999790361', '2004-05-25', N'AQAAAAIAAYagAAAAEJmWA/wzoVvqzmDpLsHk7HaoLex+kNiV9BXLr8seuUJ5RkDfyNhyekWoa0GXGFD1XQ==');
GO
