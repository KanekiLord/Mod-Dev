# Kaguya Game Core — Plano mestre de engenharia e auditoria

**Versão da especificação:** 1.2 | **Destino:** Claude Code | **Idioma da interface e documentação:** português brasileiro

### Registro de decisão da versão 1.1

Em 2026-11-30, o proprietário concedeu autorização após o parecer da Fase 00 Rev. 01. A decisão foi registrada para incorporação das mudanças de arquitetura e avanço à Fase 1 após liberação técnica da Fase 00. O parecer da Rev. 01 permanece vigente até a revisão da entrega corrigida. O trabalho imediato é a Rev. 02 da Fase 00.

Esta versão incorpora os critérios dos achados KGC-001 a KGC-008. A trilha de auditoria e os critérios por achado estão na [pasta da revisão](auditoria/KGC_Fase_00_Rev_01/AUDIT_REPORT.md).

## 0. Ordem de trabalho para o Claude Code

Você é o engenheiro responsável pela implementação do Kaguya Game Core (KGC). Este documento especifica o comportamento e os critérios de aceite do produto. Kaguya (ChatGPT) fará a revisão externa dos arquivos entregues, e o proprietário decidirá quando aprovar as alterações. Não presuma acesso direto entre as duas IAs: o proprietário transportará os pacotes de revisão e o feedback.

1. Leia esta especificação integralmente. Inspecione o diretório de trabalho, ferramentas, SDKs e eventual repositório existente, sem modificar a máquina. Preserve qualquer código existente e instruções locais aplicáveis. Não acesse outros projetos, contas ou diretórios pessoais sem autorização.
2. Crie `CLAUDE.md` com as regras permanentes deste projeto e `docs/ROADMAP.md` com tarefas, dependências e critérios de aceite. Registre dúvidas não bloqueantes como hipóteses; não interrompa o trabalho por detalhes cosméticos.
3. Implemente somente a fase autorizada cujo gate técnico esteja liberado. Consulte a tarefa imediata no §15. Ao finalizar cada fase, compile, execute os testes possíveis, produza um ZIP de revisão e PARE para a auditoria. Não execute otimizações reais no computador do proprietário até autorização específica, mesmo que a implementação esteja pronta.
4. Depois de receber o parecer de Kaguya, registre-o em `docs/reviews/`, corrija os pontos relevantes, teste novamente e entregue nova revisão. Registre a aprovação técnica e a autorização do proprietário como decisões distintas. Corrija os bloqueios antes de avançar. A autorização já registrada para a fase seguinte pode ser aplicada quando o gate técnico for liberado.
5. Use desenvolvimento orientado a testes para comportamento do motor: teste que falha, implementação mínima, teste que passa, refatoração. Preserve evidência quando possível. Não produza testes que apenas repetem o código de produção.
6. Se um teste depender de Windows real, privilégio administrativo, hardware NVIDIA ou um jogo instalado e não puder ser realizado, indique `NOT_RUN` e o motivo. Não invente saída, FPS, captura, compatibilidade, cobertura ou resultado de build.
7. Não instale SDKs, ferramentas, MCPs, plugins, serviços ou dependências de sistema sem aprovação do proprietário. Dependências normais do projeto devem ser explicitadas, versionadas e restauradas de fontes confiáveis; não executar scripts remotos arbitrários. Nenhuma chave de API é necessária.

## 1. Visão do produto

KGC será um gerenciador de recursos e sessões de jogos, com diagnóstico contínuo, otimizações reversíveis e perfis por jogo. Ele precisa ser útil tanto para um computador limitado quanto para máquinas modernas. O sistema deverá reduzir competição por CPU, RAM, GPU e disco quando ela existir; não é capaz de reservar 100% do hardware para um jogo ou garantir aumento de FPS.

**Objetivos:** reduzir stutter e processos concorrentes; melhorar consistência de frametime e responsividade; tornar visível o impacto de cada ação; restaurar o ambiente com segurança; permitir controle manual e automático; funcionar offline. FPS médio não é o único indicador de qualidade.

**Não objetivos:** substituir o kernel ou o escalonador do Windows, alterar o funcionamento de anti-cheats, criar um driver, fazer overclock, fazer limpeza agressiva de RAM, alterar BIOS, modificar arquivos de jogos sem consentimento, ou vender ganhos fictícios. Não implementar IA generativa, serviços em nuvem, telemetria remota ou assinatura no produto inicial.

### 1.1. Ambiente de referência (confirmar por inventário)

- Windows 11 Pro 25H2, x64; compatibilidade inicial planejada para 24H2/25H2 após testes, sem alegar suporte validado antes disso.
- Intel Core i5-10400F (6 núcleos / 12 threads); RAM 16 GB; SSD e HDD.
- NVIDIA GT 1030 2 GB temporária; RTX 2070 8 GB em garantia (informação anterior, não assumir que ainda é o hardware instalado). GPU futura não deve exigir reescrita do motor.
- Minecraft Java com CurseForge e modpacks pesados, incluindo JurassiCouto (Forge 1.20.1); shaders opcionais. Outros jogos Steam, Epic, Xbox e executáveis manuais.
- Histórico de falha de driver e tela piscando: não alterar o driver gráfico automaticamente e não atribuir esse problema a falta de otimização. Inventariar sinais relevantes sem coletar dados pessoais.

## 2. Experiência do usuário e perfis

| Perfil | Ações permitidas por padrão | Restrições |
|---|---|---|
| Diagnóstico | Somente leitura, sensores, sugestões, dry-run | Zero alteração de estado |
| Leve | Prioridade AboveNormal para jogo confirmado, se autorizado | Não fechar aplicativos nem mudar plano de energia automaticamente |
| Gamer | Leve + redução de prioridade/EcoQoS em aplicativos explicitamente autorizados + plano de energia opcional | Ações de segundo plano exigem consentimento específico |
| Extremo | Gamer + pausa de tarefas compatíveis, com consentimento e retomada verificável | Fechamento de aplicativos é sugestão informativa |
| Console | Extremo + interface de biblioteca em tela cheia | Preservar o shell do Windows e permitir retorno imediato ao desktop |

