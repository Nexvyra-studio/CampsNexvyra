# Teste de carga — AABB Misto Sub-18

- Data: 08/12/2026 17:12
- Endereço testado: http://localhost:5080/
- Telões abertos: 1 | Juízes virtuais: sim | Pessoas entrando e saindo: sim

| Pessoas | Ao vivo | Abrir placar (95%) | Ficar ao vivo (95%) | Banco (95%) | CPU PC | CPU sistema | CPU SQL | RAM sistema | RAM livre | Erros | Resultado |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 50 | 50 | 19 ms | — | 3 ms | 6% | 0% | 1% | 236 MB | 4,7 GB | 0 | OK |
| 100 | 100 | 11 ms | 6 ms | 2 ms | 5% | 0% | 1% | 246 MB | 5,0 GB | 0 | OK |
| 250 | 249 | 11 ms | 6 ms | 2 ms | 5% | 0% | 1% | 268 MB | 4,9 GB | 0 | OK |
| 500 | 497 | 12 ms | 5 ms | 3 ms | 5% | 1% | 1% | 295 MB | 4,9 GB | 0 | OK |
| 750 | 745 | 12 ms | 6 ms | 2 ms | 6% | 1% | 1% | 346 MB | 4,8 GB | 0 | OK |
| 1000 | 992 | 15 ms | 6 ms | 2 ms | 7% | 1% | 1% | 396 MB | 5,1 GB | 0 | OK |

**Conclusão:** o PC aguentou bem **1000 pessoas** com o placar aberto ao mesmo tempo (+1 telão/telões), que foi o máximo testado.

