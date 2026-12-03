# ADR 0014 — Classificação verificada de processos (Fase 1)

**Status:** Proposto (Fase 1 Rev 01) · **Data:** 2026-12-03
**Referência:** Plano Mestre v1.2 §§4.1, 5.1, 7; ADR 0004 (deny-by-default, classificação positiva, KGC-003)

## Contexto
Desde a Rev 02 a política só autoriza alvos com `VerifiedCategory = UserApplication` (classificação **positiva**). Na Fase 0
essa categoria vinha declarada na fixture (H-22). A Fase 1 precisa produzi-la a partir de fatos lidos do sistema, sem que
nome de processo possa conceder nada.

## Decisão
`ProcessClassifier` aplica regras **em ordem**; a primeira que se aplica decide:

| # | Regra | Categoria |
|---|---|---|
| 1 | PID do próprio KGC, ou caminho dentro de diretório do KGC | `KgcComponent` |
| 2 | Nome (enumeração ou arquivo do caminho) no catálogo de protegidos | categoria do catálogo (Crítico, Segurança, Anti-cheat...) |
| 3 | Dono é conta do sistema (LocalSystem/LocalService/NetworkService) | `SystemService` |
| 4 | Sessão 0 | `SystemService` |
| 5 | Caminho do executável ilegível | `Unverified` |
| 6 | Caminho dentro do diretório do Windows | `SystemService` |
| 7 | Diretório do Windows desconhecido | `Unverified` |
| 8 | Dono diferente do usuário atual (ou desconhecido) | `Unverified` |
| 9 | Elevação diferente de "não elevado" (inclui desconhecida) | `Unverified` |
| 10 | Sessão diferente da sessão interativa atual | `Unverified` |
| 11 | Todos os fatos acima favoráveis | `UserApplication` |

- Somente a regra 11 produz classificação positiva; qualquer fato ausente leva a `Unverified` (negação por padrão).
- Nomes só **restringem** (regra 2); nunca concedem.
- Comparação de diretórios por segmento, sem diferenciar maiúsculas (`C:\WindowsApps` não está "dentro" de `C:\Windows`).
- O motivo da classificação é exibido (`categoryReason`) para auditoria.

## Limitações declaradas
- **Assinatura digital (Authenticode) não é verificada** nesta fase: um executável fora de `%WINDIR%`, do usuário atual, não
  elevado e na sessão atual é `UserApplication` mesmo sem assinatura. A política continua exigindo identidade estrita,
  caminho exato autorizado no perfil e consentimento; a classificação positiva não é autorização.
- Serviços que rodam em conta de usuário fora da sessão 0 caem nas regras 8–10 (`Unverified`), não em `SystemService`.
- Executáveis do Windows fora de `%WINDIR%` (por exemplo, apps da Store em `Program Files\WindowsApps`) são classificados pela
  regra 11 se atenderem aos fatos; o catálogo de protegidos cobre os componentes de shell e segurança conhecidos.

## Alternativas consideradas
- Verificar Authenticode (`WinVerifyTrust`) já na Fase 1: custo por processo, leitura de arquivo e dependência de catálogo;
  adiada para avaliação na Fase 2/3, antes de qualquer ação real (registrado como pendência).
- Classificar serviços via SCM (`EnumServicesStatusEx`): acrescentaria API sem mudar o resultado para a política (serviço =
  não positivo); adiado.

## Consequências
- A fixture deixa de ser a única fonte de `UserApplication`; testes cobrem cada regra e a ausência de cada fato.
- `kgc inventory` mostra a categoria e o motivo; processos sem identidade aparecem separados e nunca são elegíveis.
