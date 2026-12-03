using KGC.Domain.Processes;

namespace KGC.Application.Inventory;

/// <summary>Raiz conhecida substituída por um marcador (por exemplo, <c>%USERPROFILE%</c>) na exibição.</summary>
public sealed record PathRoot(string Token, WindowsPath Root);

/// <summary>
/// Abreviação de caminhos para exibição e exportação (Plano Mestre §8 — privacidade). Raízes conhecidas viram marcadores
/// (a mais longa vence) e qualquer segmento logo após <c>X:\Users\</c> vira <c>&lt;usuário&gt;</c>, inclusive de outros
/// perfis. O caminho completo continua sendo usado internamente para identidade; só a apresentação é abreviada.
/// </summary>
public static class PathPrivacy
{
    public const string UserPlaceholder = "<usuário>";

    public static string? Abbreviate(WindowsPath? path, IReadOnlyList<PathRoot> roots)
    {
        if (path is null)
        {
            return null;
        }

        ArgumentNullException.ThrowIfNull(roots);
        var root = roots
            .Where(r => path.IsUnder(r.Root))
            .OrderByDescending(r => r.Root.Value.Length)
            .FirstOrDefault();
        if (root is not null)
        {
            return root.Token + path.Value[root.Root.Value.TrimEnd('\\').Length..];
        }

        return MaskUserSegment(path.Value);
    }

    private static string MaskUserSegment(string value)
    {
        // X:\Users\<nome>\...  →  X:\Users\<usuário>\...
        const string users = @":\Users\";
        if (value.Length > 3 && value.AsSpan(1).StartsWith(users, StringComparison.OrdinalIgnoreCase))
        {
            var start = 1 + users.Length;
            var end = value.IndexOf('\\', start);
            return value[..start] + UserPlaceholder + (end < 0 ? string.Empty : value[end..]);
        }

        return value;
    }
}
