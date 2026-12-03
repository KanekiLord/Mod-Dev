# Modelo de ameaças

Versão: Fase 0 Rev 03 (revisado após as auditorias das Revs 01 e 02). Metodologia: STRIDE por fronteira de confiança, com foco em **dano acidental** (o KGC alterar o
sistema errado) tanto quanto em adversários. Revisar a cada fase que adicione fronteira nova.

## Ativos

1. Estabilidade e segurança do Windows do usuário (processos críticos, segurança, energia, drivers).
2. Estado de trabalho do usuário em aplicativos (documentos, sessões, downloads).
3. Saves, mundos e instâncias de jogos (Minecraft/JurassiCouto).
4. Dados pessoais: nome de usuário, caminhos, linha de comando (tokens de launcher), identificadores de hardware.
5. Integridade do journal de recuperação.
6. Confiança nas medições (não vender ganho fictício).

## Fronteiras de confiança

| # | Fronteira | Existe na Fase 0? |
|---|---|---|
| F1 | Arquivos de entrada (perfis, fixtures, futuros imports) → KGC | Sim |
| F2 | KGC → APIs do Windows (leitura) | Não (Fase 1) |
| F3 | KGC → APIs do Windows (mutação) | Não (Fase 3) |
| F4 | Journal/dados locais em disco ↔ KGC/Recovery | Não (Fase 2) |
| F5 | IPC entre UI/CLI/Agent/Recovery | Não (Fase 3+) |
| F6 | Evidências/pacote de revisão → terceiros (Kaguya) | Sim |
| F7 | Dependências NuGet → build | Sim |
| F8 | Broker elevado (se um dia for necessário) | Não; só com ADR e necessidade comprovada |

## Ameaças e mitigações

