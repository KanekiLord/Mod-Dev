# Fixtures sintéticas

Todos os arquivos deste diretório são **sintéticos**: foram escritos à mão para testes e não
foram capturados de nenhum computador. Não contêm nomes de usuário, caminhos pessoais, tokens
ou identificadores reais. Caminhos usam a raiz fictícia `C:\KGC-Fixture\`.

Fixtures não comprovam comportamento real do Windows (plano mestre, seção 10).

| Arquivo | Uso |
|---|---|
| `snapshot-sessao-minecraft.json` | Instantâneo com jogo, processos críticos, preservados, autorizados, elevado, anti-cheat e KGC |
| `profile-minecraft-gamer.json` | Perfil Gamer com jogo e alvos de segundo plano autorizados por caminho |
| `profile-diagnostico.json` | Perfil Diagnóstico (zero alteração) |
| `profile-invalido-high.json` | Perfil inválido: prioridade High para o jogo (deve ser rejeitado) |
