# ADR 0002 — Interface desktop WPF + MVVM (adiada para a Fase 5)

**Status:** Proposto · **Data:** 2026-11-29

## Contexto
§3: interface nativa WPF com MVVM, WinUI 3 como alternativa se um protótipo comprovar viabilidade; evitar Electron/WebView.
§9: a UI não pode aumentar significativamente a carga gráfica; snapshot agregado em vez de polling por componente.

## Decisão
- WPF (`net10.0-windows`, `UseWPF`) com MVVM, sem framework MVVM de terceiros até haver necessidade comprovada
  (avaliar `CommunityToolkit.Mvvm`, MIT, na Fase 5).
- A UI consome apenas casos de uso da Application e um *snapshot* agregado publicado pelo Agent; nunca chama porta mutante.
- Tema escuro roxo/grafite, tema claro opcional, animações mínimas, navegação por teclado.
- **Nada de UI é implementado na Fase 0** (o plano pede apenas a decisão).

## Alternativas
WinUI 3: empacotamento/implantação mais complexos e dependência do Windows App SDK; reavaliar com protótipo.
Electron/WebView: rejeitado (consumo de recursos, superfície de ataque).

## Consequências
Desktop só compila em Windows (ou com `EnableWindowsTargeting` para compilação cruzada, sem execução). Medir working set
da UI contra a meta provisória de 250 MB agregados (§10.2).