| ID | STRIDE | Ameaça | Mitigação | Estado |
|---|---|---|---|---|
| T01 | Tampering | Perfil importado autoriza ação perigosa (High/RealTime, alvo protegido, script) | Leitor estrito: schema versionado, campos desconhecidos rejeitados, enum só texto, High/RealTime rejeitados, alvos protegidos rejeitados, sem campo de script; importação não concede privilégio; política reavalia | Fase 0 ✔ (testado) |
| T02 | Spoofing | Processo malicioso ou comum se passa por jogo pelo nome | Autorização só por instância confirmada (caminho cadastrado) e caminho exato; nome só nega | Fase 0 ✔ (testado) |
| T03 | Spoofing | PID reutilizado entre observação e ação | Identidade PID + criação + caminho; reverificação no handle antes de agir | Fase 0: contrato e testes ✔; verificação em handle: Fase 3 |
| T04 | Elevation | Processo crítico disfarçado com nome inofensivo | Nome protegido também no arquivo do caminho; categoria verificada tem precedência; sessão/proprietário/elevação | Fase 0 ✔; verificação real de categoria: Fase 1 |
| T05 | DoS | Arquivo de entrada gigante ou profundamente aninhado | Limites de tamanho (perfil 256 KiB, fixture 2 MiB), profundidade 16, máx. 4096 processos, timeouts de regex | Fase 0 ✔ |
| T06 | Tampering | Path traversal / caminhos de dispositivo em perfis | `WindowsPath` rejeita relativos, `..`, `\\?\`, `\\.\`, ADS, curingas | Fase 0 ✔ |
| T07 | Info disclosure | Linha de comando com access token do launcher gravada em log/export | Linha de comando nunca armazenada; fixtures rejeitam campo `commandLine`; redação obrigatória na Fase 7 | Fase 0 parcial ✔ |
| T08 | Info disclosure | Pacote de revisão vaza caminhos, usuário, máquina, e-mail, segredos — por fontes, **nomes**, resumo, evidências, **diff (inclusive linhas removidas)**, lista de alterações, imagens ou mensagens de erro | Mesmos critérios em todos os canais; diff restrito à allowlist e excluído com justificativa se não validável; resumo bloqueado (não redigido); imagens excluídas sem seleção explícita; mensagens nunca ecoam segredo | Rev 02 ✔ (KGC-001, testado) |
| T09 | Tampering | Link simbólico/junction (no projeto, **na raiz, no diretório de evidências ou no resumo**) leva o empacotador a copiar dados de fora | Reparse points nunca seguidos; raízes e resumo vinculados recusam a geração | Rev 02 ✔ (testado em Linux; junctions Windows NOT_RUN) |
| T10 | Repudiation | Revisão entregue é sobrescrita | Empacotador recusa ZIP existente; manifesto com commit e `workingTreeDirty` | Fase 0 ✔ |
| T11 | Tampering | ZIP corrompido ou alterado em trânsito | SHA-256 externo + manifesto por arquivo + verificação pós-escrita | Fase 0 ✔ |
| T12 | Tampering (supply chain) | Pacote NuGet trocado/comprometido | Fonte única nuget.org com source mapping, versões fixas, lock files, restore travado nos scripts | Fase 0 ✔ |
| T13 | Tampering | Journal corrompido, cauda truncada ou **sufixo completo perdido** leva a "restaurar" estado errado | Hash encadeado + âncora com write-through (detecta perda de sufixo), bloqueio e preservação de evidência, sem adivinhação (ADR 0005 R14–R16) | Design Rev 02; Fase 2 |
| T14 | DoS | KGC mutou e travou/crashou sem restaurar | Intenção antes de mutar, Recovery independente, heartbeat, reconciliação | Fase 2–3 |
| T15 | Tampering | Usuário/terceiro altera após KGC (inclusive para o **mesmo valor** — ABA) ou dentro da janela leitura→escrita; rollback sobrescreve | Titularidade explícita (ADR 0005 §3), tabela R1–R17, conflito preserva estado e bloqueia o recurso; restauração automática sob ABA indetectável aguarda D-01 | Design Rev 02; contrato no adaptador falso ✔; real: Fase 3 |
| T16 | Elevation | IPC permite outro usuário/processo comandar ações | Named pipes com ACL restrita, identidade da sessão, protocolo versionado, tamanho limitado, sem endpoint de rede | Fase 3+ |
| T17 | Elevation | Broker elevado vira execução arbitrária | Lista fechada de operações, validação de caller/argumentos, nunca PowerShell arbitrário; só com ADR | Não planejado |
| T18 | — | Anti-cheat interpreta ação como adulteração | Anti-cheat `Unknown` por padrão bloqueia ações no jogo; sem injeção/hooks | Fase 0 ✔ |
| T19 | — | Medição enganosa (ganho fictício) | Protocolo A/B, sintético rotulado, N/D honesto, inconclusivo quando ruído > efeito | Fase 4/6 |
| T20 | Info disclosure | `doctor` vaza identificadores | `doctor` não coleta usuário, máquina, caminhos, variáveis de ambiente nem processos (testado) | Fase 0 ✔ |
| T21 | Tampering | Evidência XML/JSON corrompida pela redação (marcador dentro de atributo) é publicada como válida | Redação estrutural com serializador, DTD proibida, validação pós-redação, conferência JUnit × CTRF; inválido bloqueia | Rev 02 ✔ (KGC-002) |
| T22 | DoS | Evidências ou fontes gigantes esgotam memória do empacotador; ZIP parcial fica para trás | Orçamento agregado aplicado antes da leitura; hash por stream; saída parcial removida em qualquer falha | Rev 02 ✔ (KGC-007) |
| T23 | Elevation | Processo sem classificação positiva, sem caminho, ou com sessão/dono divergente entre proposta e snapshot é tratado como elegível | Identidade estrita e `CategoryNotVerified` | Rev 02 ✔ (KGC-003) |
| T24 | Tampering | Proposta com estado anterior forjado ou transição de bits de EcoQoS não autorizada | Estado observado comparado ao snapshot tipado; só o bit de execução pode mudar | Rev 02 ✔ (KGC-003) |
| T25 | — | Ações de segundo plano aplicadas sem jogo em execução (ou com detecção ambígua) | Planejador só produz sugestões informativas; política nega `NoConfirmedSession` | Rev 02 ✔ (KGC-008) |
| T26 | Tampering | Duas sessões KGC ou Agent e Recovery escrevendo o mesmo recurso; recurso global coordenado só com `Local\` | Matriz recurso/alcance/escritor (ADR 0005 §6), mutex de escritor, transferência por abandono, recurso global desativado até prova | Design Rev 02 (KGC-005); testes antes do gate real |
| T27 | — | Fechamento de aplicativo perde estado do usuário | Fechamento não é ação representável; apenas sugestão | Rev 02 ✔ (KGC-006, teste de arquitetura) |
| T28 | Tampering | Arquivo obrigatório substituído por link faz o manifesto carregar valor externo (versão) | Snapshot do commit; obrigatório excluído bloqueia; versão lida da entrada validada | Rev 03 ✔ (KGC-009) |
| T29 | Tampering | Ancestral vinculado da raiz, do destino ou das evidências redireciona a leitura/escrita | Recusa de qualquer componente vinculado no caminho; verificação antes de descer | Rev 03 ✔ (KGC-009) |
| T30 | Tampering | Troca de arquivo entre a checagem e a leitura (TOCTOU) | Fontes lidas de objetos do commit; evidências com verificação antes/depois | Rev 03 ✔ fontes; evidências: mitigado |
| T31 | Tampering/DoS | Duas gerações no mesmo destino se sobrepõem; limpeza apaga arquivos alheios; publicação interrompida passa por completa | Mutex por destino, parciais por execução, marcador, estados consultáveis | Rev 03 ✔ (KGC-010) |
| T32 | Repudiation | Relatório inválido, duplicado ou divergente gera `PASS` | Validação completa por documento e por par antes da agregação; bloqueio | Rev 03 ✔ (KGC-011) |
| T33 | DoS | Saída do git ou catálogo ilimitados esgotam memória/tempo | Limites de bytes, prazo, drenagem do stderr, limite de enumeração | Rev 03 ✔ (KGC-013) |
| T34 | Elevation | Candidato por caminho de outra sessão/dono/sem classificação vira sessão confirmada; confirmação incoerente habilita segundo plano | Confirmação única autorizável; coerência verificada pela política | Rev 03 ✔ (KGC-014) |
| T35 | Tampering | Escrita fora da thread dona do mutex ou após perda da thread corrompe o journal | Thread escritora dedicada, `WriterToken` (thread + epoch), contrato de handoff | Design Rev 03 (KGC-015); testes THR-* antes do gate |
| T36 | — | Plano de energia habilitado só por aviso, sem coordenação global | Portão estrutural na política | Rev 03 ✔ (KGC-015) |
| T37 | Elevation | Interop da Fase 1 abre handle com direito de alteração ou declara API mutante | Allowlist P/Invoke, enums com valores únicos, `OpenProcess`/`OpenProcessToken` privados com ponto único verificado no IL | Fase 1 ✔ (teste; validado por mutação) |
| T38 | Spoofing | PID reutilizado entre enumeração e leitura mistura atributos de dois processos | Todas as leituras pelo mesmo handle; nome exibido vem do caminho do handle; CPU por processo pareada por identidade | Fase 1 ✔ (leitor falso); real NOT_RUN |
| T39 | Spoofing | Executável com nome de processo do sistema/jogo fora do caminho esperado | Nome só restringe; classificação positiva exige caminho, dono, sessão, não elevado; detecção por caminho exato | Fase 1 ✔ (ADR 0014) |
| T40 | Information disclosure | Inventário expõe nome de usuário em caminhos, SIDs, linha de comando | `PathPrivacy`; SID descartado na plataforma; linha de comando e memória de outros processos nunca lidas | Fase 1 ✔ (`PathPrivacyTests`, `InventoryOutputContractTests`) |
| T41 | Denial of service | Falha de leitura (acesso negado, processo encerrado, contador ausente) derruba a CLI ou vira zero | Resultados tipados com código Win32; "sem identidade"/nulo/`Unavailable` com motivo | Fase 1 ✔ (leitor falso); real NOT_RUN |
| T42 | Tampering | Layout de estrutura nativa incorreto corrompe memória em leitura | `LibraryImport`, buffers gerenciados fixos, tamanhos x64 verificados por teste | Fase 1 ✔ (layout); execução real NOT_RUN |

## Riscos residuais conhecidos (Fase 0)

- O catálogo de nomes protegidos é parcial por definição; a defesa principal (categoria verificada) só existe na Fase 1.
- A sanitização de evidências é baseada em valores conhecidos (raiz, home, usuário, máquina, e-mail). Conteúdo
  pessoal em formato não previsto pode passar; por isso as evidências devem ser revisadas antes do envio.
- Varredura de segredos cobre formatos de alta confiança; não é um scanner completo.
- Scripts PowerShell e o comportamento do empacotador no NTFS (junctions) não foram executados em Windows.
- ABA em prioridade/EcoQoS é indetectável pelas APIs (ADR 0005 §5); a política de restauração depende da decisão D-01.
- Evidências (fora do git) ainda têm janela entre checagem e leitura; a verificação antes/depois detecta troca de tipo,
  tamanho ou data, mas não uma troca que preserve os três. Fontes não têm essa janela (snapshot do commit).