Configuração por jogo e por executável, com regras globais, exceções locais, horários opcionais, botão de pausa, hotkey configurável sem conflito e status claro. Ordem de precedência: proteção do sistema > veto explícito do usuário > perfil do jogo > regras globais > heurísticas. Jogos e aplicações desconhecidos ficam em modo somente leitura até serem cadastrados.

Fluxo: selecionar jogo → ver plano de ações e impacto estimado → confirmar permissões → monitorar sessão → finalizar automaticamente após saída confirmada ou manualmente → apresentar relatório e resultado de restauração. Propostas elegíveis para execução vinculadas a jogo exigem sessão confirmada. Sem cadastro, com jogo encerrado ou com detecção ambígua, apresentar somente diagnóstico e sugestões informativas. Ao executar dois jogos, manter referências às sessões autorizadas por recurso. Definir a regra de conflito entre perfis antes de compartilhar o recurso. Restaurar quando a última referência terminar ou quando o usuário solicitar restauração, observadas as condições do §4.2.

## 3. Arquitetura recomendada

C#/.NET LTS suportado, preferencialmente .NET 10 se disponível e compatível com dependências verificadas; registrar versão exata e justificativa. Interface desktop nativa WPF com MVVM, escolhida inicialmente pela simplicidade e maturidade; WinUI 3 é alternativa se o protótipo comprovar viabilidade. Evitar Electron e WebView como base do aplicativo. Usar `System.Text.Json`, logging estruturado com rotação e armazenamento local; SQLite opcional somente quando histórico justificar a dependência.

Separar o domínio das APIs Windows. A interface jamais deve chamar diretamente uma API de mutação. Um adaptador falso reproduzirá os estados e falhas para testes sem tocar no sistema. Interfaces e nomes a seguir são sugestão técnica; mudanças requerem justificativa em ADR, não autorização para aumentar o escopo.

```text
KaguyaGameCore/
  CLAUDE.md
  README.md
  KaguyaGameCore.sln
  global.json                       # SDK escolhido e política de roll-forward
  Directory.Build.props
  Directory.Packages.props          # quando aplicável
  .gitignore
  src/
    KGC.Domain/                     # entidades, políticas, invariantes
    KGC.Application/                # sessões, orquestração, regras, contratos
    KGC.Platform.Windows/           # P/Invoke, sensores e ações reais
    KGC.Infrastructure/             # persistência, journal, logs, IPC
    KGC.Agent/                      # processo de sessão do usuário, tray/headless
    KGC.Recovery/                   # recuperação independente, CLI
    KGC.Desktop/                    # interface WPF/MVVM
    KGC.Cli/                        # diagnóstico, dry-run, status, exportação
  tests/
    KGC.UnitTests/
    KGC.IntegrationTests/
    KGC.WindowsSmokeTests/
    fixtures/                       # dados sintéticos, sem informações pessoais
  docs/
    ROADMAP.md
    ARCHITECTURE.md
    SAFETY.md
    THREAT_MODEL.md
    API_MATRIX.md
    TEST_PLAN.md
    BENCHMARK_PLAN.md
    CHANGELOG.md
    adr/
    reviews/
  scripts/
    build.ps1
    test.ps1
    export-review.ps1
    collect-diagnostics.ps1         # somente leitura por padrão
  artifacts/                        # ignorar no git; resultados locais
```

Projeto inicial pode conter apenas os módulos necessários à fase vigente; não gerar dezenas de classes vazias. Manter dependências unidirecionais: Desktop/CLI/Agent → Application → Domain; Windows e Infrastructure implementam portas da Application. Recovery deve conseguir executar rollback sem a UI e sem o motor adaptativo.

### 3.1. Contratos mínimos

- `ProcessIdentity`: PID, instante de criação obtido do sistema, caminho normalizado quando acessível, ID de sessão do Windows e proprietário (identificador local protegido). Usar uma comparação de snapshots para correlação e uma verificação estrita para autorização. Antes da chamada mutante, verificar a identidade com o mesmo handle usado para agir e exigir origem, sessão, proprietário e categoria compatíveis. Negar se faltar atributo necessário ou se a categoria continuar sem verificação positiva.
- `IGameDetector`, `IProcessInventory`, `ITelemetryProvider`, `IActionPlanner`, `ISafetyPolicy`, `IActionExecutor`, `IRecoveryJournal`, `IPowerPlanAdapter`, `IClock`, `IConsentStore`.
- `ActionProposal`: ID, alvo, justificativa, estado anterior observado, estado desejado, escopo, risco, pré-condições, necessidade de consentimento/privilégio, capacidade de rollback.
- `ActionOutcome`: `Applied`, `Skipped`, `Unsupported`, `Denied`, `Failed`, `Conflict`, `Restored`, `AlreadyRestored`, `TargetGone`; código de erro, instante, evidência e mensagem compreensível.
- `TelemetrySample`: timestamp monotônico para intervalos + UTC para histórico, origem, unidade, qualidade (`Valid`, `Unavailable`, `Stale`, `Estimated`) e valores. Ausência não equivale a zero.
- `Session`: ID único, jogos ativos, perfil, consentimentos, estado, heartbeat, revisões da configuração, ações aplicadas e pendências.

### 3.2. Execução e privilégios

