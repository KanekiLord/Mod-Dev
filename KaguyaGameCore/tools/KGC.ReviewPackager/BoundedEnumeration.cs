namespace KGC.ReviewPackager;

/// <summary>
/// Enumeração de diretório com limite aplicado DURANTE a leitura (KGC-017): os itens são obtidos um a um do sistema de
/// arquivos e a leitura para no primeiro item além do limite restante, antes de qualquer ordenação ou lista
/// completa. A ordenação (determinismo) só acontece sobre o que coube no limite.
/// </summary>
public static class BoundedEnumeration
{
    public static (List<FileSystemInfo> Entries, bool Exceeded) Take(DirectoryInfo directory, int remaining)
    {
        ArgumentNullException.ThrowIfNull(directory);
        var entries = new List<FileSystemInfo>();
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            if (entries.Count >= remaining)
            {
                return (entries, true);
            }

            entries.Add(entry);
        }

        entries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return (entries, false);
    }
}
