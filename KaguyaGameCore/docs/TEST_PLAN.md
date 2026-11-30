# Plano de testes

## Categorias (traits xUnit)

| Trait `Category` | Onde | Executa por padrão? | Requisitos |
|---|---|---|---|
| `Unit` | `tests/KGC.UnitTests` | Sim | Nenhum |
| `Safety` | subconjunto de `Unit` (política, zero mutação, arquitetura) | Sim | Nenhum |
| `Integration` | `tests/KGC.IntegrationTests` | Sim | Sistema de arquivos temporário; `git` opcional (teste pula com motivo se ausente) |
| `WindowsSmoke` | `tests/KGC.WindowsSmokeTests` (Fase 3) | **Nunca** pelos scripts | Windows real/VM, autorização explícita, processo descartável próprio |

`scripts/test.*` sempre passa `--filter-not-trait Category=WindowsSmoke`. Smoke tests mutantes terão script próprio,
opt-in, com confirmação e captura prévia de estado.

## Runner

xUnit v3 4.0.3 sobre Microsoft.Testing.Platform (`global.json` → `"test": { "runner": "Microsoft.Testing.Platform" }`,
obrigatório no .NET 10 SDK com xUnit v3 4.x). Relatórios: CTRF JSON (`tests.ctrf.json`) e JUnit XML
(`tests.junit.xml`) por módulo. **TRX não é produzido** nesta configuração (exigiria o pacote
`Microsoft.Testing.Extensions.TrxReport`; não adicionado na Fase 0 — ver H-07). Nomes de relatório são fixos porque o
padrão do xUnit inclui usuário e máquina no nome do arquivo.

## Cobertura de risco da Fase 0

| Risco (plano mestre §10) | Testes |
|---|---|
| Proteção de processos críticos/protegidos | `DefaultSafetyPolicyTests` (nomes, nome no caminho, categorias verificadas, KGC, sessão 0/outra, proprietário, elevação, acesso) |
| KGC-003 classificação positiva, identidade estrita, estado tipado, bits de EcoQoS | `CategoriaSemVerificacaoPositiva_Negada`, `JogoConfirmado_SemVerificacaoPositiva_Negado`, `EstadoAnteriorDaProposta_DiferenteDoSnapshot_Negado`, `EstadoAnteriorDeTipoIncompativel_Negado`, `EcoQoS_EstadoAnteriorDiferenteDoSnapshot_Negado`, `EcoQoS_AlteracaoDeBitsNaoAutorizados_Negada` (4 casos), `Jogo_/SegundoPlano_SomenteTransicaoDeNormal_Autorizada`, `CaminhoAusenteNaProposta_Negado`, `DivergenciaDeSessao_/DivergenciaDeProprietario_EntrePropostaESnapshot_Negada`, `VerificacaoEstrita_ExigeTodosOsAtributos`, `CorrelacaoToleraCaminhoAusente_MasAutorizacaoNao` |
| KGC-006 somente ações reversíveis | `SomenteAcoesReversiveisSaoRepresentaveis_KGC006`, `CamposDesconhecidosEComentarios_SaoRejeitados` (`allowAppClose`) |
| KGC-008 sessão confirmada | `SemSessaoConfirmada_ZeroAcoesElegiveis_SomenteSugestoesInformativas` (não cadastrado, parado, ambíguo), `SessaoConfirmada_MantemRotaDasRegrasPermitidas`, `SegundoPlano_SemJogoConfirmado_Negado`, `Plan_DryRun_JogoAusente_ZeroElegiveis_SomenteInformativas_KGC008` |
| KGC-001 privacidade em todos os canais do pacote | `ReviewPackagerAuditTests.Kgc001_*`: segredo em linha histórica do diff, diff limpo incluído, segredo em nome de fonte, segredo em nome de evidência excluída, segredo e dado pessoal no resumo, resumo fora de `docs/reviews/`, imagem não selecionada, entradas vinculadas (raiz, evidências, resumo, diretório do resumo) |
| KGC-002 evidências em formato válido | `Kgc002_JUnitRedigido_EhXmlValido_PreservaCaracteresEspeciais_EContagensBatemComCtrf`, `Kgc002_ContagensJUnitECtrfDivergentes_ImpedemPublicacao`, `Kgc002_XmlInvalidoOuComDtd_ImpedePublicacao`, `Kgc002_JsonInvalido_ImpedePublicacao`, `Kgc002_EvidenciaUtf8ComBom_EhAceitaEPublicadaSemBom`, `Kgc002_RedatorXml_EscapaMarcadoresEmAtributos`; verificação externa com parser Python na evidência real |
| KGC-007 orçamento agregado e saída parcial | `Kgc007_AcumuloAcimaDoLimiteDeBytes_*`, `Kgc007_AcumuloAcimaDoLimiteDeArquivos_Rejeitado`, `Kgc007_ZipAcimaDoLimite_NenhumArtefatoParcialResta`, `Kgc007_PacoteValido_TemChecksumReproduzivel` |
| Precedência proteção > veto > perfil | `ProtecaoDoSistema_TemPrecedenciaSobreVeto`, `VetoDoUsuario_TemPrecedenciaSobrePerfil`, `AplicativoPreservado_...` |
| Identidade / PID reutilizado | `ProcessIdentityTests`, `PidReutilizado_IdentidadeDivergente_Negado`, `PidReutilizado_NaoTocaNoOutroProcesso` |
| Nome não autoriza (`javaw.exe`) | `NomeIgualAoDoJogo_SemIdentidadeConfirmada_NaoConcedeNada`, CLI E2E (PID 5100 nunca alvo) |
| Amostras ausentes ≠ zero | `TelemetrySampleTests` |
| Transições de sessão | `SessionStateTransitionsTests` (fluxo nominal, transições inseguras, cancelamento, alcance de estado seguro) |
| Planejamento dry-run | `DryRunActionPlannerTests`, `CliEndToEndTests` |
| Zero mutação | `DryRunZeroMutationTests` (contagem no adaptador falso), `ArchitectureTests` (P/Invoke, portas mutantes, APIs proibidas, dependências) |
| Configuração perigosa / importação | `GameProfileJsonReaderTests`, `FixtureProcessInventoryTests` |
| Bits desconhecidos de EcoQoS | `PowerThrottlingStateTests`, `EcoQoS_ComEstadoLegivel_PreservaBitsDesconhecidos` |
| Conflito / rollback repetido / alvo desaparecido | `FakeProcessSystemContractTests` (contrato do executor; real na Fase 3) |
| Pacote de revisão íntegro e sem dados pessoais | `ReviewPackagerTests` |

