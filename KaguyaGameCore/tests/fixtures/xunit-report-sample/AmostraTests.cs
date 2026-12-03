namespace KGC.ReportSample;

/// <summary>Casos sintéticos com resultado conhecido: 1 aprovado, 1 reprovado, 1 ignorado.</summary>
public sealed class AmostraTests
{
    [Fact]
    public void CasoAprovado() => Assert.Equal(2, 1 + 1);

    [Fact]
    public void CasoReprovado() => Assert.Fail("Falha intencional da amostra de relatório.");

    [Fact(Skip = "Ignorado intencionalmente na amostra de relatório.")]
    public void CasoIgnorado() => Assert.True(true);
}
