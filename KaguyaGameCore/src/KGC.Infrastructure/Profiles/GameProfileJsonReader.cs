using System.Text.RegularExpressions;
using KGC.Domain.Processes;
using KGC.Domain.Profiles;
using KGC.Domain.Safety;
using KGC.Infrastructure.Json;

namespace KGC.Infrastructure.Profiles;

/// <summary>
/// Leitura e validação de perfis. Importar um perfil nunca concede privilégios: o perfil apenas
/// declara intenções, e a política de segurança continua decidindo cada ação.
/// </summary>
public static partial class GameProfileJsonReader
{
    public const long MaxFileBytes = 256 * 1024;
    public const int MaxListEntries = 64;

    public static LoadResult<GameProfile> Load(string path)
    {
        var raw = StrictJson.ReadFile<GameProfileDocument>(path, MaxFileBytes);
        return raw.IsSuccess ? Validate(raw.Value!) : LoadResult.Failure<GameProfile>(raw.Errors);
    }

    public static LoadResult<GameProfile> Parse(ReadOnlySpan<byte> utf8)
    {
        var raw = StrictJson.Deserialize<GameProfileDocument>(utf8);
        return raw.IsSuccess ? Validate(raw.Value!) : LoadResult.Failure<GameProfile>(raw.Errors);
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex IdPattern();

    private static LoadResult<GameProfile> Validate(GameProfileDocument doc)
    {
        var errors = new List<string>();

        if (doc.SchemaVersion != GameProfile.CurrentSchemaVersion)
        {
            errors.Add($"schemaVersion {doc.SchemaVersion} não suportado (esperado {GameProfile.CurrentSchemaVersion})");
        }

        if (!IdPattern().IsMatch(doc.Id))
        {
            errors.Add("id deve conter de 1 a 64 caracteres [a-z0-9-], começando por letra ou dígito");
        }

        if (string.IsNullOrWhiteSpace(doc.DisplayName) || doc.DisplayName.Length > 100 || doc.DisplayName.Any(char.IsControl))
        {
            errors.Add("displayName deve ter de 1 a 100 caracteres, sem caracteres de controle");
        }

        if (doc.GamePriority is not (null or PriorityClass.Normal or PriorityClass.AboveNormal))
        {
            errors.Add($"gamePriority {doc.GamePriority} proibido: somente Normal ou AboveNormal");
        }

        WindowsPath? gamePath = null;
        if (doc.GameExecutablePath is not null)
        {
            if (!WindowsPath.TryParse(doc.GameExecutablePath, out gamePath, out var error))
            {
                errors.Add($"gameExecutablePath: {error}");
            }
            else if (ProtectedProcessCatalog.TryGetProtectedCategory(gamePath.FileName, out var category))
            {
                errors.Add($"gameExecutablePath aponta para executável protegido ({category})");
            }
        }

        if (doc.PowerPlanGuid == Guid.Empty)
        {
            errors.Add("powerPlanGuid vazio; use null para não alterar o plano de energia");
        }

        if (doc.AllowAppClose && doc.Mode < ProfileMode.Extremo)
        {
            errors.Add("allowAppClose exige modo Extremo ou Console");
        }

        if (doc.AllowedBackgroundActions.Count > MaxListEntries)
        {
            errors.Add($"allowedBackgroundActions excede {MaxListEntries} entradas");
        }

        var rules = new List<BackgroundActionRule>();
        for (var i = 0; i < doc.AllowedBackgroundActions.Count && i < MaxListEntries; i++)
        {
            var entry = doc.AllowedBackgroundActions[i];
            if (!WindowsPath.TryParse(entry.ExecutablePath, out var path, out var error))
            {
                errors.Add($"allowedBackgroundActions[{i}].executablePath: {error}");
                continue;
            }

            if (ProtectedProcessCatalog.TryGetProtectedCategory(path.FileName, out var category))
            {
                errors.Add($"allowedBackgroundActions[{i}] aponta para executável protegido ({category}) e não pode ser autorizado");
                continue;
            }

            if (gamePath is not null && path.Equals(gamePath))
            {
                errors.Add($"allowedBackgroundActions[{i}] não pode apontar para o executável do jogo");
                continue;
            }

            rules.Add(new BackgroundActionRule(path, entry.Action));
        }

        if (doc.ProtectedApps.Count > MaxListEntries)
        {
            errors.Add($"protectedApps excede {MaxListEntries} entradas");
        }

        foreach (var app in doc.ProtectedApps)
        {
            if (string.IsNullOrWhiteSpace(app) || app.Length > 260 || app.Any(char.IsControl))
            {
                errors.Add("protectedApps contém entrada vazia, longa demais ou com caracteres de controle");
                break;
            }
        }

        if (errors.Count > 0)
        {
            return LoadResult.Failure<GameProfile>(errors);
        }

        return LoadResult.Success<GameProfile>(new GameProfile
        {
            SchemaVersion = doc.SchemaVersion,
            Id = doc.Id,
            DisplayName = doc.DisplayName,
            Mode = doc.Mode,
            AutoActivate = doc.AutoActivate,
            GameExecutablePath = gamePath,
            GamePriority = doc.GamePriority,
            PowerPlanGuid = doc.PowerPlanGuid,
            AllowedBackgroundActions = rules,
            ProtectedApps = [.. doc.ProtectedApps],
            AdaptiveActionsEnabled = doc.AdaptiveActionsEnabled,
            AllowAppClose = doc.AllowAppClose,
            AntiCheat = doc.AntiCheat,
        });
    }
}
