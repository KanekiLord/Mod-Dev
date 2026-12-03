using System.Globalization;
using System.Text.Json;
using System.Xml;

namespace KGC.ReviewPackager;

/// <summary>Par validado de relatórios de um mesmo módulo de teste.</summary>
public sealed record ReportPair(string Id, string CtrfPath, string JunitPath, int Total, int Passed, int Failed, int Skipped, int Pending, int Other);

/// <summary>Formato de relatório cuja ausência é planejada e declarada no manifesto.</summary>
public sealed record PlannedAbsence(string Format, string Reason);

/// <summary>Bloco de relatórios do manifesto.</summary>
public sealed record TestReportsSection(IReadOnlyList<string> ExpectedFormats, IReadOnlyList<PlannedAbsence> PlannedAbsentFormats, IReadOnlyList<ReportPair> Pairs);

/// <summary>
/// Valida relatórios de teste antes de qualquer agregação (KGC-011). Um diretório de evidência com relatório precisa ter
/// exatamente um CTRF e um JUnit; cada documento é validado por inteiro (campos obrigatórios, inteiros não negativos,
/// soma por status, lista de casos com status por caso) e o par precisa se referir às mesmas suítes e às mesmas contagens.
/// Qualquer relatório presente inválido, duplicado, sem par ou de formato declarado ausente é ERRO (bloqueia a publicação);
/// nunca é ignorado nem resulta em <c>PASS</c>.
/// </summary>
public static class TestReportValidator
{
    public const string CtrfSuffix = ".ctrf.json";
    public const string JunitSuffix = ".junit.xml";
    public const string TrxSuffix = ".trx";

    private static readonly string[] StatusNames = ["passed", "failed", "skipped", "pending", "other"];

    public static bool IsReport(string relativePath) =>
        relativePath.EndsWith(CtrfSuffix, StringComparison.OrdinalIgnoreCase) ||
        relativePath.EndsWith(JunitSuffix, StringComparison.OrdinalIgnoreCase) ||
        relativePath.EndsWith(TrxSuffix, StringComparison.OrdinalIgnoreCase);

    public static (IReadOnlyList<ReportPair> Pairs, IReadOnlyList<string> Errors) Validate(
        IReadOnlyList<(string Path, string Content)> reports,
        IReadOnlyList<PlannedAbsence> plannedAbsent)
    {
        ArgumentNullException.ThrowIfNull(reports);
        ArgumentNullException.ThrowIfNull(plannedAbsent);
        var errors = new List<string>();
        var pairs = new List<ReportPair>();
        var junitAbsent = plannedAbsent.Any(p => p.Format == "junit");
        var trxAbsent = plannedAbsent.Any(p => p.Format == "trx");

        foreach (var group in reports.GroupBy(r => Directory(r.Path), StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var ctrf = group.Where(r => r.Path.EndsWith(CtrfSuffix, StringComparison.OrdinalIgnoreCase)).ToList();
            var junit = group.Where(r => r.Path.EndsWith(JunitSuffix, StringComparison.OrdinalIgnoreCase)).ToList();
            var trx = group.Where(r => r.Path.EndsWith(TrxSuffix, StringComparison.OrdinalIgnoreCase)).ToList();
            var id = group.Key;

            if (trx.Count > 0 && trxAbsent)
            {
                errors.Add($"{id}: TRX presente, mas declarado como ausência planejada no manifesto");
            }

            if (ctrf.Count != 1)
            {
                errors.Add($"{id}: esperado exatamente 1 relatório CTRF, encontrados {ctrf.Count}");
                continue;
            }

            if (junit.Count > 1 || (junit.Count == 0 && !junitAbsent))
            {
                errors.Add($"{id}: esperado exatamente 1 relatório JUnit, encontrados {junit.Count}");
                continue;
            }

            if (!TryReadCtrf(ctrf[0].Content, out var c, out var ctrfError))
            {
                errors.Add($"{ctrf[0].Path}: CTRF inválido ({ctrfError})");
                continue;
            }

            if (junit.Count == 0)
            {
                pairs.Add(new ReportPair(id, ctrf[0].Path, string.Empty, c.Tests, c.Passed, c.Failed, c.Skipped, c.Pending, c.Other));
                continue;
            }

            if (!TryReadJunit(junit[0].Content, out var j, out var junitError))
            {
                errors.Add($"{junit[0].Path}: JUnit inválido ({junitError})");
                continue;
            }

            var detail = $"JUnit {j.Tests}/{j.Failures + j.Errors}/{j.Skipped} × CTRF {c.Tests}/{c.Failed}/{c.Skipped + c.Pending} (total/falhas/ignorados)";
            if (!c.Suites.SetEquals(j.Suites))
            {
                errors.Add($"{id}: CTRF e JUnit não identificam as mesmas suítes (par inconsistente)");
            }
            else if (c.Other != 0)
            {
                errors.Add($"{id}: CTRF com status 'other' não mapeável para JUnit ({c.Other})");
            }
            else if (j.Tests != c.Tests || j.Failures + j.Errors != c.Failed || j.Skipped != c.Skipped + c.Pending ||
                     j.Tests - j.Failures - j.Errors - j.Skipped != c.Passed)
            {
                errors.Add($"{id}: contagens JUnit e CTRF divergem ({detail})");
            }
            else
            {
                pairs.Add(new ReportPair(id, ctrf[0].Path, junit[0].Path, c.Tests, c.Passed, c.Failed, c.Skipped, c.Pending, c.Other));
            }
        }

        return (pairs, errors);
    }

    /// <summary>
/// Resumo agregado: só existe depois de todos os documentos validados; erros impedem a agregação. Status possíveis:
/// INVALID (algum documento inválido), NOT_RUN (nenhum par), FAIL (alguma falha), INCONCLUSIVE (algum par sem nenhum caso
/// executado) e PASS.
/// </summary>
    public static TestSummary Summarize(IReadOnlyList<ReportPair> pairs, IReadOnlyList<string> validationErrors)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(validationErrors);
        if (validationErrors.Count > 0)
        {
            return new TestSummary("INVALID", 0, 0, 0, 0, 0, []);
        }

        var total = pairs.Sum(p => p.Total);
        var failed = pairs.Sum(p => p.Failed);

        // KGC-018: PASS exige que TODO par tenha executado ao menos um caso (aprovado ou reprovado). Um par em que todos os
        // casos foram ignorados/pendentes — ou vazio — torna o resultado INCONCLUSIVE, nunca PASS.
        var status = pairs.Count == 0 ? "NOT_RUN"
            : failed > 0 ? "FAIL"
            : pairs.Any(p => p.Passed + p.Failed == 0) ? "INCONCLUSIVE"
            : "PASS";
        return new TestSummary(status, total, pairs.Sum(p => p.Passed), failed, pairs.Sum(p => p.Skipped), pairs.Sum(p => p.Pending + p.Other), [.. pairs.Select(p => p.CtrfPath)]);
    }

