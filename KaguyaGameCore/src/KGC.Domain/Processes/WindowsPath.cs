using System.Diagnostics.CodeAnalysis;

namespace KGC.Domain.Processes;

/// <summary>
/// Caminho absoluto de executável do Windows normalizado para comparação.
/// A comparação é ordinal e sem diferenciação de maiúsculas, como no sistema de arquivos NTFS padrão.
/// Este tipo é puramente textual: não acessa o disco e não resolve links.
/// </summary>
public sealed class WindowsPath : IEquatable<WindowsPath>
{
    private WindowsPath(string value) => Value = value;

    /// <summary>Caminho normalizado (separador '\', sem segmentos vazios, '.' ou '..').</summary>
    public string Value { get; }

    /// <summary>Nome do arquivo (último segmento).</summary>
    public string FileName => Value[(Value.LastIndexOf('\\') + 1)..];

    public static bool TryParse(string? raw, [NotNullWhen(true)] out WindowsPath? path, out string? error)
    {
        path = null;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "caminho vazio";
            return false;
        }

        var text = raw.Trim().Replace('/', '\\');
        if (text.IndexOfAny(['\0', '"', '<', '>', '|', '*', '?']) >= 0)
        {
            error = "caminho contém caracteres inválidos";
            return false;
        }

        if (text.StartsWith(@"\\?\", StringComparison.Ordinal) || text.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            error = "caminhos de dispositivo ou de namespace estendido não são aceitos";
            return false;
        }

        string prefix;
        string rest;
        if (text.Length >= 3 && char.IsAsciiLetter(text[0]) && text[1] == ':' && text[2] == '\\')
        {
            prefix = char.ToUpperInvariant(text[0]) + @":\";
            rest = text[3..];
        }
        else if (text.StartsWith(@"\\", StringComparison.Ordinal))
        {
            prefix = @"\\";
            rest = text[2..];
        }
        else
        {
            error = "o caminho precisa ser absoluto (unidade ou UNC)";
            return false;
        }

        if (rest.Contains(':', StringComparison.Ordinal))
        {
            error = "fluxos alternativos e ':' fora da unidade não são aceitos";
            return false;
        }

        var segments = rest.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            error = "o caminho não aponta para um arquivo";
            return false;
        }

        foreach (var segment in segments)
        {
            if (segment is "." or ".." || segment.EndsWith(' ') || segment.EndsWith('.'))
            {
                error = "segmentos relativos ou terminados em espaço/ponto não são aceitos";
                return false;
            }
        }

        if (prefix == @"\\" && segments.Length < 3)
        {
            error = @"caminho UNC precisa de \\servidor\compartilhamento\arquivo";
            return false;
        }

        path = new WindowsPath(prefix + string.Join('\\', segments));
        return true;
    }

    public static WindowsPath Parse(string raw) =>
        TryParse(raw, out var path, out var error) ? path : throw new FormatException($"Caminho inválido: {error}.");

    /// <summary>Verdadeiro se este caminho está DENTRO do diretório informado (prefixo por segmento, sem diferenciar maiúsculas).</summary>
    public bool IsUnder(WindowsPath directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        var prefix = directory.Value.EndsWith('\\') ? directory.Value : directory.Value + "\\";
        return Value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public bool Equals(WindowsPath? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as WindowsPath);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    public override string ToString() => Value;
}
