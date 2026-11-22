using System.Net;

namespace Desktop.Services.Http;

internal sealed class ApiException(string message, HttpStatusCode? statusCode = null, string? currentRole = null) : Exception(message)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
    public string? CurrentRole { get; } = currentRole;

    public bool OutcomeUnconfirmed => StatusCode is null or >= HttpStatusCode.InternalServerError;
}
