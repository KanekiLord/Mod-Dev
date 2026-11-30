using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml;

namespace KGC.ReviewPackager;

/// <summary>
/// Redação estrutural de evidências (KGC-002): XML e JSON são lidos com parser, os valores (atributos, texto,
/// strings e nomes de propriedade) são sanitizados e o documento é reescrito por serializador, que aplica o
/// escape correto. DTD é proibida e nenhum recurso externo é resolvido. A saída é validada novamente por parser.
/// </summary>
public static class StructuredRedactor
{
    private const long MaxCharacters = 32L * 1024 * 1024;

    public static bool TryRedactXml(string xml, Func<string, string> sanitize, out string result, out string? error)
    {
        ArgumentNullException.ThrowIfNull(sanitize);
        result = string.Empty;
        try
        {
            using var output = new MemoryStream();
            using (var reader = XmlReader.Create(new StringReader(xml), ReaderSettings()))
            using (var writer = XmlWriter.Create(output, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                OmitXmlDeclaration = false,
                NewLineHandling = NewLineHandling.Replace,
                Indent = false,
                CheckCharacters = true,
            }))
            {
                while (reader.Read())
                {
                    switch (reader.NodeType)
                    {
                        case XmlNodeType.XmlDeclaration:
                            break; // o escritor emite a própria declaração UTF-8
                        case XmlNodeType.Element:
                            var isEmpty = reader.IsEmptyElement;
                            writer.WriteStartElement(reader.Prefix, reader.LocalName, reader.NamespaceURI);
                            if (reader.MoveToFirstAttribute())
                            {
                                do
                                {
                                    var isNamespace = reader.Prefix == "xmlns" || (reader.Prefix.Length == 0 && reader.LocalName == "xmlns");
                                    writer.WriteAttributeString(reader.Prefix, reader.LocalName, reader.NamespaceURI, isNamespace ? reader.Value : sanitize(reader.Value));
                                }
                                while (reader.MoveToNextAttribute());

                                reader.MoveToElement();
                            }

                            if (isEmpty)
                            {
                                writer.WriteEndElement();
                            }

                            break;
                        case XmlNodeType.EndElement:
                            writer.WriteFullEndElement();
                            break;
                        case XmlNodeType.Text:
                            writer.WriteString(sanitize(reader.Value));
                            break;
                        case XmlNodeType.CDATA:
                            writer.WriteString(sanitize(reader.Value)); // reescrito como texto escapado
                            break;
                        case XmlNodeType.Whitespace:
                        case XmlNodeType.SignificantWhitespace:
                            writer.WriteWhitespace(reader.Value);
                            break;
                        case XmlNodeType.Comment:
                            break; // comentários não são necessários à evidência: descartados
                        case XmlNodeType.ProcessingInstruction:
                            break; // idem
                        default:
                            error = $"nó XML não suportado: {reader.NodeType}";
                            return false;
                    }
                }
            }

            result = Encoding.UTF8.GetString(output.ToArray());
        }
        catch (XmlException ex)
        {
            error = $"XML inválido na entrada (linha {ex.LineNumber}, coluna {ex.LinePosition})";
            return false;
        }

        if (!IsWellFormedXml(result, out var lineInfo))
        {
            error = $"XML inválido após a redação ({lineInfo})";
            return false;
        }

        error = null;
        return true;
    }

    public static bool IsWellFormedXml(string xml, out string? problem)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), ReaderSettings());
            while (reader.Read())
            {
            }

            problem = null;
            return true;
        }
        catch (XmlException ex)
        {
            problem = $"linha {ex.LineNumber}, coluna {ex.LinePosition}";
            return false;
        }
    }

    public static bool TryRedactJson(string json, Func<string, string> sanitize, out string result, out string? error)
    {
        ArgumentNullException.ThrowIfNull(sanitize);
        result = string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(json, DocumentOptions);
            using var output = new MemoryStream();
            using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, MaxDepth = 64 }))
            {
                Write(writer, doc.RootElement, sanitize);
            }

            result = Encoding.UTF8.GetString(output.ToArray());
        }
        catch (JsonException ex)
        {
            error = $"JSON inválido na entrada (linha {ex.LineNumber}, posição {ex.BytePositionInLine})";
            return false;
        }

        if (!IsValidJson(result, out var problem))
        {
            error = $"JSON inválido após a redação ({problem})";
            return false;
        }

        error = null;
        return true;
    }

    public static bool IsValidJson(string json, out string? problem)
    {
        try
        {
            using var _ = JsonDocument.Parse(json, DocumentOptions);
            problem = null;
            return true;
        }
        catch (JsonException ex)
        {
            problem = $"linha {ex.LineNumber}";
            return false;
        }
    }

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 64,
    };

    private static XmlReaderSettings ReaderSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaxCharacters,
        MaxCharactersFromEntities = 0,
        IgnoreComments = false,
        IgnoreProcessingInstructions = false,
        CheckCharacters = true,
    };

    private static void Write(Utf8JsonWriter writer, JsonElement element, Func<string, string> sanitize)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(sanitize(property.Name));
                    Write(writer, property.Value, sanitize);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    Write(writer, item, sanitize);
                }

                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(sanitize(element.GetString()!));
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText(), skipInputValidation: false);
                break;
            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;
            default:
                writer.WriteNullValue();
                break;
        }
    }
}