Primeira versão roda na sessão interativa como usuário normal, com agente leve e CLI. Operações negadas não são motivo para elevar tudo. Se surgir necessidade comprovada de elevação, projetar broker separado e de privilégio mínimo, com UAC explícito, lista fechada de operações, validação de caller e argumentos; nunca expor execução arbitrária de PowerShell ou comandos de administrador. Serviço Windows não deve interagir com UI nem com desktop da sessão 0. Se adotado no futuro, autenticar IPC (named pipes com ACL restritiva, identidade da sessão, protocolo versionado, tamanho limitado de mensagens, proteção contra replay quando pertinente). Nenhum endpoint de rede.

## 4. Segurança e reversibilidade (bloqueadores de release)

### 4.1. Política de proteção

Negar por padrão alterações em processos não autorizados. Proteger processos críticos e protegidos, serviços de sistema, sessão de login, DWM, drivers, antivírus, firewall, Windows Update, criptografia, áudio, rede, acessibilidade, entrada, anti-cheat, o próprio KGC e seus componentes de recuperação. Exemplos: `csrss`, `lsass`, `winlogon`, `services`, `smss`, `svchost`, `System`, `MsMpEng`, `dwm`, `audiodg`. A lista não é exaustiva: identidade e categoria verificadas têm precedência sobre nomes. Processos inacessíveis, elevados, de outros usuários ou sem classificação positiva para a ação permanecem em modo somente leitura. Validar o estado observado e o desejado conforme o tipo de ação e comparar o observado com o snapshot tipado. Para EcoQoS, autorizar apenas a transição dos bits necessários à ação e preservar os demais. Manter Discord, OBS e aplicativos escolhidos em lista de preservação. Não agir automaticamente em processos filhos que não foram verificados.

Proibido na primeira versão: prioridade RealTime ou High automática, desativação de Defender/VBS/HVCI/Firewall/UAC/Windows Update, desabilitar serviços em massa, mexer no pagefile, `EmptyWorkingSet`, purge de standby list, alterações de HPET/timers via bcdedit, alteração de mitigação de segurança, injeção DLL, hooks em jogo, suspensão forçada de processos, encerrar árvore inteira de processos, overclock/undervolt, registry tweaks não documentados, manipulação de drivers e ajustes globais permanentes. Não interferir em jogos com anti-cheat se a compatibilidade não for estabelecida; oferecer diagnóstico somente leitura ou ignorar. Não executar comandos destrutivos como etapa de teste no computador do proprietário.

### 4.2. Journal transacional e rollback

Cada alteração precisa ter implementação de recuperação, pré-condições e teste de falha antes da implementação real. Persistir intenção **antes** de mutar o sistema. Registrar estado anterior e pretendido, alvo, identidade, sessão e timestamp; gravar de forma durável, com flush apropriado, permissões restritivas, versão de schema, validação e proteção contra corrupção. Se não puder gravar, não aplicar. Não confundir backup de configurações com garantia de recuperação do estado interno de aplicativos encerrados.

Fluxo por ação: validar permissão → abrir alvo e verificar identidade → ler estado anterior → persistir intenção (Prepared) → revalidar condições → executar → ler estado real → persistir resultado (Applied/Skipped/Failed/Uncertain). Se houver interrupção entre executar e registrar, Recovery reconcilia intenção pendente. Se uma etapa essencial falhar, bloquear novas alterações e iniciar rollback do lote. Não depender de Dispose, evento de fechamento da janela ou handler de exceção como único mecanismo de recuperação.

Restaurar em ordem inversa e de modo idempotente. Antes de escrever, ler o estado e verificar identidade, versão quando disponível e evidência de que o KGC ainda pode restaurar o recurso. Uma leitura igual ao valor pretendido após `Prepared` sem confirmação pode refletir mudança externa. Mesmo com `Applied`, uma alteração externa pode retornar ao valor aplicado, e APIs com leitura e escrita separadas podem sofrer mudanças entre as chamadas. Documentar por API as garantias contra esses casos. Quando a propriedade do estado for ambígua, registrar conflito, preservar o estado atual e bloquear novas mutações no recurso até resolução. Manter ações automáticas desativadas quando a API e a política do produto não sustentarem as garantias exigidas.

Antes de implementar mutação real, registrar uma tabela de reconciliação para `Prepared` com estado anterior, pretendido ou diferente, perda de confirmação após chamada, read-back inesperado, `Applied` seguido de mudança externa e interrupção da restauração. Documentar limites do armazenamento, critérios de publicação durável e tratamento de cauda incompleta, perda de registros completos e inconsistência verificável. Hash encadeado ajuda na integridade da cadeia presente. A detecção da perda de um sufixo completo exige evidência adicional. Em caso de identidade incompatível ou PID reutilizado, preservar outros processos. Se o plano original deixou de existir, registrar a pendência e preservar a configuração.

Definir o alcance de exclusão por recurso e compartilhar a coordenação entre executor e Recovery. Recursos restritos a uma sessão podem usar exclusão local. Para recursos compartilhados entre sessões, provar exclusão no alcance real antes de habilitar a ação. Serializar escrita e transferência de controle ao Recovery, incluindo retomada quando o escritor falhar.

Estados da sessão: `Idle → Detecting → Planning → AwaitingConsent → Applying → Active → Restoring → Restored`; ramos `Degraded`, `RecoveryRequired`, `Failed`. UI e CLI refletem estado persistido, não suposições. Incluir cancelamento em cada transição segura.

### 4.3. Recuperação após falha

Agente de recuperação independente com heartbeat e timeout conservador, mecanismo de detecção de falha do motor e reconciliador de journals pendentes ao próximo login/abertura. A primeira versão real deve possuir procedimento manual de recuperação e provar recuperação após kill do motor; recuperação automática após reinício só pode ser prometida após instalar (com autorização) e testar um mecanismo de inicialização adequado. Se journal inválido, não adivinhar estado: bloquear mutações, preservar evidência e mostrar instruções. Ações sobre processo que deixou de existir não precisam restaurar a instância morta; alterações de energia/configuração podem persistir e devem ser tratadas separadamente.

