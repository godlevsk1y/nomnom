using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Web.Configuration;

public static class RequestErrorsExtensions
{
    public static IApplicationBuilder UseRequestErrors(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (BadHttpRequestException exception) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = exception.StatusCode;
                var message = new ErrorMessage("request.invalid",
                    "Проверьте формат и обязательные поля запроса.", "Request");
                var error = exception.StatusCode == StatusCodes.Status400BadRequest
                    ? Error.Validation(message)
                    : Error.BadRequest(message);
                await context.Response.WriteAsJsonAsync(Envelope.Failure(error), context.RequestAborted);
            }
        });
        app.UseStatusCodePages(async statusContext =>
        {
            var context = statusContext.HttpContext;
            var message = new ErrorMessage("request.invalid", "Запрос не поддерживается.");
            var error = context.Response.StatusCode switch
            {
                StatusCodes.Status400BadRequest or StatusCodes.Status405MethodNotAllowed or
                    StatusCodes.Status413PayloadTooLarge or StatusCodes.Status415UnsupportedMediaType => Error.BadRequest(message),
                StatusCodes.Status401Unauthorized => Error.Unauthorized(message),
                StatusCodes.Status403Forbidden => Error.Forbidden(message),
                StatusCodes.Status404NotFound => Error.NotFound(new ErrorMessage("request.not_found", "Операция не найдена.")),
                StatusCodes.Status409Conflict => Error.Conflict(message),
                StatusCodes.Status429TooManyRequests => Error.TooManyRequests(message),
                StatusCodes.Status503ServiceUnavailable => Error.ServiceUnavailable(message),
                _ => GeneralErrors.Internal(),
            };
            await context.Response.WriteAsJsonAsync(Envelope.Failure(error), context.RequestAborted);
        });
        return app;
    }
}
