namespace KGC.Infrastructure.Json;

/// <summary>Resultado de carga validada: valor ou lista de erros, nunca ambos.</summary>
public sealed record LoadResult<T>(T? Value, IReadOnlyList<string> Errors)
    where T : class
{
    public bool IsSuccess => Value is not null && Errors.Count == 0;
}

/// <summary>Fábricas de <see cref="LoadResult{T}"/>.</summary>
public static class LoadResult
{
    public static LoadResult<T> Success<T>(T value)
        where T : class => new(value, []);

    public static LoadResult<T> Failure<T>(IReadOnlyList<string> errors)
        where T : class => new(null, errors);

    public static LoadResult<T> Failure<T>(string error)
        where T : class => new(null, [error]);
}