O KGC pode sugerir que o usuário feche um aplicativo por conta própria. O executor fica limitado a ações reversíveis e o fechamento direto permanece fora do escopo vigente, pois pode perder estado. Qualquer exceção exige decisão explícita do proprietário e revisão da especificação. Pausas de sincronização exigem integração documentada, consentimento e retorno verificável ao estado anterior.

## 5. Motor de monitoramento e ações

### 5.1. CPU e processos

Inventariar uso total e por núcleo lógico, CPU por processo (delta de tempo de CPU/tempo real normalizado por capacidade lógica), frequência quando disponível, contagem de threads, caminhos, foreground e processos auxiliares. Identificar saturação de um núcleo mesmo quando utilização total for baixa; não inferir automaticamente que é a thread de renderização.

APIs: `GetProcessTimes`, `GetSystemTimes` ou PDH/ETW conforme caso, `GetPriorityClass`, `SetPriorityClass`, `GetProcessInformation`, `SetProcessInformation` com `ProcessPowerThrottling` e `ProcessMemoryPriority`. Aplicar `AboveNormal` no jogo confirmado e `BelowNormal`/EcoQoS nos alvos autorizados somente depois de snapshot e teste. Preservar máscaras de controle/estado de throttling, incluindo bits desconhecidos; usar read-modify-write documentado e verificar o resultado. Negação de acesso é esperada, não fatal.

Afinidade e CPU sets: experimento futuro, desligado por padrão; exigir benchmark e restauração da máscara/configuração original. No i5-10400F não presumir que remover threads SMT melhora Minecraft. Job Objects podem controlar CPU de processos lançados/gerenciados pelo próprio KGC, mas não são apropriados para anexar arbitrariamente aplicativos existentes, pois associação a job pode não ser reversível durante a vida do processo; excluir do MVP e usar só em laboratório ou workloads próprios com contrato explícito. Nunca usar kill-on-job-close em jogos/aplicativos do usuário.

### 5.2. Memória

Medir memória disponível, commit usado/limite, working set privado/total, private bytes e sinais de paginação, distinguindo métricas. Não tratar cache standby como memória desperdiçada nem qualquer page fault como hard fault. Não forçar GC de outro processo, compactação de heap, limpeza de cache do Windows ou despejo de working set. Reduzir prioridade de memória não libera RAM imediatamente e pode causar mais I/O; ação experimental e inicialmente desativada.

Quando houver pressão real e persistente de memória, identificar aplicativos concorrentes e sugerir fechamento manual pelo usuário. Não limitar memória do jogo e não prometer recuperar RAM de aplicativo que não pode ser fechado. O objetivo é reduzir competição e paginação, não maximizar uma barra verde de memória livre.

### 5.3. GPU/VRAM

Descobrir adaptadores e memória dedicada/compartilhada via DXGI e contadores compatíveis do Windows (PDH GPU Engine e GPU Process Memory, quando disponíveis). Associar instâncias corretamente a PID, adaptador/LUID e engine; não somar percentuais de engines de forma que produza utilização falsa. Considerar múltiplas GPUs, GPUs integradas e driver sem sensor. Temperatura/potência/frequência via provedor opcional NVIDIA NVML/NVAPI documentado, com capability probe, fallback e licença verificada; não presumir suporte de GT 1030 ou de qualquer SKU. Não instalar driver nem modificar perfil de energia/clock da GPU automaticamente.

Detectar navegadores, gravação ou overlays com carga gráfica; sugerir que o usuário desative overlays ou feche aplicativos concorrentes. Não prometer prioridade arbitrária de GPU, reserva de VRAM ou controle global de scheduler. Preferência de GPU do Windows (quando aplicável) é configuração por aplicativo, não garantia de prioridade. Se perfil de driver for considerado no futuro, exigir API pública, snapshot e teste específico.

FPS/frametime: integrar PresentMon opcionalmente, com captura externa ETW por processo e versão fixada; verificar suporte e lacunas para OpenGL/Vulkan e Minecraft, sem injeção. Se não houver métrica confiável, exibir N/D e aceitar importação de CSV/benchmark. Nunca derivar FPS de percentual de GPU.

### 5.4. Disco, rede, energia

Disco: taxas de leitura/escrita, latência e fila se disponíveis; mapear disco físico/volume sem assumir que SSD e HDD são iguais. Detectar concorrência e sugerir pausa de tarefas autorizadas; não desativar indexação/serviços ou mudar prioridades de I/O por hacks NT não suportados. Rede: uso agregado e por processo quando fonte confiável permitir; ping opcional com destino informado, sem inferir latência do jogo de ping genérico. Não configurar DNS/TCP/MTU/firewall, QoS global ou bloquear tráfego. Pausar downloads somente por API/controle oficial do aplicativo ou instrução manual.

Energia: listar planos reais, ler plano atual por `PowerGetActiveScheme`, aplicar plano existente por `PowerSetActiveScheme` se autorizado, tratar status e liberar memória alocada conforme documentação; confirmar read-back e atender aos critérios de recuperação e coordenação do §4.2 antes de habilitar a ação. Não criar Ultimate Performance em todas as máquinas, não fixar CPU em 100%, não desativar suspensão global. No laptop usar regras de bateria e temperatura; evitar mudança em bateria por padrão. Se plano de alto desempenho não existir, informar e manter atual. Medir benefício em vez de presumir.

## 6. Motor adaptativo — regras, não IA pesada

Pipeline: coletores → agregação temporal → diagnóstico com confiança → sugestões → SafetyPolicy → consentimento → executor transacional → observação → rollback se necessário. Separar regras de detecção de regras de ação. Começar em shadow mode: mostrar o que faria, sem executar. Só promover regra após testes.

