# Rastreabilidade — Fase 01 Rev 01 (escopo da Fase 1 e ressalvas da Fase 00 Rev 03)

Comando de teste para todos os itens: `scripts/test.sh 01 01` (→ `evidence/test.log` e
`evidence/test-results/*/net10.0_x64/tests.{ctrf.json,junit.xml}`). **Ambiente:** contêiner Linux x64, .NET SDK 10.0.404,
sem Windows. "Simulado" = leitor nativo falso ou dados sintéticos (não comprova o Windows real).

## Ressalvas da Fase 00 Rev 03 (commit `bd2184d`)

| ID | Arquivos alterados | Testes | Resultado observado |
|---|---|---|---|
| KGC-016 | `tools/KGC.ReviewPackager/ReviewManifest.cs` (`EvidenceSource`, `evidenceSources`), `ReviewPackageBuilder.cs`; ADR 0009 | `Kgc016_ManifestoRegistraHashDosBytesBrutosLidosDeCadaEvidencia` | PASS |
| KGC-017 | `tools/KGC.ReviewPackager/BoundedEnumeration.cs` (novo), `SourceSelector.cs`, `ReviewPackageBuilder.cs` | `Kgc017_EnumeracaoParaNoLimite_AntesDeMaterializarODiretorio` | PASS |
| KGC-018 | `tools/KGC.ReviewPackager/TestReportValidator.cs` | `Kgc018_SuiteIntegralmenteIgnorada_NuncaEhPass`, `Kgc018_FormasInvalidasDeCtrf_ErroExplicito_SemExcecao`, `Kgc018_JUnitComSuiteDuplicada_Invalido` | PASS |
| KGC-019 | `src/KGC.Application/Ports/IGameDetector.cs` (`Inconsistent`), `Planning/DryRunActionPlanner.cs` | `DryRunActionPlannerTests.RetornoIncoerenteDeDetectorAlternativo_NaoEhPromovido` (5 casos), `RetornoCoerenteDeDetectorAlternativo_EhAceito` | PASS |
| KGC-020 | `docs/adr/0005-journal-e-recuperacao.md` (§3.1 ordem do `NotApplied`, §6.3 falha da thread no .NET), `docs/TEST_PLAN.md` (JA-A7-P1/P2/P3, THR-FAILFAST, THR-NORELEASE) | Testes exigidos antes do gate das Fases 2–3 | Design (sem código nesta fase) |
| KGC-021 | `tools/KGC.ReviewPackager/Publication.cs` (trava `.kgc-review.lock` com `FileShare.None`); ADR 0009 | `Kgc021_TravaDeArquivoNoDestino_RecusaGeracaoConcorrente_DeOutraSessaoOuGrafia` | PASS (Linux); comportamento entre sessões do Windows NOT_RUN |

## Escopo da Fase 1

| Requisito (§) | Arquivos | Testes | Resultado | Commit |
|---|---|---|---|---|
| Zero mutação (§12 gate) | `src/KGC.Platform.Windows/NativeMethods.cs`, `NativeAccess.cs`; `tests/.../Architecture/PlatformWindowsArchitectureTests.cs`, `IlCallScanner.cs`, `ArchitectureTests.cs` | `SomenteEntradasDaAllowlistSomenteLeitura_SaoDeclaradas`, `ApisMutantesConhecidas_NaoSaoDeclaradas`, `DireitosDeAcesso_SaoSomenteConsultaLimitadaETokenQuery`, `AberturaDeProcessoEToken_SoPeloPontoUnicoComDireitoFixo` (×2), `Plataforma_NaoImplementaPortaMutante`, `Plataforma_NaoReferenciaApisGerenciadas...`, `DependenciasDaPlataforma_SaoUnidirecionais`, `DependenciasSaoUnidirecionais`, `EstruturasNativas_TemTamanhoDoWindowsX64` | PASS; mutação 0x1000→0x1400 reprovou o teste (verificado e revertido) | `13697e7`, `1d7fb2f` |
| Inventário e identidade (§5.1, §3.1) | `src/KGC.Application/Inventory/NativeReader.cs`, `ProcessInventoryAssembler.cs`; `src/KGC.Platform.Windows/WindowsProcessNativeReader.cs` | `ProcessInventoryAssemblerTests` (10) | PASS (simulado); real NOT_RUN (`WindowsReadOnlyTests`) | `13697e7`, `1d7fb2f` |
| Classificação verificada | `src/KGC.Application/Inventory/ProcessClassifier.cs`; ADR 0014 | `ProcessClassifierTests` (4, com casos) | PASS (simulado) | `13697e7` |
| Detecção manual (§7) | `src/KGC.Cli/Commands/PlanCommand.cs` (`--live`), `WindowsDiagnostics.cs` | `LiveInventoryPlanningTests` (6), `Plan_ExigeExatamenteUmaOrigem`, `PlanLive_ForaDoWindows_EhIndisponivelComCodigo3` | PASS (simulado / fora do Windows) | `13697e7`, `7594a27` |
| CPU (§5.1) | `src/KGC.Application/Telemetry/CpuMath.cs`, `ProcessCpuUsage.cs`, `SystemMetrics.cs`; `WindowsSystemTelemetryProvider.cs` | `CpuMathTests` (7), `ProcessCpuUsageTests` (3), `SystemMetricsTests` (frequência) | PASS (cálculos); real NOT_RUN | `13697e7`, `1d7fb2f`, `d29d2d4` |
| RAM (§5.2) | `SystemMetrics.cs`, `NativeReader.cs` (`ProcessMemory`) | `Memoria_UnidadesEmBytes_EFalhaViraIndisponivel_NaoZero`, `Memoria_LidaPeloMesmoHandle_EFalhaViraNulo` | PASS; real NOT_RUN | `13697e7`, `1d7fb2f` |
| Disco (§5.4) | `SystemMetrics.cs` | `Contadores_DiscoNucleoEPaginacao_ComUnidadesCorretas`, `PrimeiraColetaDeTaxa_SemValor_Indisponivel_ComMotivo`, `PercentualForaDaFaixa_LimitadoOuDescartado` | PASS; real NOT_RUN | `13697e7` |
| CLI doctor/inventory (§12) | `src/KGC.Cli/Commands/*.cs`, `Output/InventoryOutput.cs`, `SensorsOutput.cs` | `CliEndToEndTests` (doctor v2, código 3, intervalos), `InventoryOutputContractTests` (2) | PASS (contrato; fora do Windows) | `13697e7`, `1d7fb2f` |
| Privacidade (§11) | `src/KGC.Application/Inventory/PathPrivacy.cs` | `PathPrivacyTests` (10 casos), `InventoryOutputContractTests` | PASS | `13697e7` |
| Testes reais opt-in | `tests/KGC.IntegrationTests/WindowsReadOnlyTests.cs`, `scripts/test-windows-readonly.ps1` | 4 testes `WindowsReadOnly` | **NOT_RUN** (ignorados com motivo; aparecem como `skipped` na evidência) | `13697e7`, `778abad` |
| Vulnerabilidades (H-08) | `scripts/collect-diagnostics.{sh,ps1}` | `evidence/vulnerable-packages.txt` | Nenhum pacote vulnerável | `778abad` + commit do pacote |
