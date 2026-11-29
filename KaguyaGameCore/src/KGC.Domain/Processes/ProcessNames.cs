namespace KGC.Domain.Processes;

/// <summary>Normalização de nomes de imagem para comparação defensiva.</summary>
public static class ProcessNames
{
    /// <summary>
    /// Converte "C:\X\LSASS.EXE", "lsass.exe" e " Lsass " para "lsass".
    /// Nomes são usados apenas para negar ações, nunca para autorizá-las.
    /// </summary>
    public static string Normalize(string? imageName)
    {
        if (string.IsNullOrWhiteSpace(imageName))
        {
            return string.Empty;
        }

        var name = imageName.Trim().Replace('/', '\\');
        var slash = name.LastIndexOf('\\');
        if (slash >= 0)
        {
            name = name[(slash + 1)..];
        }

        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        return name.Trim().ToLowerInvariant();
    }
}
