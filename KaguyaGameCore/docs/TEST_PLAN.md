# Plano de testes

## Categorias (traits xUnit)

| Trait `Category` | Onde | Executa por padrão? | Requisitos |
|---|---|---|---|
| `Unit` | `tests/KGC.UnitTests` | Sim | Nenhum |
| `Safety` | subconjunto de `Unit` (política, zero mutação, arquitetura) | Sim | Nenhum |
| `Integration` | `tests/KGC.IntegrationTests` | Sim | Sistema de arquivos temporário; `git` opcional (teste pula com motivo se ausente) |
| `Privacy` | subconjunto (abreviação de caminhos, contrato JSON do inventário) | Sim | Nenhum |
| `WindowsReadOnly` | `tests/KGC.IntegrationTests/WindowsReadOnlyTests.cs` (Fase 1) | Compilados e listados, mas **ignorados** sem opt-in (`NOT_RUN`) | Windows real, `KGC_RUN_WINDOWS_READONLY=1` via `scripts/test-windows-readonly.ps1`; somente leitura, sem administrador |
| `WindowsSmoke` | `tests/KGC.WindowsSmokeTests` (Fase 3) | **Nunca** pelos scripts | Windows real/VM, autorização explícita, processo descartável próprio |

`scripts/test.*` sempre passa `--filter-not-trait Category=WindowsSmoke`. Smoke tests mutantes terão script próprio,
opt-in, com confirmação e captura prévia de estado.

## Runner

xUnit v3 4.0.3 sobre Microsoft.Testing.Platform (`global.json` → `"test": { "runner": "Microsoft.Testing.Platform" }`,
obrigatório no .NET 10 SDK com xUnit v3 4.x). Relatórios: CTRF JSON (`tests.ctrf.json`) e JUnit XML
(`tests.junit.xml`) por módulo. **TRX não é produzido** nesta configuração (exigiria o pacote
`Microsoft.Testing.Extensions.TrxReport`; não adicionado na Fase 0 — ver H-07). Nomes de relatório são fixos porque o
padrão do xUnit inclui usuário e máquina no nome do arquivo.

## Cobertura de risco da Fase 1 (diagnóstico somente leitura)

| Risco / requisito (§§5.1, 5.2, 5.4, 7, 12) | Testes | Onde roda |
|---|---|---|
| Zero mutação: só APIs de leitura, direitos fixos, sem portas mutantes | `PlatformWindowsArchitectureTests`: `SomenteEntradasDaAllowlistSomenteLeitura_SaoDeclaradas`, `ApisMutantesConhecidas_NaoSaoDeclaradas`, `DireitosDeAcesso_SaoSomenteConsultaLimitadaETokenQuery`, `AberturaDeProcessoEToken_SoPeloPontoUnicoComDireitoFixo` (IL; validado por mutação 0x1000→0x1400), `Plataforma_NaoImplementaPortaMutante`, `Plataforma_NaoReferenciaApisGerenciadasQueAlteram...`, `DependenciasDaPlataforma_SaoUnidirecionais`; `ArchitectureTests.DependenciasSaoUnidirecionais` | Qualquer SO |
| Layout das estruturas nativas | `EstruturasNativas_TemTamanhoDoWindowsX64` (PROCESSENTRY32W 568, MEMORYSTATUSEX 64, PERFORMANCE_INFORMATION 104, PROCESS_MEMORY_COUNTERS_EX 80, throttling 12, PDH 16/24) | Qualquer SO x64 |
| Identidade pelo mesmo handle; falhas sem exceção | `ProcessInventoryAssemblerTests`: legível/handle fechado, encerrado entre enumeração e abertura, acesso negado, sem criação/sessão, atributos opcionais ilegíveis, enumeração defasada, PID 0, enumeração falha, memória pelo mesmo handle | Qualquer (leitor falso) |
| Classificação positiva só com todos os fatos (ADR 0014) | `ProcessClassifierTests` (cada regra e cada fato ausente; prefixo por segmento) | Qualquer |
| Detecção manual com identidade real; nada elegível sem direito de alteração | `LiveInventoryPlanningTests` (confirmado ⇒ `InsufficientAccess`; elevado/outro usuário/sessão 0/caminho ilegível ⇒ não confirmado; mesmo nome em outro caminho ⇒ não é o jogo) | Qualquer (leitor falso) |
| Unidades e normalização de CPU | `CpuMathTests`, `ProcessCpuUsageTests` (núcleos lógicos, PID reutilizado, contador regrediu, >100 %, processo novo) | Qualquer |
| Sensores: unidade, qualidade, ausência ≠ zero | `SystemMetricsTests` (memória, disco, núcleo, paginação, primeira coleta de taxa, faixa de percentual, frequência nominal/efetiva/razão) | Qualquer |
| Privacidade da saída | `PathPrivacyTests`, `InventoryOutputContractTests` | Qualquer |
| CLI | `CliEndToEndTests`: doctor schemaVersion 2, comandos reais fora do Windows ⇒ código 3, `plan` exige exatamente uma origem, intervalos inválidos | Qualquer |
| Comportamento REAL do Windows | `WindowsReadOnlyTests`: enumeração contém o próprio processo; identidade do próprio processo pelo mesmo handle confere com o runtime; System/sessão 0 nunca `UserApplication`; todo acesso `QueryLimited`; duas coletas de sensores válidas | **Somente Windows com opt-in — NOT_RUN nesta revisão** |

