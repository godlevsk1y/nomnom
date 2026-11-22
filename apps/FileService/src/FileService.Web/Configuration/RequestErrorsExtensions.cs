using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;

namespace FileService.Web.Configuration;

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
                await WriteErrorAsync(context);
            }
        });

        return app.UseStatusCodePages(status => WriteErrorAsync(status.HttpContext));
    }

    private static Task WriteErrorAsync(HttpContext context)
    {
        var error = context.Response.StatusCode switch
        {
            StatusCodes.Status400BadRequest => Error.Validation(
                new ErrorMessage("request.invalid", "Проверьте формат и обязательные поля запроса.")),
            StatusCodes.Status404NotFound => Error.NotFound(
                new ErrorMessage("request.not_found", "Операция не найдена.")),
            StatusCodes.Status405MethodNotAllowed or StatusCodes.Status413PayloadTooLarge or
                StatusCodes.Status415UnsupportedMediaType => Error.BadRequest(
                    new ErrorMessage("request.invalid", "Запрос не поддерживается.")),
            _ => GeneralErrors.Internal(),
        };

        return context.Response.WriteAsJsonAsync(Envelope.Failure(error), context.RequestAborted);
    }
}
