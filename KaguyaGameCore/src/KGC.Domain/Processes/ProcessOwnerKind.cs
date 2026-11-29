namespace KGC.Domain.Processes;

/// <summary>
/// Classificação do proprietário do processo em relação ao usuário interativo atual.
/// O SID real nunca é armazenado no domínio (privacidade); a camada de plataforma
/// compara o token do processo com o do usuário e produz apenas esta classificação.
/// </summary>
public enum ProcessOwnerKind
{
    Unknown = 0,
    CurrentUser,
    OtherUser,
    System,
}
