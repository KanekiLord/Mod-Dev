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
| H-07 | Relatórios de teste em CTRF JSON + JUnit XML; TRX não é gerado (exigiria `Microsoft.Testing.Extensions.TrxReport`). O parecer da Rev 01 validou o JUnit sem exigir TRX | Adicionar o pacote se a Kaguya exigir TRX | Aberta |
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
| H-19 | Recebidos do parecer da Rev 01 apenas `AUDIT_REPORT.md`, `AUDIT_STATUS.json` e o plano de correção (duas variantes). `SECURITY_REVIEW.md`, `ARCHITECTURE_REVIEW.md`, `PERFORMANCE_REVIEW.md` e `TEST_VALIDATION.md`, citados no relatório, **não** foram recebidos; as correções seguem os critérios de aceite do plano de correção | Algum detalhe desses arquivos pode não estar coberto | Aberta |
| H-20 | Das duas variantes do plano de correção, foi seguida a que trata o Plano Mestre v1.1 como aprovado (coerente com `AUDIT_STATUS.json` e com o próprio v1.1). A variante "proposta ao proprietário" foi arquivada em `docs/reviews/Fase_00_Rev_01/parecer-kaguya/` | Nenhum no código; afeta só o status das mudanças do plano | Aberta |
| H-21 | Remoção de `allowAppClose` e de `CloseApplication` sem aumentar `schemaVersion` do perfil, por ser pré-lançamento sem perfis distribuídos (ADR 0012). A saída JSON de `plan` passou para `schemaVersion` 2 | Consumidores externos inexistentes | Aberta |
| H-22 | Fixtures declaram `verifiedCategory: UserApplication` para simular a classificação positiva que a plataforma fará na Fase 1 | Fixture não prova comportamento real | Aberta |
| H-23 | Da auditoria da Rev 02 só o plano de correção foi recebido; sem `AUDIT_REPORT`/`AUDIT_STATUS`, a Rev 02 é tratada como não liberada e a classificação formal fica em aberto | Nenhum no código | Aberta |
| H-24 | A amostra real do xUnit (KGC-011) vem de um projeto versionado fora da solução (`tests/fixtures/xunit-report-sample`), com um caso reprovado e um ignorado intencionais; o caminho absoluto foi trocado por raiz fictícia | Fixture não substitui a evidência real da suíte | Aberta |
| H-25 | Política de links nas raízes: qualquer componente vinculado (inclusive ancestral) recusa a geração; o usuário informa o caminho canônico. Em sistemas onde diretórios temporários são links (por exemplo, macOS `/tmp`), os testes precisam do caminho resolvido | Recusa em ambientes com ancestrais vinculados legítimos | Aberta |
| H-26 | Limites padrão do empacotador: 16 MiB por saída do git, 60 s por chamada, 20 000 itens enumerados | Repositórios muito maiores exigem ajuste explícito | Aberta |
