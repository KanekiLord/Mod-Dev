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

## Metas provisórias de overhead do KGC (§10.2) — objetivos, não medições

Agente ocioso < 1% CPU médio e < 80 MB working set privado; sessão headless < 2% e < 150 MB; UI aberta < 250 MB
agregados. Medir na máquina de referência; se ultrapassar, explicar, perfilar e ajustar antes do release.