Parâmetros iniciais a validar (não são limites universais): amostragem a cada 1–2 s durante sessão, 5–10 s ocioso, janela de 20–30 s; confirmação persistente por 15 s; cooldown de 30–60 s por ação; histerese e limite de 3 ações automáticas reversíveis a cada 5 minutos, configurável. Não reagir a um único pico, loading screen, mudança de dimensão, minimização ou primeiro minuto de aquecimento. Usar relógio monotônico e política para amostras atrasadas/ausentes. Após cada ação, observar efeitos por janela suficiente antes de aplicar outra ação correlata. Exibir possíveis fechamentos de aplicativos apenas como sugestões informativas.

| Hipótese | Sinais combinados (exemplos) | Ação possível |
|---|---|---|
| CPU concorrente | Núcleo(s) saturado(s), frametime ruim e processo secundário relevante | Reduzir prioridade/EcoQoS autorizado, uma ação por vez |
| GPU limitada | Engine relevante perto do limite e frametime elevado | Identificar concorrente GPU ou sugerir ajuste gráfico; não mexer em clocks |
| Pressão de RAM | Memória disponível baixa + commit/paginação persistente | Sugerir fechar aplicativo específico; não purgar RAM |
| I/O concorrente | Latência/fila alta + processo secundário ativo | Sugerir pausa suportada; distinguir geração de chunks |
| Térmico | Sensor válido + sinal de throttling/temperatura alta conforme hardware | Suspender novas otimizações, sugerir diagnóstico; não desligar proteção térmica |
| Sem evidência suficiente | Métricas ausentes, FPS capado, VSync, sessão minimizada | Manter estado/diagnóstico; não aplicar ajuste |

Comparar janelas equivalentes e marcar fatores de confusão. Se houver regressão consistente após ação, restaurá-la quando seguro, registrar motivo e colocar regra em cooldown. Não usar métrica isolada para alegar causalidade. Permitir desligar automação imediatamente, visualizar fila, ações e razões. Medir custo do próprio KGC; desativar coletores caros automaticamente de forma observável.

## 7. Detecção de jogos e perfis

Cadastro manual de executável e caminho é o primeiro caminho confiável. Depois: Steam (manifestos locais documentados/formatos verificáveis), Epic (manifestos locais quando disponíveis), launchers Minecraft e seleção manual para Xbox/Store. Não extrair credenciais, tokens ou dados de conta. Não baixar listas de jogos automaticamente. Detectar início e fim via eventos de processo apropriados com reconciliação periódica; fallback por polling moderado. Correlacionar árvore, janela e identidade do processo, com debounce para launchers, reinício e troca de fullscreen. Não tratar todo `java.exe` ou `javaw.exe` como Minecraft. Não usar janela em foco como único critério: Alt+Tab não termina sessão.

Perfis em JSON com versão, ID, identidade do jogo, prioridade, exceções, consentimentos por tipo/alvo, plano de energia opcional, telemetria, limiares e rollback. Validar schema, impedir caminho arbitrário para scripts e importação de configurações perigosas. Import/export não concede privilégios automaticamente. Exemplo de perfil (ilustrativo):

```json
{
  "schemaVersion": 1,
  "id": "minecraft-jurassicouto",
  "displayName": "Minecraft — JurassiCouto",
  "mode": "Gamer",
  "autoActivate": false,
  "gamePriority": "AboveNormal",
  "powerPlanGuid": null,
  "allowedBackgroundActions": [],
  "protectedApps": ["Discord", "OBS"],
  "adaptiveActionsEnabled": false
}
```

## 8. Módulo Minecraft (especialização opcional)

### 8.1. Descoberta e privacidade

Identificar processo por combinação de Java, caminho da instância, árvore do launcher e indicadores de linha de comando estritamente necessários. Não armazenar linha de comando bruta: argumentos podem conter access tokens, UUID, nome de usuário, caminhos pessoais ou credenciais. Redigir antes de gravar/exportar. Compatibilidade inicial CurseForge e perfil manual; adicionar Prism, oficial e outros após validação. Uma instância pode usar Java diferente de outra; identificar versão efetiva e não alterar todas.

### 8.2. JVM, RAM e desempenho

Detectar `-Xmx`, `-Xms`, versão de Java, tipo de GC e argumentos em leitura. Para Forge 1.20.1, considerar Java 17 conforme requisitos da instância/modloader, não instalar automaticamente. Em máquina de 16 GB, sugerir experimentos controlados, por exemplo 6, 8 e 10 GB se o modpack inicializar e houver margem para SO, drivers, memória nativa e demais apps. Nenhum valor é padrão universal. Heap máximo não representa consumo total do processo, e aumentar heap pode piorar paginação. Não alterar argumento do launcher ou arquivo de instância sem aprovação e backup; alterações ocorrem antes de iniciar o jogo e não em JVM já rodando. Evitar conjuntos universais de flags ou alterar GC sem benchmark.

Métricas desejadas: tempo de abertura, FPS, p95/p99 frametime, pausas de GC quando logs opcionais habilitados, heap, RAM total do processo, VRAM, TPS/MSPT do servidor integrado/dedicado quando disponíveis, tempo de chunks. Não prometer TPS via Windows: depende de integração no jogo, relatório Spark ou outro provedor validado. Pode importar relatórios Spark e logs previamente selecionados, sem uploads externos por padrão. Separar lag de servidor, render, GC, geração de chunks e driver. Fase futura: pequeno mod complementar opcional Forge 1.20.1 com exportação local limitada, sem acesso externo e sem alteração de gameplay; avaliar se a necessidade justifica manter outro projeto.

### 8.3. Benchmark específico para JurassiCouto

