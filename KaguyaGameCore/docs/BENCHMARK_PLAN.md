# Plano de benchmark

Fase 0: **nenhum benchmark foi executado** e nenhum número de desempenho existe. Este plano fixa o protocolo antes
da primeira medição (Fases 4, 6 e 7), para que descartes e critérios não sejam escolhidos depois de ver o resultado.

## Princípios

- Menor frametime é melhor; FPS médio não é o único indicador.
- Nunca derivar FPS de percentual de GPU. Sem métrica confiável: **N/D**, ou importação de CSV externo.
- Resultado sintético é rotulado como sintético. Ruído maior que efeito → **inconclusivo**.
- Otimização sem ganho medido fica desativada por padrão ou é removida.
- Não comparar GT 1030 com RTX 2070 como ganho do KGC; registrar o hardware real de cada rodada.

## Protocolo A/B (seção 10.1)

- **A:** Windows normal, Modo de Jogo nativo no mesmo estado em todos os cenários.
- **B:** mesmas condições + KGC ativo.
- **C (opcional):** KGC somente diagnóstico (mede overhead).
- Ação isolada: cada ação comparada sozinha antes de habilitar adaptação.
- ≥ 3 repetições pareadas por configuração (preferível 5), ordem A/B alternada (ABBA…), aquecimento fixo, cenário de
  3–5 minutos.
- Registrar: horários, versões (KGC, Windows, driver, Java, mods), hardware, apps concorrentes, configurações gráficas.

### Critérios de descarte (pré-definidos)

Uma rodada só pode ser descartada se: o jogo travar/fechar; o cenário não for completado; ocorrer atualização do
Windows/driver/launcher durante a rodada; a captura falhar (arquivo incompleto). O motivo é registrado; resultado ruim
**não** é motivo.

## Métricas

| Métrica | Definição | Unidade |
|---|---|---|
| FPS médio | frames / tempo total | fps |
| Frametime mediana, p95, p99 | percentis da distribuição de frametimes | ms |
| 1% low (se usado) | inverso da média do 1% de frametimes mais lentos — declarado, não confundido com p99 | fps |
| Stutters | frames com frametime > 2× mediana móvel **e** > 25 ms (limiar provisório, a validar) | contagem |
| RAM disponível, commit | `GlobalMemoryStatusEx`/`GetPerformanceInfo` | bytes |
| CPU, GPU, disco | por fonte com qualidade da amostra | %, bytes/s |
| Overhead do KGC | agente + UI + coletores (não só o executável principal) | % CPU, MB working set privado |
| Temperatura | somente se sensor válido | °C |

Exportação: amostras brutas + resumo (CSV/JSON), mediana das rodadas e dispersão (IQR).

## Cenários Minecraft — JurassiCouto (Fase 7)

Cópia de mundo de teste (nunca o save real), mesma versão de mods, seed/cenário, shader, resolução, render/simulation
distance, VSync e limite de FPS. Percurso/câmera repetível. Cenários separados: chunks pré-gerados vs. geração nova;
sem shader vs. shader idêntico. Registrar Java, `-Xmx`, driver e hardware. Experimentos de heap (ex.: 6/8/10 GB) só como
sugestão controlada, sem alterar o launcher sem aprovação e backup.

## Orçamento de medição do próprio KGC por recurso (§10.2 v1.1, KGC-007)

Medir **agente + UI + coletores + processos auxiliares** (inclusive processos filhos e ferramentas externas como PresentMon),
nunca só o executável principal, e registrar cada cenário separadamente. Valores são **metas provisórias**, não medições;
a linha de base é estabelecida antes dos gates que introduzirem coletores persistentes (Fase 1/4) ou UI (Fase 5).

| Recurso | Métrica | Fonte prevista | Ocioso | Sessão headless | UI aberta | Benchmark |
|---|---|---|---|---|---|---|
| CPU | % médio do total e pico por núcleo lógico | `GetProcessTimes` de todos os processos KGC | < 1% | < 2% | linha de base | informado à parte |
| RAM | working set privado agregado, private bytes, commit | `GetProcessMemoryInfo` | < 80 MB | < 150 MB | < 250 MB | informado à parte |
| GPU | utilização por engine atribuída aos processos KGC (sem somar engines indevidamente) | PDH `GPU Engine` por PID/LUID | ≈ 0 (sem render) | ≈ 0 | linha de base a definir na Fase 5 | informado à parte |
| VRAM | memória dedicada e compartilhada por adaptador dos processos KGC | PDH `GPU Process Memory` / DXGI | ≈ 0 | ≈ 0 | linha de base a definir na Fase 5 | informado à parte |
| Armazenamento — volume | bytes persistidos (journal, logs, perfis, capturas) por hora e total retido | tamanho dos diretórios KGC | linha de base | ≤ limites do journal (ADR 0005) + rotação de logs | idem | volume da captura declarado |
| Armazenamento — escrita | bytes escritos/s e operações de escrita | contadores de I/O por processo | linha de base | linha de base | linha de base | informado à parte |
| Armazenamento — flush | latência de `FlushFileBuffers` do journal (mediana, p95, p99) e número de flushes | instrumentação do journal | — | p95 a medir em SSD e HDD separadamente | idem | — |
| Processos auxiliares | contagem e consumo de cada processo filho/externo | inventário próprio | todos somados nas linhas acima | idem | idem | idem |

Cenários: (1) ocioso sem jogo, (2) sessão headless com jogo e sem UI, (3) UI aberta com dashboard, (4) captura de benchmark.
Se a meta for ultrapassada: explicar, perfilar e ajustar a arquitetura antes do release. Não mover consumo para
processos filhos. Coletor caro deve ser desativado automaticamente de forma observável.

O empacotador de revisão (ferramenta de desenvolvimento) também tem orçamento explícito: até 2000 arquivos e 64 MiB não
compactados por pacote, verificado durante a leitura (ADR 0009).
