# Teste de carga — Campeonatos

Simula, ao mesmo tempo:

- **Celulares no placar** (QR do telão): abrem a página, ficam ao vivo pelo WebSocket do Blazor,
  recebem as atualizações e, depois de 1 a 4 minutos, saem e outra pessoa entra no lugar.
  1 em cada 8 abre a **tabela ao vivo**.
- **Telões**: 1 por quadra ativa, abertos o teste todo.
- **Juízes** (opcional, `--juizes`): marcam pontos, encerram sets e jogos de verdade,
  usando o mesmo código do sistema.

O número de pessoas sobe por etapas (50 → 100 → 250 → 500 → 750 → 1000). Em cada uma o teste mede
o tempo para abrir o placar, o tempo até ficar ao vivo, o banco, a CPU e a memória do PC.
Para sozinho quando passa do limite.

## Como rodar

Abra o **PowerShell como administrador** (para conseguir ler a CPU do serviço e do SQL Server):

```
cd C:\NexVyra\Campeonatos\TesteCarga
dotnet run -c Release -- --campeonato <nome-no-link>
```

`<nome-no-link>` é o que aparece no endereço do campeonato: `/campeonato/<nome-no-link>/telao`.

### Recomendado

1. Primeiro um teste rápido, para ver se está tudo certo:
   `dotnet run -c Release -- --campeonato <nome> --etapas 10,50 --duracao 30`
2. Depois o teste completo, com juízes marcando pontos (use um campeonato de TESTE):
   `dotnet run -c Release -- --campeonato <nome> --juizes`
3. Por último, pelo endereço público (passa pela Cloudflare e pelo túnel):
   `dotnet run -c Release -- --campeonato <nome> --url https://campeonatos.nexvyra.com.br --etapas 50,100,250`

`dotnet run -c Release -- --ajuda` mostra todas as opções.

No fim, o relatório aparece na tela e é salvo em `resultado-teste-carga-AAAAMMDD-HHMM.md`.

## Cuidados

- `--juizes` **altera o campeonato de verdade** (pontos, sets, jogos). Só em campeonato de teste.
- O teste roda no mesmo PC do servidor e também usa CPU. A coluna "este teste" mostra quanto.
- Não rode durante um campeonato de verdade.