Usar cópia de mundo de teste, mesma versão de mods, seed/cenário, shader, resolução, render distance, simulation distance, VSync e limite de FPS; não modificar saves reais. Repetir percurso/câmera, comparar chunks pré-gerados e geração nova como cenários separados. Testar sem shader e com shader idêntico. Registrar versão do Java, Xmx, driver e hardware real. Não comparar GT 1030 com RTX 2070 como ganho do KGC. Recomendar configurações sem aplicá-las; reduzir gráficos é escolha do usuário, não prova de otimização do Windows.

## 9. Interface e operação

Tema escuro, paleta roxo/grafite com acentos discretos e tema claro opcional; ícones simples, tipografia legível, animações limitadas, contraste e suporte de teclado. A UI não pode aumentar significativamente a carga gráfica. Evitar polling independente em cada componente; usar snapshot agregado. Fechar janela deve preservar controle de sessão pelo agente quando autorizado, ou oferecer restaurar e sair.

Telas:
- Dashboard: CPU por núcleo, RAM/commit, GPU/VRAM por adaptador, disco, temperatura quando disponível, jogo, modo, estado da sessão; métricas N/D explicitamente.
- Biblioteca: jogos detectados, cadastro, perfis, iniciar pelo launcher quando houver método suportado.
- Otimização: propostas, ações realizadas, economia estimada distinguida de medição, explicações, consentimento e botões aplicar/cancelar/restaurar.
- Processos: ranking por carga e classificação de segurança, caminhos abreviados, permissões e sugestões informativas.
- Benchmarks: comparação A/B, gráficos de frametime e percentis, exportação CSV/JSON e fatores de confusão.
- Minecraft: instância, JVM, RAM, logs e métricas do jogo disponíveis.
- Configurações: automação, exceções, inicialização opcional, idioma, retenção de logs, diagnósticos e recuperação.
- Console (posterior): biblioteca fullscreen, retorno imediato ao desktop, sem substituir shell.

Ações sempre mostram resultado real: não usar indicador verde para ação apenas planejada. Botão emergencial `Restaurar agora` chama o reconciliador, bloqueia novas ações e apresenta conflitos remanescentes. Incluir CLI com contratos estáveis: `doctor`, `inventory`, `plan --dry-run`, `status`, `restore`, `export-review`. Comandos de alteração real exigem flags/consentimento apropriados; dry-run não chama adaptadores mutantes.

## 10. Testes, medição e critérios de aceite

Testes unitários: proteção de processos, precedência, identidade/PID reutilizado, amostras ausentes, normalização, histerese/cooldown, consentimento expirado, planejamento dry-run, cálculo de métricas, transições de sessão e conflitos. Testes de integração com adaptadores falsos: erro após intenção, falha após mutação antes de commit, crash no rollback, rollback repetido, journal truncado/corrompido, falta de espaço, concorrência, alterações manuais, dois jogos, alvo desaparecido, privilégio insuficiente, perda de sensores e desligamento. Testar IPC com caller não autorizado se existir. Fixture sintética não comprova comportamento real do Windows.

Smoke tests Windows (somente autorizados e inicialmente VM): criar processo descartável próprio, ler/aplicar/restaurar prioridade e EcoQoS suportado; nunca usar processo crítico como alvo. Testar execução sem admin, kill do motor, reinício do Windows, logout, sleep/resume, retirada de GPU/provedor indisponível, pasta sem permissão. Teste de plano de energia real somente com autorização separada e captura prévia. Verificar rollback pós-crash e ausência de mutações no modo diagnóstico. Não executar `dotnet test` de smoke tests mutantes por padrão; marcar categoria e opt-in separado.

### 10.1. Protocolo A/B

- A: Windows normal com Modo de Jogo nativo no mesmo estado em ambos os cenários; B: mesmas condições + KGC. Opcional C: KGC somente diagnóstico para medir overhead. Comparar também cada ação isolada antes de habilitar adaptação.
- Pelo menos 3 repetições pareadas por configuração (preferível 5), alternar ordem A/B para reduzir efeitos de cache e temperatura; aquecimento fixo e cenário de 3–5 minutos como ponto de partida. Registrar horários, versões, hardware, ambiente, apps concorrentes e configurações. Descartes precisam de justificativa pré-definida, nunca por resultado ruim.
- Métricas: FPS médio (frames/tempo), mediana/p95/p99 de frametime em ms, contagem de stutters com limiar declarado, RAM disponível/commit, CPU/GPU, disco, overhead e temperatura quando disponível. Se usar 1% low, declarar definição e metodologia (por exemplo, inverso da média do 1% de frametimes mais lentos), não confundir com p99. Menor frametime é melhor.
- Exportar amostras brutas e resumo, mediana das rodadas e dispersão; registrar inconclusivo se ruído superar efeito. Sem prometer ganhos de FPS; otimizações sem ganho devem ser desativadas por padrão ou removidas. Resultados sintéticos marcados como tal.

### 10.2. Metas provisórias de desempenho do KGC

Medir agente + UI + coletores, não apenas executável principal. Alvo inicial a validar na máquina de referência: agente ocioso abaixo de 1% médio de CPU total e 80 MB de working set privado; sessão headless abaixo de 2% médio e 150 MB; UI aberta abaixo de 250 MB de working set privado agregado como meta de projeto. Captura pesada de benchmark pode ter orçamento distinto, sempre informado. Estabelecer linha de base e orçamentos de GPU, VRAM e armazenamento por cenário antes dos gates que introduzam coletores persistentes ou UI. Incluir processos auxiliares, memória dedicada e compartilhada por adaptador, volume persistido, escrita e latência de flush. Registrar separadamente ocioso, sessão headless, UI e benchmark. Estes são objetivos, não resultados medidos. Se ultrapassados, explicar, perfilar e ajustar arquitetura antes do release. Não esconder consumo movendo-o para processos filhos. Nenhuma melhoria justifica regressão de segurança ou estabilidade.