## Testes exigidos antes do gate de ações reais (KGC-004, KGC-005)

Não existem na Fase 0 (não há journal nem executor). São critério de aceite da Fase 2 (simulados com adaptador falso) e da
Fase 3 (VM autorizada, processo descartável próprio). Cada um verifica a ação **e** o registro de evidência no journal.

| ID | Cenário (ADR 0005 §4) | Resultado esperado |
|---|---|---|
| REC-R1 | `Prepared` sem resultado, leitura = anterior | `Skipped (not-applied)`, nenhuma escrita |
| REC-R2 | `Prepared` sem resultado, leitura = pretendido | `Conflict`, nenhuma restauração automática, recurso bloqueado, pedido de resolução |
| REC-R3 | `Prepared` sem resultado, leitura = terceiro valor | `Conflict`, estado preservado |
| REC-R4 | Alvo encerrado / PID reutilizado | `TargetGone`, processo novo intocado |
| REC-R5 | `Applied`, leitura = pretendido, sem evidência externa | Conforme D-01 (até a decisão: oferta de restauração manual) |
| REC-R6/R7/R8 | `Applied` com leitura = anterior / terceiro / pretendido com notificação externa | `AlreadyRestored` / `Conflict` / `Conflict` |
| REC-R9/R10 | Falha da chamada; read-back inesperado | `Failed` + rollback do lote / `Uncertain` reclassificado |
| REC-R11–R13 | Restauração interrompida (leitura = anterior / pretendido / terceiro) | `Restored` / repetir / `Conflict` |
| REC-R14 | Cauda truncada e hash inválido na última linha | Linha descartada com evidência; `Prepared` anterior reconciliado |
| REC-R15/R16 | Perda de sufixo (âncora à frente) / hash quebrado no meio | `Failed`, mutações bloqueadas, evidência preservada |
| REC-R17 | Plano de energia original inexistente | Pendência registrada, configuração preservada |
| REC-CAP | Disco cheio no `Prepared` / no registro de restauração | Sem mutação / reserva liberada e restauração concluída |
| CON-1 | Duas sessões KGC e o Recovery tentam escrever o mesmo recurso | Nunca há duas escritas simultâneas (mutex de escritor) |
| CON-2 | Escritor morre segurando o mutex | Recovery recebe abandono e assume; reconcilia antes de escrever |
| CON-3 | Escritor travado (heartbeat expirado, mutex detido) | Recovery não escreve; mostra instruções |
| CON-4 | Dois jogos reivindicam o mesmo recurso | Restauração somente quando a última referência é liberada |
| CON-5 | Perfis conflitantes (proteção × redução; planos diferentes) | Proteção vence; estados diferentes ⇒ nenhuma mudança e conflito exibido |
| CON-6 | Recurso global sem exclusão global provada | Ação permanece desativada |

## Pendente por fase (resumo)

- **Fase 1:** inventário real somente leitura em Windows (autorizado), processo encerrado durante leitura, acesso negado,
  unidades/normalização de CPU por núcleo, perda de sensores.
- **Fase 2 (simulado):** erro após intenção, falha após mutação antes de commit, crash no rollback, rollback repetido,
  journal truncado/corrompido, falta de espaço, concorrência, alterações manuais, dois jogos, alvo desaparecido,
  privilégio insuficiente, desligamento, consentimento expirado, histerese/cooldown.
- **Fase 3 (Windows/VM autorizado):** processo descartável próprio — ler/aplicar/restaurar prioridade e EcoQoS; sem admin;
  kill do motor; reinício; logout; sleep/resume; pasta sem permissão; plano de energia só com autorização separada.
- IPC com caller não autorizado quando existir IPC.

## O que NÃO foi executado na Fase 0

| Item | Motivo |
|---|---|
| Qualquer teste em Windows | Ambiente de desenvolvimento é contêiner Linux em nuvem (ADR 0008) |
| Scripts `.ps1` | PowerShell não disponível no ambiente; não instalado sem autorização |
| Testes REC-*/CON-* | Dependem de journal/executor (Fases 2–3) |
| Junctions NTFS no empacotador | Sem Windows; links simbólicos testados apenas em Linux |
| Cobertura de código | Ferramenta não instalada; cobertura é auxiliar (§10) |