## Cobertura de risco da Fase 0

| Risco (plano mestre §10) | Testes |
|---|---|
| Proteção de processos críticos/protegidos | `DefaultSafetyPolicyTests` (nomes, nome no caminho, categorias verificadas, KGC, sessão 0/outra, proprietário, elevação, acesso) |
| KGC-003 classificação positiva, identidade estrita, estado tipado, bits de EcoQoS | `CategoriaSemVerificacaoPositiva_Negada`, `JogoConfirmado_SemVerificacaoPositiva_Negado`, `EstadoAnteriorDaProposta_DiferenteDoSnapshot_Negado`, `EstadoAnteriorDeTipoIncompativel_Negado`, `EcoQoS_EstadoAnteriorDiferenteDoSnapshot_Negado`, `EcoQoS_AlteracaoDeBitsNaoAutorizados_Negada` (4 casos), `Jogo_/SegundoPlano_SomenteTransicaoDeNormal_Autorizada`, `CaminhoAusenteNaProposta_Negado`, `DivergenciaDeSessao_/DivergenciaDeProprietario_EntrePropostaESnapshot_Negada`, `VerificacaoEstrita_ExigeTodosOsAtributos`, `CorrelacaoToleraCaminhoAusente_MasAutorizacaoNao` |
| KGC-006 somente ações reversíveis | `SomenteAcoesReversiveisSaoRepresentaveis_KGC006`, `CamposDesconhecidosEComentarios_SaoRejeitados` (`allowAppClose`) |
| KGC-008 sessão confirmada | `SemSessaoConfirmada_ZeroAcoesElegiveis_SomenteSugestoesInformativas` (não cadastrado, parado, ambíguo), `SessaoConfirmada_MantemRotaDasRegrasPermitidas`, `SegundoPlano_SemJogoConfirmado_Negado`, `Plan_DryRun_JogoAusente_ZeroElegiveis_SomenteInformativas_KGC008` |
| KGC-001 privacidade em todos os canais do pacote | `ReviewPackagerAuditTests.Kgc001_*`: segredo em linha histórica do diff, diff limpo incluído, segredo em nome de fonte, segredo em nome de evidência excluída, segredo e dado pessoal no resumo, resumo fora de `docs/reviews/`, imagem não selecionada, entradas vinculadas (raiz, evidências, resumo, diretório do resumo) |
| KGC-002 evidências em formato válido | `Kgc002_JUnitRedigido_EhXmlValido_PreservaCaracteresEspeciais_EContagensBatemComCtrf`, `Kgc002_ContagensJUnitECtrfDivergentes_ImpedemPublicacao`, `Kgc002_XmlInvalidoOuComDtd_ImpedePublicacao`, `Kgc002_JsonInvalido_ImpedePublicacao`, `Kgc002_EvidenciaUtf8ComBom_EhAceitaEPublicadaSemBom`, `Kgc002_RedatorXml_EscapaMarcadoresEmAtributos`; verificação externa com parser Python na evidência real |
| KGC-009 snapshot e raízes | `ReviewPackagerRev03Tests.Kgc009_*`: fonte obrigatória vinculada (arquivos e versionada), evidências vinculadas, ancestral vinculado (raiz, evidências, destino), subdiretório vinculado não percorrido, snapshot do commit ignora a árvore de trabalho e a versão vem da entrada validada, snapshot exigido sem git, classificação de link simbólico; junction nativa (Windows, NOT_RUN aqui) |
| KGC-010 publicação concorrente e interrompida | `Kgc010_ExecucoesIntercaladas_*`, `Kgc010_InterrupcaoEmCadaEtapa_*` (6 etapas), `Kgc010_FalhaDeES_EmCadaEtapa_*` (6 etapas), `Kgc010_SidecarAdulterado_EhCorrupt_*` |
| KGC-011 validação de relatórios | `Kgc011_RelatorioRealDoXunit_ComCasoIgnorado_*` (fixture real com aprovado/reprovado/ignorado), `Kgc011_RelatorioInvalidoOuInconsistente_*` (13 defeitos), `Kgc011_AusenciaPlanejadaDeJUnit_*`, `Kgc011_ResumoComErroDeValidacao_*` |
| KGC-013 limites de processo e enumeração | `Kgc013_SaidaIlimitada_*`, `Kgc013_PrazoExpirado_*`, `Kgc013_StderrVolumoso_*`, `Kgc013_DiffAcimaDoLimite_*`, `Kgc013_ListagemDoCommitAcimaDoLimite_*`, `Kgc013_CatalogoGrande_*` (arquivos, git, evidências) |
| KGC-014 confirmação única | `ConfirmacaoDeOutroPerfil_*`, `ConfirmacaoDeOutraSessao_*`, `CandidatoNaoAutorizavel_NaoViraSessaoConfirmada` (6), `CandidatoPorCaminhoNaoAutorizavel_ZeroElegiveis_*` (3), `ConfirmacaoDoPlano_EhAMesmaUsadaPelaPolitica`, `Plan_DryRun_CandidatoSemClassificacaoPositiva_*` |
| KGC-015 energia indisponível | `PlanoDeEnergia_PorPadrao_Indisponivel_*`, `PlanoDeEnergia_CoordenacaoProvadaSemAutorizacao_*`, `PlanoDeEnergia_PortaoAberto_DemaisRegrasContinuamValendo` |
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