Aceite obrigatório para ações reais: 100% dos testes de segurança relevantes executados e aprovados no ambiente pertinente, nenhuma falha crítica conhecida, rollback testado, identidade verificada, consentimento, logs e teste de regressão. Testes não executados ficam explicitamente pendentes e impedem alegar aprovação daquela funcionalidade. Cobertura de código é auxiliar, não substitui casos de risco.

## 11. Segurança de distribuição e dados

Sem segredos, login, coleta de dados remota, auto-update silencioso ou execução de código baixado. Fixar versões de dependências; usar fontes oficiais, inventário de licenças e verificação de vulnerabilidades quando ferramenta disponível. Produzir SBOM ou lista de dependências e licenças; documentar binários externos, versões e checksums. Não incorporar binários de terceiros sem licença de redistribuição. Dados locais em diretório por usuário com ACL adequada; não usar pasta de projeto como armazenamento de journals reais. Logs com rotação e retenção configurável, sem tokens, argumentos completos, caminhos pessoais, identificadores desnecessários ou conteúdo de arquivos. Exportação de diagnóstico deve permitir prévia/redação. Instalador e assinatura de código são fase posterior; não alegar assinatura sem certificado legítimo. Desinstalação deve restaurar sessões pendentes primeiro, remover tarefas/serviços criados pelo KGC e preservar dados somente por escolha.

## 12. Roadmap com gates de auditoria

| Fase | Escopo obrigatório | Gate antes de avançar |
|---|---|---|
| 0 — Fundação | Inventário de ambiente, ADRs, threat model, skeleton compilável, contratos iniciais, testes de exemplo, scripts de build/test/export, roadmap | Build/test reais ou impedimentos explícitos; nenhuma mutação no SO |
| 1 — Diagnóstico | Inventário somente leitura, identidade, sensores CPU/RAM/disco, detecção manual de jogo, CLI doctor/inventory, fixtures | Prova de zero mutação, unidades corretas, falhas tratadas |
| 2 — Segurança | SafetyPolicy, consentimento, planner dry-run, journal, máquina de estados, recovery em ambiente simulado, testes de falhas | Aprovação do rollback e journal; nenhum otimizador real ainda |
| 3 — CPU e energia | Adaptadores prioridade/EcoQoS, plano de energia opcional, recovery independente, testes reais autorizados de processo descartável | Rollback/crash test no Windows, evidência de read-back, sem falhas críticas |
| 4 — Telemetria avançada | GPU/VRAM, ETW/PresentMon opcional, métricas e benchmark CSV, dashboard inicial | Capabilities corretas, N/D honesto, custo medido |
| 5 — UI e sessões | WPF/MVVM, tray, biblioteca, perfis, regras de múltiplos jogos, relatório de sessão | Usabilidade, saída/rollback, proteção contra ações concorrentes |
| 6 — Adaptação | Shadow mode, regras, histerese, cooldown, avaliação e rollback; ações reversíveis de memória somente por consentimento específico, fechamento como sugestão | Replay de fixtures, A/B e validação real, sem regressão |
| 7 — Minecraft | CurseForge/manual, JVM e logs redigidos, benchmark JurassiCouto, importação de métricas | Teste com instância real autorizada, nenhum save modificado |
| 8 — Extremo/Console | Integrações cooperativas reversíveis, biblioteca fullscreen, revisão de recursos experimentais | Consentimentos e limites claros; não substituir Explorer |
| 9 — Release | Hardening, instalador/desinstalador, licenças, documentação, recuperação, matriz de compatibilidade | Auditoria final, aprovação do proprietário e testes pendentes resolvidos |

Não colocar alterações reais na Fase 0–2. Se Fase 3 estiver pronta mas não autorizada a testar Windows, entregar implementação com testes simulados e status bloqueado para validação real. É preferível uma entrega menor verificável a uma fase cheia de placeholders.

## 13. Protocolo de entrega para revisão por Kaguya

Ao fim de cada fase (e após correções), criar `KGC_Fase_XX_Rev_YY.zip` em `artifacts/review/`, contendo uma cópia completa dos fontes necessários para reconstruir o projeto, não apenas arquivos alterados. Manter caminhos relativos e um único diretório raiz. O ZIP deve ser produzido pelo Claude Code na máquina do proprietário e enviado manualmente ao ChatGPT. Não incluir ZIPs anteriores, `.git/`, `.vs/`, `bin/`, `obj/`, caches, instalações SDK, dumps, mundos Minecraft, logs brutos com segredos, arquivos de outros projetos, dados de contas ou executáveis desnecessários. Se precisar compartilhar um binário para teste, entregar separadamente, com hash e origem, não misturar com revisão de código.

Conteúdo obrigatório de cada revisão:

```text
KGC_Fase_XX_Rev_YY/
  src/ tests/ docs/ scripts/ ...     # fontes completos da revisão
  REVIEW_SUMMARY.md                 # estado e decisões da fase
  REVIEW_MANIFEST.json              # arquivos, SHA-256, versão, commit se houver
  REVIEW_TREE.txt                   # árvore de arquivos incluídos
  evidence/
    build.log                       # saída real, sanitizada
    test.log                        # saída real, sanitizada
    test-results.trx                # quando produzido, sanitizado
    environment.json                # SDK, OS, hardware relevantes e redigidos
    benchmark.csv                   # apenas se medido; opcional
    screenshots/                    # apenas UI existente e sem dados pessoais
  changes/
    diff.patch                      # diff da revisão anterior quando disponível
    changed-files.txt
```

