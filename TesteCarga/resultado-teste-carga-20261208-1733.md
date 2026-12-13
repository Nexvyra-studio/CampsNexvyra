# Teste de carga — Teste de Carga

- Data: 08/12/2026 17:33
- Endereço testado: http://localhost:5080/
- Telões abertos: 3 | Juízes virtuais: sim | Pessoas entrando e saindo: sim

| Pessoas | Ao vivo | Abrir placar (95%) | Ficar ao vivo (95%) | Banco (95%) | CPU PC | CPU sistema | CPU SQL | RAM sistema | RAM livre | Erros | Resultado |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 50 | 50 | 23 ms | — | 2 ms | 9% | 2% | 2% | 432 MB | 5,0 GB | 0 | OK |
| 100 | 99 | 22 ms | 10 ms | 2 ms | 10% | 3% | 3% | 254 MB | 5,0 GB | 0 | OK |
| 250 | 249 | 35 ms | 7 ms | 3 ms | 15% | 5% | 4% | 300 MB | 4,9 GB | 0 | OK |
| 500 | 497 | 39 ms | 9 ms | 2 ms | 26% | 11% | 6% | 334 MB | 4,7 GB | 0 | OK |
| 750 | 744 | 32 ms | 8 ms | 4 ms | 35% | 19% | 10% | 402 MB | 4,6 GB | 0 | OK |
| 1000 | 992 | 49 ms | 10 ms | 6 ms | 49% | 26% | 13% | 490 MB | 4,5 GB | 0 | OK |

**Conclusão:** o PC aguentou bem **1000 pessoas** com o placar aberto ao mesmo tempo (+3 telão/telões), que foi o máximo testado.