    private sealed record Ctrf(int Tests, int Passed, int Failed, int Skipped, int Pending, int Other, HashSet<string> Suites);

    private sealed record Junit(int Tests, int Failures, int Errors, int Skipped, HashSet<string> Suites);

    private static bool TryReadCtrf(string content, out Ctrf ctrf, out string error)
    {
        ctrf = null!;
        try
        {
            using var doc = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 64 });

            // KGC-018: toda navegação verifica o tipo antes (TryGetProperty em não-objeto lançaria exceção).
            if (!TryObject(doc.RootElement, "results", out var results))
            {
                return Fail("raiz não é objeto ou 'results' ausente/não é objeto", out error);
            }

            if (!TryObject(results, "tool", out var tool) || !tool.TryGetProperty("name", out var toolName) ||
                toolName.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(toolName.GetString()))
            {
                return Fail("campo 'results.tool.name' ausente ou de tipo inválido", out error);
            }

            if (!TryObject(results, "summary", out var summary))
            {
                return Fail("campo 'results.summary' ausente", out error);
            }

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var name in StatusNames.Prepend("tests"))
            {
                if (!summary.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) || number < 0)
                {
                    return Fail($"'summary.{name}' ausente, não inteiro ou negativo", out error);
                }

                counts[name] = number;
            }

            if (StatusNames.Sum(s => counts[s]) != counts["tests"])
            {
                return Fail("a soma por status difere de 'summary.tests'", out error);
            }

            if (!results.TryGetProperty("tests", out var tests) || tests.ValueKind != JsonValueKind.Array)
            {
                return Fail("lista 'results.tests' ausente", out error);
            }

            if (tests.GetArrayLength() != counts["tests"])
            {
                return Fail($"'results.tests' tem {tests.GetArrayLength()} casos, 'summary.tests' declara {counts["tests"]}", out error);
            }

            var perStatus = StatusNames.ToDictionary(s => s, _ => 0, StringComparer.Ordinal);
            foreach (var test in tests.EnumerateArray())
            {
                if (test.ValueKind != JsonValueKind.Object || !test.TryGetProperty("name", out var testName) || testName.ValueKind != JsonValueKind.String ||
                    !test.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String || !perStatus.ContainsKey(status.GetString()!))
                {
                    return Fail("caso de teste sem 'name' ou com 'status' inválido", out error);
                }

                perStatus[status.GetString()!]++;
            }

            if (StatusNames.Any(s => perStatus[s] != counts[s]))
            {
                return Fail("contagem dos casos por status difere de 'summary'", out error);
            }

            var suites = new HashSet<string>(StringComparer.Ordinal);
            if (TryObject(results, "extra", out var extra) && extra.TryGetProperty("suites", out var suiteArray) && suiteArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var suite in suiteArray.EnumerateArray())
                {
                    if (suite.ValueKind != JsonValueKind.Object || !suite.TryGetProperty("filePath", out var filePath) ||
                        filePath.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(filePath.GetString()))
                    {
                        return Fail("entrada de 'results.extra.suites' sem 'filePath' textual", out error);
                    }

                    if (!suites.Add(filePath.GetString()!))
                    {
                        return Fail("suíte duplicada em 'results.extra.suites'", out error);
                    }
                }
            }

            if (suites.Count == 0)
            {
                return Fail("'results.extra.suites[].filePath' ausente: par não identificável", out error);
            }

            ctrf = new Ctrf(counts["tests"], counts["passed"], counts["failed"], counts["skipped"], counts["pending"], counts["other"], suites);
            error = string.Empty;
            return true;
        }
        catch (JsonException)
        {
            return Fail("JSON ilegível", out error);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or ArgumentException)
        {
            // defesa em profundidade: forma inesperada vira erro explícito, nunca exceção não tratada
            return Fail($"forma de CTRF não suportada ({ex.GetType().Name})", out error);
        }
    }

    private static bool TryObject(JsonElement parent, string name, out JsonElement value)
    {
        value = default;
        return parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;
    }

    private static bool TryReadJunit(string content, out Junit junit, out string error)
    {
        junit = null!;
        try
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(content), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                doc.Load(reader);
            }

            var root = doc.DocumentElement;
            if (root is null || root.Name != "testsuites")
            {
                return Fail("elemento raiz 'testsuites' ausente", out error);
            }

            if (!Attr(root, "tests", out var rootTests) || !Attr(root, "failures", out var rootFailures) || !Attr(root, "errors", out var rootErrors))
            {
                return Fail("atributos obrigatórios de 'testsuites' ausentes, não inteiros ou negativos", out error);
            }

            var suites = root.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "testsuite").ToList();
            if (suites.Count == 0)
            {
                return Fail("nenhum 'testsuite'", out error);
            }

            int tests = 0, failures = 0, errors = 0, skipped = 0;
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var suite in suites)
            {
                if (!Attr(suite, "tests", out var sTests) || !Attr(suite, "failures", out var sFailures) || !Attr(suite, "errors", out var sErrors) ||
                    !Attr(suite, "skipped", out var sSkipped) || string.IsNullOrEmpty(suite.GetAttribute("name")))
                {
                    return Fail("atributos obrigatórios de 'testsuite' ausentes, não inteiros ou negativos", out error);
                }

                var cases = suite.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "testcase").ToList();
                var caseFailures = cases.Count(c => c.ChildNodes.OfType<XmlElement>().Any(e => e.Name == "failure"));
                var caseErrors = cases.Count(c => c.ChildNodes.OfType<XmlElement>().Any(e => e.Name == "error"));
                var caseSkipped = cases.Count(c => c.ChildNodes.OfType<XmlElement>().Any(e => e.Name == "skipped"));
                if (cases.Count != sTests || caseFailures != sFailures || caseErrors != sErrors || caseSkipped != sSkipped)
                {
                    return Fail("os casos de um 'testsuite' não correspondem aos seus atributos", out error);
                }

                tests += sTests;
                failures += sFailures;
                errors += sErrors;
                skipped += sSkipped;
                if (!names.Add(suite.GetAttribute("name")))
                {
                    return Fail("'testsuite' duplicado", out error);
                }
            }

            if (tests != rootTests || failures != rootFailures || errors != rootErrors)
            {
                return Fail("a soma dos 'testsuite' difere de 'testsuites'", out error);
            }

            junit = new Junit(tests, failures, errors, skipped, names);
            error = string.Empty;
            return true;
        }
        catch (XmlException)
        {
            return Fail("XML ilegível", out error);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or ArgumentException)
        {
            return Fail($"forma de JUnit não suportada ({ex.GetType().Name})", out error);
        }
    }

    private static bool Attr(XmlElement element, string name, out int value)
    {
        value = -1;
        return element.HasAttribute(name) &&
               int.TryParse(element.GetAttribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0;
    }

    private static bool Fail(string message, out string error)
    {
        error = message;
        return false;
    }

    private static string Directory(string path) => path.Contains('/', StringComparison.Ordinal) ? path[..path.LastIndexOf('/')] : string.Empty;
}
