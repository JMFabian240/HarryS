using System.Text.Json.Serialization;

namespace Harrys.Api.Common.Errors;

public sealed record ApiErrorEnvelope(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("details")] IReadOnlyDictionary<string, object?> Details)
{
    private static readonly IReadOnlyDictionary<string, object?> EmptyDetails =
        new Dictionary<string, object?>();

    public static ApiErrorEnvelope Create(
        string code,
        string message,
        IReadOnlyDictionary<string, object?>? details = null) =>
        new(code, message, details ?? EmptyDetails);
}