`REVIEW_SUMMARY.md` deve incluir: fase/revisão, objetivo, commit base/atual quando houver, arquivos relevantes e por quê, APIs utilizadas e links oficiais, dependências novas, decisões/ADRs, riscos, mudanças de estado no SO que a versão pode fazer, consentimentos, comandos reais executados, resultado exato de build/test, testes não realizados com motivo, funcionalidades implementadas vs. incompletas, instruções de reprodução, recuperação, questões para Kaguya e próximos passos ainda não autorizados. Listar claramente tudo que foi implementado mas não validado. Se não houver git, declarar e usar manifesto/diffs por hash quando viável.

`REVIEW_MANIFEST.json`: schemaVersion, phase, revision, projectVersion, createdUtc, commit (ou null), files[{path,size,sha256}], testSummary, excludedCategories. O manifesto não deve tentar incluir hash de si mesmo. Produzir também SHA-256 externo do ZIP para transporte. `export-review.ps1` deve copiar apenas diretórios/arquivos permitidos, validar caminhos, excluir links/reparse points suspeitos e dados sensíveis, sanitizar evidências, preservar código e gerar ZIP com caminhos relativos. Não remover silenciosamente arquivos indispensáveis ao build; reportar exclusões. Aplicar os mesmos critérios de privacidade ao resumo, aos nomes de arquivos, ao histórico do diff e às evidências. Quando o diff não puder ser validado, registrar sua exclusão e usar lista permitida e manifesto por hash. Imagens exigem seleção e prévia explícitas e avaliação de metadados. Validar XML/JUnit e JSON/CTRF com parser após redação, de modo a preservar estrutura e resultados. Impor limites agregados de arquivos e bytes na leitura e validar a saída parcial antes da publicação. Conferir integridade e conteúdo do ZIP antes de declarar entrega. Proibir empacotar o disco inteiro ou perfis do usuário. Se o ZIP superar o limite de upload, dividir por conjuntos lógicos e fornecer manifesto comum; não omitir fonte sem aviso.

### 13.1. Modelo de retorno do Claude Code ao proprietário

```
FASE: 00 | REVISÃO: 01
STATUS: READY_FOR_REVIEW / BLOCKED / INCOMPLETE
BUILD: PASS / FAIL / NOT_RUN (motivo e comando)
TESTES: <executados, passaram, falharam, não executados>
MUTAÇÕES REAIS NO WINDOWS: nenhuma / lista autorizada
RISCOS E PENDÊNCIAS: ...
ARQUIVO: <caminho local real do ZIP>
SHA-256: ...
PRÓXIMO PASSO: aguardar auditoria de Kaguya antes de avançar.
```

### 13.2. Ciclo de revisão

Kaguya revisará segurança, arquitetura, P/Invoke e recursos nativos, erros, concorrência, persistência, testes, uso de recursos, regressões e aderência ao roadmap. Classificar achados como P0 (crítico), P1 (grave), P2 (moderado) ou P3 (melhoria), com arquivo/linha, cenário, recomendação e teste exigido. Classificar cada entrega como APROVADA, APROVADA COM RESSALVAS, REPROVADA ou BLOQUEADA POR FALTA DE EVIDÊNCIAS. O avanço exige liberação técnica da entrega e autorização do proprietário, registradas separadamente. Uma revisão estática não substitui execução no Windows real. Claude deve manter rastreabilidade das correções (ID do achado, commit, teste, evidência). Não precisa repetir funcionalidades prontas a cada fase, mas envia snapshot completo para permitir auditoria de regressões.

## 14. Referências técnicas a verificar antes de implementar

Referências oficiais para orientar a primeira implementação; registrar versão, limitações, licenças e resultado de capability probes na matriz `docs/API_MATRIX.md`. Não presumir que um método documentado é seguro para todos os processos.

- Microsoft — SetProcessInformation: https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessinformation
- Microsoft — GetProcessInformation: https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocessinformation
- Microsoft — SetPriorityClass: https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setpriorityclass
- Microsoft — Quality of Service/EcoQoS: https://learn.microsoft.com/en-us/windows/win32/procthread/quality-of-service
- Microsoft — Job Objects: https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects
- Microsoft — gerenciamento de planos de energia: https://learn.microsoft.com/en-us/windows/win32/power/managing-power-schemes
- PresentMon — repositório oficial: https://github.com/GameTechDev/PresentMon (verificar versão atual, suporte OpenGL e método de integração)
- Documentação dos sensores DXGI/PDH, ETW, NVML e do runtime escolhido: localizar fontes oficiais na fase correspondente; evitar bibliotecas não mantidas e APIs não documentadas.

## 15. Tarefa imediata — Fase 1, diagnóstico somente leitura

Em 2026-12-03, a Fase 00 Rev. 03 recebeu **APROVADA COM RESSALVAS**. A Fase 1 está tecnicamente liberada com a autorização do proprietário já registrada em 2026-11-30. A versão 1.2 atualiza a tarefa imediata e registra a liberação. Os requisitos técnicos da versão 1.1 continuam vigentes.

Claude Code, implemente o inventário somente leitura, a identidade verificada, a detecção manual e os sensores CPU/RAM/disco previstos no §12. Siga os critérios do [parecer da Rev. 03](auditoria/KGC_Fase_00_Rev_03/AUDIT_REPORT.md) e trate as ressalvas no [plano de correção](auditoria/KGC_Fase_00_Rev_03/CLAUDE_CORRECTION_PLAN.md). Documente o que foi medido, o que depende do Windows e o que permanece simulado. Ao concluir, entregue `KGC_Fase_01_Rev_01.zip` e o SHA-256 externo para nova auditoria.

As decisões D-01, D-02 e D-03 seguem abertas. Provas de journal/Recovery, testes mutantes e qualquer mudança de escopo permanecem subordinados aos gates das fases respectivas. O avanço após a Fase 1 depende de nova liberação técnica e autorização do proprietário.
