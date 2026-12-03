using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace KGC.IntegrationTests;

/// <summary>
/// Gera pares JUnit/CTRF SINTÉTICOS internamente coerentes (casos por status, suítes identificadas), no mesmo formato
/// produzido pelo xUnit v3 (ver fixture real em tests/fixtures/reports/xunit-amostra). Usado para variar contagens e
/// injetar defeitos específicos nos testes do validador.
/// </summary>
internal static class ReportFactory
{
    public const string SpecialCaseName = "Caso(status: \"PASS\", texto: 'ação & <teste>')";

    public static XDocument Junit(string suiteName, int passed, int failed, int skipped, string? hostname = null, string? systemOut = null)
    {
        var cases = new List<XElement>();
        for (var i = 0; i < passed; i++)
        {
            cases.Add(new XElement("testcase", new XAttribute("name", i == 0 ? SpecialCaseName : $"Aprovado{i}")));
        }

        for (var i = 0; i < failed; i++)
        {
            cases.Add(new XElement("testcase", new XAttribute("name", $"Reprovado{i}"), new XElement("failure", new XAttribute("message", "falha"))));
        }

        for (var i = 0; i < skipped; i++)
        {
            cases.Add(new XElement("testcase", new XAttribute("name", $"Ignorado{i}"), new XElement("skipped", "ignorado")));
        }

        var total = passed + failed + skipped;
        var suite = new XElement(
            "testsuite",
            new XAttribute("name", suiteName),
            new XAttribute("tests", total),
            new XAttribute("failures", failed),
            new XAttribute("errors", 0),
            new XAttribute("skipped", skipped),
            new XAttribute("hostname", hostname ?? "localhost"),
            cases);
        if (systemOut is not null)
        {
            suite.Add(new XElement("system-out", systemOut));
        }

        return new XDocument(new XElement("testsuites", new XAttribute("tests", total), new XAttribute("failures", failed), new XAttribute("errors", 0), suite));
    }

    public static JsonObject Ctrf(string suiteName, int passed, int failed, int skipped, JsonObject? extraFields = null)
    {
        var tests = new JsonArray();
        foreach (var (status, count) in new[] { ("passed", passed), ("failed", failed), ("skipped", skipped) })
        {
            for (var i = 0; i < count; i++)
            {
                tests.Add(new JsonObject { ["name"] = $"{status}-{i}", ["status"] = status });
            }
        }

        var extra = extraFields ?? [];
        extra["suites"] = new JsonArray(new JsonObject { ["filePath"] = suiteName });
        return new JsonObject
        {
            ["results"] = new JsonObject
            {
                ["tool"] = new JsonObject { ["name"] = "xUnit.net v3" },
                ["summary"] = new JsonObject
                {
                    ["tests"] = passed + failed + skipped,
                    ["passed"] = passed,
                    ["failed"] = failed,
                    ["skipped"] = skipped,
                    ["pending"] = 0,
                    ["other"] = 0,
                },
                ["tests"] = tests,
                ["extra"] = extra,
            },
        };
    }
}