## Testes exigidos antes do gate de ações reais (KGC-004, 005, 012, 015)

Não existem na Fase 0 (não há journal nem executor). Critério de aceite da Fase 2 (simulados) e da Fase 3 (reais em VM
autorizada, processo descartável próprio). Cada um verifica a decisão **e** o registro de evidência. Referência: ADR 0005.

| Grupo | IDs | Cenários |
|---|---|---|
| Journal × âncora (§3) | JA-T, JA-A0 … JA-A10 | Entrada parcial final; corrupção no meio; estrutura inválida; âncora ausente sem journal, com só o cabeçalho e com registros; âncora à frente; coincidente com hash correto e incorreto; uma linha atrás com hash correto (Prepared não ancorado ⇒ `NotApplied`; resultado após intenção durável aceito) e incorreto; mais de uma linha atrás; resultado órfão; epoch decrescente |
| Situação do alvo (§4.1) | TGT-DEAD, TGT-REUSED, TGT-INACCESSIBLE, TGT-UNDETERMINED | Morto ⇒ `TargetGone`; PID reutilizado ⇒ `TargetGone` sem tocar o novo; inacessível e indeterminado ⇒ pendência mantida, recurso bloqueado, nova tentativa |
| Estado do alvo (§4.2) | REC-R1 … R3, R5 … R13, R17, REC-CAP | Como na Rev 02, sem os casos absorvidos por JA-*/TGT-*; capacidade insuficiente no avanço e na restauração |
| Read-back (§4.3) | REC-RB | Escrita de terceiro entre leitura e escrita é sobrescrita (comportamento documentado, não detectado); read-back divergente ⇒ R10 |
| Retomada do `NotApplied` (§3.1, KGC-020) | JA-A7-P1, JA-A7-P2, JA-A7-P3 | Queda após cada um dos três passos; reconciliação reentrante sem reconciliar o `Prepared` como R1/R2 |
| Falha da thread no .NET (§6.3, KGC-020) | THR-FAILFAST, THR-NORELEASE | Falha no topo da escritora encerra o processo e o mutex aparece abandonado; nenhum caminho de erro libera o mutex |
| Posse por thread (§6.2) | THR-LOSS, THR-ACTIVE, THR-HANDOFF, THR-STUCK, THR-TOKEN | Thread escritora morre com processo vivo (abandono, `RecoveryRequired`, fila descartada); worker ativo bloqueia o Recovery; handoff limpo (`WAIT_OBJECT_0`, último registro `Handoff`); escritor travado (heartbeat expirado, sem escrita do Recovery); escrita fora da thread dona ou com epoch antigo rejeitada |
| Concorrência (§6.1) | CON-1 … CON-6 | Como na Rev 02 (duas sessões + Recovery, abandono, travamento, última referência, perfis conflitantes, recurso global desativado) |

## Matriz de execução por fase e ambiente

