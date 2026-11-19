using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Web.Configuration;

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
                var error = Error.Validation(new ErrorMessage("request.invalid",
                    "Проверьте формат и обязательные поля запроса.", "Request"));
                await context.Response.WriteAsJsonAsync(Envelope.Failure(error), context.RequestAborted);
            }
        });
        app.UseStatusCodePages(async statusContext =>
        {
            var context = statusContext.HttpContext;
            var error = context.Response.StatusCode == StatusCodes.Status404NotFound
                ? Error.NotFound(new ErrorMessage("request.not_found", "Операция не найдена."))
                : Error.BadRequest(new ErrorMessage("request.invalid", "Запрос не поддерживается."));
            await context.Response.WriteAsJsonAsync(Envelope.Failure(error), context.RequestAborted);
        });
        return app;
    }
}
