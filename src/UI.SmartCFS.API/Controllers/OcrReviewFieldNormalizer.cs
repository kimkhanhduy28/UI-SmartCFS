using System.Text.Json.Nodes;

namespace UI.SmartCFS.API.Controllers;

/// <summary>
/// Converts editable OCR review values back to the JSON types defined by the OCR contract.
/// The UI edits list fields as comma-separated text, while persisted OCR output keeps them as arrays.
/// </summary>
public static class OcrReviewFieldNormalizer
{
    public static JsonNode? Normalize(string fieldName, string? value)
    {
        if (string.Equals(fieldName, "containerNumbers", StringComparison.Ordinal))
        {
            var values = (value ?? string.Empty)
                .Split([',', ';', '\\r', '\\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(item => (JsonNode?)JsonValue.Create(item))
                .ToArray();
            return new JsonArray(values);
        }

        return JsonValue.Create(value);
    }
}
