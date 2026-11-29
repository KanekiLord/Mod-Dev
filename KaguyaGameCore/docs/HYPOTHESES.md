# Hipóteses e dúvidas não bloqueantes

Decisões tomadas para não interromper o trabalho (plano mestre, §0.2). Cada uma pode ser revertida pelo proprietário
ou por parecer da Kaguya. Status: **Aberta** (aguarda confirmação) · **Confirmada** · **Revertida**.

| ID | Hipótese / decisão provisória | Impacto se errada | Status |
|---|---|---|---|
| H-01 | O projeto fica no subdiretório `KaguyaGameCore/` do repositório existente, preservando `README.md` e `LICENSE` da raiz | Mover diretório; sem impacto de código | Aberta |
| H-02 | A Fase 0 foi desenvolvida em contêiner Linux na nuvem; build/teste no Windows de referência ficam `NOT_RUN` até o proprietário executar os scripts `.ps1` (ADR 0008) | Possíveis diferenças de build no Windows, a detectar na primeira execução | Aberta |
| H-03 | O schema do perfil ganhou `antiCheat` (`Unknown`/`None`/`Present`), **padrão `Unknown`**, que bloqueia qualquer ação no processo do jogo. O perfil de exemplo do plano mestre, sem esse campo, fica somente diagnóstico para o jogo; para Minecraft o proprietário declara `"antiCheat": "None"` | Se o padrão for considerado restritivo demais, mudar para exigir o campo | Aberta |
| H-04 | O schema ganhou `gameExecutablePath` (cadastro manual, primeiro caminho confiável) e `allowedBackgroundActions` passou a ser lista de objetos `{executablePath, action}` | Ajustar schema (`schemaVersion` 2) | Aberta |
| H-05 | Prioridade `Idle` também é proibida (além de High/RealTime): o KGC só usa BelowNormal/Normal/AboveNormal | Nenhum, salvo pedido explícito | Aberta |
| H-06 | `explorer.exe` é protegido por nome (shell); o plano trata encerrar Explorer como experimento futuro separado | Nenhum na Fase 0 | Aberta |
| H-07 | Relatórios de teste em CTRF JSON + JUnit XML; TRX não é gerado (exigiria `Microsoft.Testing.Extensions.TrxReport`) | Adicionar o pacote se a Kaguya exigir TRX | Aberta |
| H-08 | Verificação automatizada de vulnerabilidades (`dotnet list package --vulnerable`) entra no gate da Fase 1 | Dependências atuais são poucas e recentes | Aberta |
| H-09 | A licença do KGC é decisão do proprietário. O `LICENSE` Apache-2.0 da raiz do repositório não foi assumido como licença do KGC nem copiado para o pacote | Definir licença antes da Fase 9 | Aberta |
| H-10 | O planejador nunca sobrescreve prioridade diferente de Normal (jogo ou segundo plano): pode ter sido definida pelo usuário | Menos ações propostas | Aberta |
| H-11 | A CLI não altera a code page do console (`SetConsoleOutputCP` mudaria o estado do console após a saída). Acentos podem aparecer incorretos em consoles legados do Windows; avaliar na Fase 1 em Windows real | Cosmético | Aberta |
| H-12 | Duas instâncias do **mesmo** executável do jogo = detecção ambígua, nenhuma ação no jogo. Dois jogos **diferentes** em sessão compartilhada é escopo da Fase 5 | Menos ações em casos raros | Aberta |
| H-13 | Elevação indeterminada (`null`) é tratada como elevada → negado | Menos alvos elegíveis | Aberta |
| H-14 | No modo Diagnóstico o planejador ainda lista propostas, todas bloqueadas (atende "sugestões, dry-run") | Nenhum | Aberta |
| H-15 | `TelemetrySample` carrega um valor por métrica; séries são coleções de amostras | Ajuste de contrato na Fase 1 se necessário | Aberta |
| H-16 | Estados da sessão: cancelamento antes de mutar → `Idle`; `Restored → Idle`; `Failed` só sai por `RecoveryRequired` (nova reconciliação explícita) | Ajuste da tabela (ADR 0011) | Aberta |
| H-17 | O proprietário do processo é classificado (`CurrentUser`/`OtherUser`/`System`/`Unknown`) sem armazenar SID | Nenhum | Aberta |
| H-18 | O empacotador é ferramenta de desenvolvimento (`tools/`), e o `kgc export-review` do produto (§9) será a exportação de **diagnóstico** redigido do usuário (Fase 1+) | Renomear se a intenção for outra | Aberta |
