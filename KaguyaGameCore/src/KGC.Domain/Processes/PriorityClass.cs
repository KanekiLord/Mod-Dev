namespace KGC.Domain.Processes;

/// <summary>
/// Classes de prioridade de processo do Windows (GetPriorityClass/SetPriorityClass).
/// Os valores numéricos são as constantes documentadas da API Win32.
/// </summary>
public enum PriorityClass : uint
{
    Idle = 0x00000040,
    BelowNormal = 0x00004000,
    Normal = 0x00000020,
    AboveNormal = 0x00008000,
    High = 0x00000080,
    RealTime = 0x00000100,
}
