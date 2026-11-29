using System.Text.RegularExpressions;

namespace KGC.ReviewPackager;

/// <summary>
/// Sanitiza evidências textuais (substitui caminhos locais, usuário, máquina e e-mails por marcadores) e
/// detecta dados pessoais em fontes. Fontes nunca são alteradas: se contiverem dado pessoal, o pacote é bloqueado.
/// Contas genéricas (root, runner...) e seus diretórios não são dados pessoais.
/// </summary>
public sealed partial class EvidenceSanitizer
{
    private static readonly HashSet<string> GenericAccounts = new(StringComparer.OrdinalIgnoreCase)
    {
        "root", "user", "admin", "administrator", "runner", "vscode", "codespace", "default", "system",
    };

    private readonly List<Rule> _rules = [];

    public EvidenceSanitizer(string projectRoot, string? repositoryRoot, string? homeDirectory, string? userName, string? machineName, string? tempDirectory)
    {
        var personalAccount = !string.IsNullOrWhiteSpace(userName) && !GenericAccounts.Contains(userName);

        // Caminhos de checkout são sempre locais; home e temp só são pessoais para contas não genéricas.
        var paths = new List<(string Path, string Marker, bool Personal)>();
        AddPath(paths, projectRoot, "<KGC_ROOT>", personal: true);
        AddPath(paths, repositoryRoot, "<REPO_ROOT>", personal: true);
        AddPath(paths, tempDirectory, "<TEMP>", personalAccount);
        AddPath(paths, homeDirectory, "<HOME>", personalAccount);

        // Caminho só casa inteiro: o próximo caractere não pode continuar um nome (o home "/x/conta" não casa com
        // "/x/contaNamespace"). Maiúsculas/minúsculas são ignoradas somente no Windows, onde o NTFS não as distingue.
        var options = RegexOptions.CultureInvariant | (OperatingSystem.IsWindows() ? RegexOptions.IgnoreCase : RegexOptions.None);
        foreach (var (path, marker, personal) in paths.OrderByDescending(p => p.Path.Length))
        {
            _rules.Add(new Rule(new Regex(Regex.Escape(path) + @"(?![\p{L}\p{N}_.-])", options, TimeSpan.FromSeconds(1)), marker, personal));
        }

        if (personalAccount)
        {
            AddWord(userName!, "<USER>");
        }

        if (!string.IsNullOrWhiteSpace(machineName))
        {
            AddWord(machineName, "<HOST>");
        }

        _rules.Add(new Rule(EmailPattern(), "<EMAIL>", Personal: true));
    }

    public static EvidenceSanitizer ForCurrentEnvironment(string projectRoot, string? repositoryRoot) => new(
        projectRoot,
        repositoryRoot,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.UserName,
        Environment.MachineName,
        Path.GetTempPath());

    /// <summary>Substitui todos os valores conhecidos (pessoais ou apenas locais) por marcadores.</summary>
    public string Sanitize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var rule in _rules)
        {
            text = rule.Pattern.Replace(text, rule.Marker);
        }

        return text;
    }

    /// <summary>Verdadeiro se o texto contém caminho de checkout, usuário/home/temp não genéricos, máquina ou e-mail.</summary>
    public bool ContainsPersonalData(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _rules.Any(rule => rule.Personal && rule.Pattern.IsMatch(text));
    }

    private static void AddPath(List<(string, string, bool)> paths, string? path, string marker, bool personal)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (full.Length <= 3)
        {
            return; // nunca substituir "/" ou "C:\"
        }

        paths.Add((full, marker, personal));
        if (full.Contains('\\', StringComparison.Ordinal))
        {
            paths.Add((full.Replace('\\', '/'), marker, personal));
            paths.Add((full.Replace(@"\", @"\\", StringComparison.Ordinal), marker, personal));
        }
    }

    private void AddWord(string word, string marker)
    {
        if (word.Length < 3)
        {
            return; // nomes curtos não são verificáveis sem falso positivo
        }

        var pattern = new Regex(
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(word)}(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
        _rules.Add(new Rule(pattern, marker, Personal: true));
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EmailPattern();

    private sealed record Rule(Regex Pattern, string Marker, bool Personal);
}
