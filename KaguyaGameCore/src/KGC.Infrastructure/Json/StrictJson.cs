using System.Text.Json;
using System.Text.Json.Serialization;

namespace KGC.Infrastructure.Json;

/// <summary>
/// Leitura JSON estrita: sem comentários, sem vírgulas finais, propriedades desconhecidas rejeitadas,
/// enums apenas como texto, profundidade e tamanho limitados.
/// </summary>
internal static class StrictJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        MaxDepth = 16,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    /// <summary>Lê um arquivo limitado em tamanho; não segue para fora do caminho informado.</summary>
    public static LoadResult<T> ReadFile<T>(string path, long maxBytes)
        where T : class
    {
        FileInfo info;
        try
        {
            info = new FileInfo(path);
            if (!info.Exists)
            {
                return LoadResult.Failure<T>("arquivo não encontrado");
            }

            if (info.Length > maxBytes)
            {
                return LoadResult.Failure<T>($"arquivo maior que o limite de {maxBytes} bytes");
            }

            if (info.Length == 0)
            {
                return LoadResult.Failure<T>("arquivo vazio");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return LoadResult.Failure<T>($"não foi possível abrir o arquivo ({ex.GetType().Name})");
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
            var buffer = new byte[maxBytes + 1];
            var total = 0;
            int read;
            while ((read = stream.Read(buffer, total, buffer.Length - total)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    return LoadResult.Failure<T>($"arquivo maior que o limite de {maxBytes} bytes");
                }
            }

            return Deserialize<T>(buffer.AsSpan(0, total));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return LoadResult.Failure<T>($"falha de leitura ({ex.GetType().Name})");
        }
    }

    public static LoadResult<T> Deserialize<T>(ReadOnlySpan<byte> utf8)
        where T : class
    {
        try
        {
            var value = JsonSerializer.Deserialize<T>(utf8, Options);
            return value is null ? LoadResult.Failure<T>("documento JSON nulo") : LoadResult.Success<T>(value);
        }
        catch (JsonException ex)
        {
            // A mensagem do System.Text.Json contém apenas caminho JSON e posição, sem conteúdo do arquivo.
            return LoadResult.Failure<T>($"JSON inválido: {ex.Message}");
        }
    }
}
