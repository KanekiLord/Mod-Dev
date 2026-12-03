# Amostra de relatórios do xUnit (KGC-011)

Projeto **fora da solução**, nunca executado pelos scripts de build/teste. Gera relatórios reais do xUnit v3 4.0.3 com
três casos de resultado conhecido — 1 aprovado, 1 **reprovado intencionalmente** e 1 **ignorado** — usados como fixture do
validador de relatórios do empacotador (`tests/fixtures/reports/xunit-amostra/`).

Geração (2026-12-03, .NET SDK 10.0.404, contêiner Linux da Fase 0):

```bash
dotnet build tests/fixtures/xunit-report-sample -c Release
dotnet test --project tests/fixtures/xunit-report-sample/XunitReportSample.csproj -c Release --no-build \
  --results-directory <dir> --report-xunit-ctrf --report-xunit-ctrf-filename sample.ctrf.json \
  --report-xunit-junit --report-xunit-junit-filename sample.junit.xml
```

Resultado observado: `total: 3, failed: 1, succeeded: 1, skipped: 1` (código de saída diferente de zero, esperado).

Única edição feita nos arquivos gerados: o caminho absoluto do checkout no contêiner foi substituído por
`C:/KGC-Fixture/KaguyaGameCore` (sem dados pessoais e sem caracteres especiais XML). Estrutura, contagens e demais campos
são os produzidos pelo xUnit.
