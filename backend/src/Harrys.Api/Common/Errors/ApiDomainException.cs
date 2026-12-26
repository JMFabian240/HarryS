namespace Harrys.Api.Common.Errors;

public sealed class ApiDomainException : Exception
{
    public ApiDomainException(
        int statusCode,
        string code,
        string message,
        IReadOnlyDictionary<string, object?>? details = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Code = code;
        Details = details ?? new Dictionary<string, object?>();
    }

    public int StatusCode { get; }

    public string Code { get; }

    public IReadOnlyDictionary<string, object?> Details { get; }
}
