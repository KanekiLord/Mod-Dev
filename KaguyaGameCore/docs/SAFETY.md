# Segurança e reversibilidade

Requisitos desta página são **bloqueadores de release** (plano mestre, seção 4). Estado de implementação indicado em cada item.

## 1. Mutações que a versão atual pode fazer no sistema operacional

**Nenhuma.** A Fase 0 não contém P/Invoke, não referencia `System.Diagnostics.Process`, registro ou serviços, e não
implementa nenhuma porta mutante — verificado por `ArchitectureTests`. Arquivos gravados:

- `artifacts/` (scripts de build/teste/exportação), ignorado pelo git;
- diretório temporário do sistema, apenas durante testes (criado e removido pelo próprio teste);
- `bin/` e `obj/` (compilação).

`kgc doctor` lê apenas informações do runtime. `kgc plan --dry-run` lê dois arquivos JSON informados pelo usuário.

## 2. Política de proteção (`DefaultSafetyPolicy`) — implementada na Fase 0

Negação por padrão. Ordem de avaliação = precedência do plano mestre:

1. **Proteção do sistema** (não pode ser sobrescrita por nada):
   alvo ausente; identidade divergente (PID reutilizado); componente do KGC (identidade, categoria ou nome);
   categoria verificada protegida (CriticalSystem, SystemService, Security, Driver, AntiCheat, Accessibility, Input,
   Audio, Network); nome protegido (catálogo não exaustivo, também aplicado ao nome do arquivo do caminho);
   sessão 0 ou outra sessão; proprietário diferente do usuário atual (inclui desconhecido); processo elevado ou
   com elevação indeterminada; acesso sem `PROCESS_SET_INFORMATION`; estado proibido (High, RealTime, Idle,
   estado incompatível com a ação); ações não habilitadas (encerrar aplicativo).
2. **Veto explícito do usuário** (nome normalizado ou caminho) e **lista de preservação** (Discord e OBS por padrão,
   mais `protectedApps` do perfil).
3. **Perfil do jogo**: modo Diagnóstico nega tudo; Leve só permite AboveNormal no jogo confirmado; Gamer+ permite
   BelowNormal/EcoQoS somente em caminhos exatos autorizados; anti-cheat `Unknown` ou `Present` bloqueia ações no jogo;
   estado anterior desconhecido bloqueia (não haveria como restaurar).
4. Regras globais e heurísticas: ainda não existem (Fases 5–6).

Princípios:

- **Nomes só negam.** Um `javaw.exe` qualquer não é o Minecraft; um executável chamado "jogo.exe" não ganha nada.
- **Autorização = identidade + caminho exato.** O jogo precisa ser a instância confirmada pelo detector; segundo plano
  precisa de regra por caminho absoluto com a ação exata.
- Permissão da política **nunca dispensa consentimento** (`RequiresConsent = true` sempre).
- A política deve ser **reavaliada imediatamente antes de cada execução real** (Fase 2+).

## 3. Proibições da primeira versão (seção 4.1)

Prioridade RealTime/High automática; desativar Defender/VBS/HVCI/Firewall/UAC/Windows Update; desabilitar serviços em
massa; pagefile; `EmptyWorkingSet`; purge de standby list; bcdedit/HPET/timers; mitigação de segurança; injeção de DLL;
hooks em jogo; suspensão forçada; encerrar árvore de processos; overclock/undervolt; tweaks de registro não documentados;
drivers; ajustes globais permanentes; interferir em anti-cheat; comandos destrutivos como teste na máquina do proprietário.
Afinidade/CPU sets, Job Objects e prioridade de memória: experimentais, desligados, fora do MVP.

## 4. Journal transacional e rollback — projetado (ADR 0005), implementação na Fase 2

Por ação: validar permissão → abrir alvo e verificar identidade → ler estado anterior → **persistir intenção
(`Prepared`)** → revalidar → executar → read-back → persistir resultado. Se a gravação falhar, não aplicar.
Interrupção entre executar e registrar → `Uncertain`, reconciliado pelo Recovery. Falha essencial → bloquear novas
alterações e reverter o lote. Rollback em ordem inversa, compare-and-restore, idempotente; conflito preserva o estado
novo. Não depender de `Dispose`, fechamento de janela ou handler de exceção como único mecanismo.

O adaptador falso (`FakeProcessSystem`) já fixa o contrato esperado do executor: PID reutilizado → `TargetGone`
sem tocar em outro processo; acesso negado → `Denied` (resultado, não exceção); alteração posterior por terceiros →
`Conflict` preservando o estado; rollback repetido → `AlreadyRestored`.

## 5. Recuperação após falha — projetado, implementação na Fase 3

Recovery independente com heartbeat e timeout conservador, reconciliador de journals pendentes no próximo login/abertura.
Primeira versão real: procedimento manual de recuperação + prova de recuperação após kill do motor. Recuperação
automática após reinício só será prometida após instalar (com autorização) e testar um mecanismo de inicialização.
Journal inválido → bloquear mutações, preservar evidência, mostrar instruções; nunca adivinhar estado.

## 6. Procedimento de recuperação da Fase 0

Não há o que recuperar: nenhuma alteração de estado do sistema é feita. Para remover tudo o que a Fase 0 gera:
apagar `artifacts/`, `bin/` e `obj/` do projeto. O .NET SDK usado no ambiente de desenvolvimento em nuvem foi extraído
em `~/.dotnet` do contêiner efêmero (ADR 0008) e não existe na máquina do proprietário.
