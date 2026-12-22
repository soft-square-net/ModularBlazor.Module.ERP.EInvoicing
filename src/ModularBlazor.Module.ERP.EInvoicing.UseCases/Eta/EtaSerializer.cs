using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace ModularBlazor.Module.ERP.EInvoicing.UseCases.Eta;

/// <summary>
/// The text ETA's signature is made over (ETA's "serialization" of a document): every property name in capitals in quotes, every value in quotes,
/// in the order they are sent; an array repeats its property name before each of its items; the signatures are left out.
/// </summary>
public static class EtaSerializer
{
    public static string Canonical(JsonObject document)
    {
        var text = new StringBuilder();
        Object(document, text);
        return text.ToString();
    }

    private static void Object(JsonObject node, StringBuilder text)
    {
        foreach (var (name, value) in node)
        {
            if (name == "signatures") continue;
            var key = "\"" + name.ToUpperInvariant() + "\"";
            text.Append(key);
            switch (value)
            {
                case JsonObject child: Object(child, text); break;
                case JsonArray array:
                    foreach (var item in array)
                    {
                        text.Append(key);
                        if (item is JsonObject o) Object(o, text); else Value(item, text);
                    }
                    break;
                default: Value(value, text); break;
            }
        }
    }

    private static void Value(JsonNode? value, StringBuilder text)
    {
        var clear = value switch
        {
            null => "",
            JsonValue v when v.TryGetValue<string>(out var s) => s,
            JsonValue v when v.TryGetValue<decimal>(out var d) => d.ToString(CultureInfo.InvariantCulture),
            _ => value.ToJsonString().Trim('"')
        };
        text.Append('"').Append(clear).Append('"');
    }
}
