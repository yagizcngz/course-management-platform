using EdTechApi.Core.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EdTechApi.API.Middlewares
{
    // Turns exceptions into the API's one error shape, RFC 7807 ProblemDetails: business rules keep their message in
    // "detail", anything else is logged and answered with a generic 500 that leaks no internals.
    public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        public async Task InvokeAsync(HttpContext context, IProblemDetailsService problems)
        {
            try
            {
                await next(context);
            }
            catch (Exception ex)
            {
                // once the response has started the status can no longer change; let the server abort the connection
                if (context.Response.HasStarted) throw;

                var (status, detail) = ex switch
                {
                    NotFoundException => (StatusCodes.Status404NotFound, ex.Message),
                    ForbiddenException => (StatusCodes.Status403Forbidden, ex.Message),
                    ConflictException => (StatusCodes.Status409Conflict, ex.Message),
                    DomainException => (StatusCodes.Status400BadRequest, ex.Message),
                    // framework argument errors ("Value cannot be null. (Parameter 'key')") are internal details
                    ArgumentException => (StatusCodes.Status400BadRequest, "Geçersiz istek."),
                    _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.")
                };
                if (status == StatusCodes.Status500InternalServerError)
                    logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);

                context.Response.StatusCode = status;
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    Exception = ex,
                    ProblemDetails = new ProblemDetails { Status = status, Detail = detail }
                });
            }
        }
    }
}
