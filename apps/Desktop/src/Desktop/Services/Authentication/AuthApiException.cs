using System.Net;

namespace Desktop.Services.Authentication;

internal sealed class AuthApiException(string message, HttpStatusCode? statusCode = null) : Exception(message)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;

    public bool OutcomeUnconfirmed => StatusCode is null or >= HttpStatusCode.InternalServerError;
}
