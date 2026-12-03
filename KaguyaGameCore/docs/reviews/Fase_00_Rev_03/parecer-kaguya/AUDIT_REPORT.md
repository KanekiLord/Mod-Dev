# Kaguya Game Core — Fase 00 Rev. 03

**Data:** 2026-12-03  
**Classificação:** APROVADA COM RESSALVAS  
**Decisão:** liberação técnica da Fase 1 — Diagnóstico somente leitura. A autorização do proprietário de 2026-11-30 já consta no histórico.  
**Escopo:** revalidação dos sete achados da Rev. 02, inspeção estática dirigida às mudanças e rotas afetadas e verificação independente dos arquivos e relatórios entregues.

O ZIP tem 186 entradas. O SHA-256 externo, o CRC e os 185 hashes e tamanhos do manifesto conferem. O Plano Mestre v1.1 e o plano de correção da Rev. 02 incluídos coincidem com as referências usadas na auditoria. Os relatórios JUnit e CTRF concordam quanto a suítes e contagens. Registram 308 aprovados, zero falhas e um caso ignorado de junction nativa do Windows. A ausência do SDK nesta instância impediu reproduzir o build e a suíte .NET. A classificação aplica o gate de fundação do Plano Mestre §12, que admite impedimentos explícitos, e a inspeção estática das rotas de diagnóstico.

A publicação usa destino serializado, arquivos parciais próprios e marcador de interrupção. Fontes vêm de um snapshot Git e a versão é extraída da entrada já validada. A validação de relatórios valida campos e pares antes da agregação. Em operação de diagnóstico, a CLI continua com fixtures sintéticas e zero ações executadas. As ressalvas abaixo devem constar na entrega da Fase 1 ou no gate indicado no plano de correção. Nenhuma mutação real é autorizada por este parecer.

## Revalidação

| ID | Resultado na Rev. 03 |
|---|---|
| KGC-009 | Atendido para fontes em snapshot Git, metadados e verificação de links estáticos. A proteção de evidências mutáveis tem limite documentado em KGC-016. Junction nativa pendente. |
| KGC-010 | Atendido para gerações normais no mesmo destino. A limpeza deixou de apagar o ZIP final de outra execução. Alcance entre sessões e propriedade das parciais são ressalvas em KGC-021. |
| KGC-011 | Corrigido o `PASS` por agregação parcial de relatório ilegível. Os relatórios reais entregues são consistentes. Falta distinguir suíte integralmente ignorada e certas inconsistências semânticas (KGC-018). |
| KGC-012 | Desenho cobre precedência geral, confirmação de identidade e limitações do read-back. A transição de recuperação A7 e a supervisão da thread precisam ser fechadas antes da Fase 2 (KGC-020). |
| KGC-013 | Saída e tempo do Git limitados por chamada, bytes aceitos sob orçamento. Falta limitar enumeração antes de materializar cada diretório (KGC-017). |
| KGC-014 | A rota padrão verifica sessão, proprietário e classificação. O contrato de retorno ainda permite inconsistências com outro detector ou snapshot (KGC-019). |
| KGC-015 | Energia indisponível no fluxo atual e posse por thread descrita. A Fase 2 deve provar supervisão e transferência antes de qualquer executor real (KGC-020). |

## Ressalvas

| ID | Prioridade | Achado |
|---|---|---|
| KGC-016 | P2 | Metadados antes e depois da leitura não dão às evidências a mesma garantia de um snapshot imutável. |
| KGC-017 | P2 | O limite de enumeração é verificado após materializar e ordenar cada diretório. |
| KGC-018 | P2 | Um par de relatórios com todos os casos ignorados pode produzir `PASS`. Formas inválidas do CTRF podem escapar do tratamento de erro previsível. |
| KGC-019 | P2 | O planejador ainda pode promover um retorno incoerente de detector alternativo. |
| KGC-020 | P2 | O ADR precisa definir a ordem de publicação de `NotApplied` na retomada e o tratamento da falha da thread escritora no .NET. |
| KGC-021 | P3 | A exclusão do exportador usa o caminho lexical e o namespace local no Windows. O escopo declarado deve refletir esse limite. |

A inspeção não identificou P0 ou P1 entre os cenários reavaliados no escopo atual. A revisão integral de código herdado permanece pendente. Os testes de Recovery, o ensaio do P/Invoke em Windows e as medições do produto estão separados nos respectivos relatórios. A próxima entrega de diagnóstico deve passar por nova auditoria antes do avanço de fase.

- [Segurança](SECURITY_REVIEW.md) · [Arquitetura](ARCHITECTURE_REVIEW.md) · [Desempenho](PERFORMANCE_REVIEW.md) · [Testes](TEST_VALIDATION.md) · [Correções](CLAUDE_CORRECTION_PLAN.md) · [Status](AUDIT_STATUS.json)
