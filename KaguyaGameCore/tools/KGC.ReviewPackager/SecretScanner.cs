using System.Text.RegularExpressions;

namespace KGC.ReviewPackager;

/// <summary>
/// Detecta formatos de segredo de alta confiança. Achado bloqueia a geração do pacote:
/// o arquivo precisa ser corrigido, nunca empacotado "redigido" silenciosamente.
/// </summary>
public static partial class SecretScanner
{
    [GeneratedRegex(
        @"-----BEGIN (?:RSA |EC |DSA |OPENSSH |ENCRYPTED )?PRIVATE KEY-----" +
        @"|\bghp_[A-Za-z0-9]{36}\b|\bgithub_pat_[A-Za-z0-9_]{40,}\b|\bgh[osur]_[A-Za-z0-9]{36}\b" +
        @"|\bAKIA[0-9A-Z]{16}\b|\bxox[abprs]-[A-Za-z0-9-]{10,}\b|\bsk-ant-[A-Za-z0-9_-]{20,}\b" +
        @"|\bAIza[0-9A-Za-z_-]{35}\b|\beyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 2000)]
    private static partial Regex HighConfidence();

    /// <summary>Retorna a descrição do primeiro achado (sem nenhum trecho do valor), ou nulo.</summary>
    public static string? FindSecret(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var match = HighConfidence().Match(text);
        if (!match.Success)
        {
            return null;
        }

        // Nunca ecoar nenhuma parte do valor (KGC-001): somente a posição.
        var line = 1 + text.AsSpan(0, match.Index).Count('\n');
        return $"padrão de segredo de alta confiança na linha {line}";
    }
}