Cada grupo de testes com a fase em que é exigido, o ambiente onde roda e o estado **nesta revisão (Fase 01 Rev 01)**.

| Grupo | Fase do gate | Ambiente exigido | Ambiente desta execução | Estado Fase 01 Rev 01 |
|---|---|---|---|---|
| Unitários de domínio/política/planejador (KGC-003, 008, 014, 015) | 0 | Qualquer (.NET 10) | Contêiner Linux x64, .NET SDK 10.0.404 | Executado — PASS |
| Arquitetura (zero mutação, somente ações reversíveis) | 0 | Qualquer | Contêiner Linux | Executado — PASS |
| Integração CLI (fixtures sintéticas) | 0 | Qualquer | Contêiner Linux | Executado — PASS |
| Empacotador (KGC-001, 002, 007, 009, 010, 011, 013) | 0 | Qualquer; links simbólicos e `/bin/sh` em Unix | Contêiner Linux | Executado — PASS |
| Empacotador — junction nativa | 0 | Windows | — | **NOT_RUN** (teste marcado como ignorado fora do Windows) |
| Scripts `.ps1` | 0 | Windows (PowerShell) | — | **NOT_RUN** |
| Arquitetura da plataforma (allowlist, direitos no IL, layout) | 1 | Qualquer | Contêiner Linux | Executado — PASS |
| Inventário, classificação, detecção manual, sensores (leitor falso) | 1 | Qualquer | Contêiner Linux | Executado — PASS |
| `WindowsReadOnly` (inventário e sensores reais) | 1 | Windows real, opt-in, sem administrador | — | **NOT_RUN** (ignorados com motivo) |
| `kgc inventory`/`sensors`/`plan --live`/`doctor` reais | 1 | Windows real | — | **NOT_RUN** (fora do Windows: código 3, verificado) |
| JA-*, TGT-*, REC-*, THR-*, CON-* simulados | 2 | Qualquer, adaptador falso | — | Não iniciado (Fase 2) |
| JA-*, TGT-*, REC-*, THR-*, CON-* reais; smoke tests | 3 | VM Windows autorizada, processo descartável | — | Não iniciado (Fase 3) |
| Benchmark A/B | 4/6/7 | Máquina de referência autorizada | — | Não iniciado |

## Pendente por fase (resumo)

- **Fase 1 (pendente no Windows):** `scripts/test-windows-readonly.ps1`, `kgc doctor`, `kgc inventory --json`,
  `kgc sensors --json` e `kgc plan --dry-run --live` em Windows real sem administrador; confirmar códigos de erro (H-28),
  contadores PDH, layout em execução real. Lógica de falhas (encerrado, acesso negado, PID reutilizado, sensor ausente)
  já coberta com leitor falso.
- **Fase 2 (simulado):** erro após intenção, falha após mutação antes de commit, crash no rollback, rollback repetido,
  journal truncado/corrompido, falta de espaço, concorrência, alterações manuais, dois jogos, alvo desaparecido,
  privilégio insuficiente, desligamento, consentimento expirado, histerese/cooldown.
- **Fase 3 (Windows/VM autorizado):** processo descartável próprio — ler/aplicar/restaurar prioridade e EcoQoS; sem admin;
  kill do motor; reinício; logout; sleep/resume; pasta sem permissão; plano de energia só com autorização separada.
- IPC com caller não autorizado quando existir IPC.

## O que NÃO foi executado na Fase 1 (Rev 01)

| Item | Motivo |
|---|---|
| `WindowsReadOnlyTests` (4 testes) | Ambiente é contêiner Linux; testes ignorados com motivo `NOT_RUN: exige Windows real.` |
| `kgc inventory`, `kgc sensors`, `kgc plan --live`, sondagens do `doctor` no Windows | Idem; fora do Windows os comandos retornam código 3 sem simular resultado |
| `scripts/test-windows-readonly.ps1` e demais `.ps1` | PowerShell/Windows indisponíveis no ambiente |
| Junction nativa no empacotador | Só existe no Windows |

## O que NÃO foi executado na Fase 0

| Item | Motivo |
|---|---|
| Qualquer teste em Windows | Ambiente de desenvolvimento é contêiner Linux em nuvem (ADR 0008) |
| Scripts `.ps1` | PowerShell não disponível no ambiente; não instalado sem autorização |
| Testes JA-*/TGT-*/REC-*/THR-*/CON-* | Dependem de journal/executor (Fases 2–3) |
| Junction nativa no empacotador | Só existe no Windows (teste presente, ignorado fora dele) |
| Cobertura de código | Ferramenta não instalada; cobertura é auxiliar (§10) |
