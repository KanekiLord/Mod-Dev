# CLAUDE.md — Regras permanentes do Kaguya Game Core (KGC)

Este arquivo vale para qualquer sessão do Claude Code neste diretório. A especificação de origem é o
"Kaguya Game Core — Plano mestre de engenharia e auditoria" v1.0 (fornecido pelo proprietário; não versionado
aqui). Em caso de conflito, a especificação e as decisões do proprietário prevalecem; registrar o conflito em
`docs/HYPOTHESES.md`.

## Papéis

- **Claude Code**: engenheiro responsável — implementa, compila, testa, documenta e corrige.
- **Kaguya (ChatGPT)**: arquitetura, auditoria e revisão externa. Não há canal direto entre as IAs:
  o proprietário transporta pacotes e pareceres.
- **Proprietário**: único que aprova fases e autoriza qualquer ação real no Windows.
- Nunca declarar aprovação em nome de Kaguya ou do proprietário.

## Fluxo de fase (obrigatório)

1. Implementar **somente a fase autorizada** (estado atual: ver `docs/ROADMAP.md`).
2. TDD para comportamento do motor: teste que falha → implementação mínima → teste passa → refatorar.
   Não escrever testes que apenas repetem o código de produção.
3. Ao fim da fase: `scripts/build.*`, `scripts/test.*`, `scripts/collect-diagnostics.*`,
   escrever `docs/reviews/Fase_XX_Rev_YY/REVIEW_SUMMARY.md`, commitar, `scripts/export-review.*`.
4. **PARAR** e aguardar parecer. Registrar o parecer em `docs/reviews/`, corrigir com rastreabilidade
   (ID do achado → commit → teste → evidência) e entregar nova revisão. Revisões entregues nunca são sobrescritas.

## Honestidade de resultados

- Nunca inventar saída, FPS, captura, compatibilidade, cobertura ou resultado de build/teste.
- Teste que depende de Windows real, administrador, NVIDIA ou jogo instalado e não foi executado: `NOT_RUN` + motivo.
- Fixture sintética não comprova comportamento real do Windows: sempre rotular como sintética.
- Listar explicitamente tudo que foi implementado mas não validado.

## Segurança (bloqueadores)

- Nenhuma mutação real no Windows nas Fases 0–2. A partir da Fase 3, somente com autorização específica do
  proprietário, primeiro em VM e em processo descartável próprio.
- Negação por padrão. Precedência: proteção do sistema > veto do usuário > perfil do jogo > regras globais > heurísticas.
- Nomes de processo só podem **acrescentar** negações; autorização exige identidade verificada (PID + instante de
  criação + caminho) e caminho exato autorizado.
- Proibido (primeira versão): prioridade High/RealTime automática, desativar Defender/VBS/HVCI/Firewall/UAC/Windows Update,
  desabilitar serviços em massa, pagefile, `EmptyWorkingSet`, purge de standby, bcdedit/HPET, mitigação de segurança,
  injeção de DLL, hooks, suspensão forçada, encerrar árvore de processos, overclock/undervolt, tweaks de registro não
  documentados, drivers, ajustes globais permanentes, interferência em anti-cheat.
- Journal: persistir intenção **antes** de mutar; se não puder gravar, não aplicar. Compare-and-restore na ordem inversa.
- A UI e a CLI nunca chamam porta mutante diretamente; dry-run nunca constrói adaptador mutante.

## Ambiente e dependências

- Não instalar SDKs, ferramentas, MCPs, plugins, serviços ou dependências de sistema sem aprovação do proprietário.
- Dependências do projeto: versões fixadas em `Directory.Packages.props`, `packages.lock.json` versionados, fonte única
  nuget.org (`NuGet.config`), registro em `docs/DEPENDENCIES.md` com licença. Nenhum script remoto arbitrário.
- Nenhuma chave de API, telemetria remota, endpoint de rede, login ou auto-update.
- Não acessar outros projetos, contas ou diretórios pessoais sem autorização.

## Privacidade

- Não registrar linha de comando bruta, tokens, nomes de usuário, nomes de máquina, caminhos pessoais ou números de série.
- Fontes e fixtures não podem conter dados pessoais; o empacotador bloqueia a geração se encontrar.
- Evidências são sanitizadas pelo empacotador; revisar `evidence/` antes de entregar.

## Convenções técnicas

- .NET 10 (SDK conforme `global.json`), C# `latest`, `Nullable` habilitado, avisos como erros, analisadores `latest-recommended`.
- Camadas: `Cli/Agent/Desktop → Application → Domain`; `Infrastructure`/`Platform.Windows` implementam portas da Application.
  Domain sem I/O e sem P/Invoke. Testes de arquitetura em `tests/KGC.UnitTests/Architecture` protegem essas regras.
- Interface, mensagens e documentação em **português brasileiro**; identificadores de código em inglês.
- Mudança de arquitetura ou contrato exige ADR em `docs/adr/` (não é autorização para aumentar escopo).
- Manter `docs/CHANGELOG.md` e `docs/ROADMAP.md` atualizados a cada revisão.
- Não criar dezenas de classes vazias: só o necessário à fase vigente.

## Comandos

```bash
scripts/build.sh 00 01      # ou ./scripts/build.ps1 -Phase 00 -Revision 01 no Windows
scripts/test.sh 00 01
scripts/collect-diagnostics.sh 00 01
scripts/export-review.sh 00 01 <commit-base>
dotnet run --project src/KGC.Cli -- doctor
dotnet run --project src/KGC.Cli -- plan --dry-run --snapshot tests/fixtures/snapshot-sessao-minecraft.json --profile tests/fixtures/profile-minecraft-gamer.json
```
