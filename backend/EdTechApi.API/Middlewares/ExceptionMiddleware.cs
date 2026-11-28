using Microsoft.AspNetCore.Http;
using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace EdTechApi.API.Middlewares
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context); // Continue pipeline if everything is fine
            }
            catch (Exception ex)
            {
                // if response has already started, status code can no longer change; let server abort connection
                if (context.Response.HasStarted) throw;
                // Invoked when an exception is thrown
                // Plain text: same format as BadRequest("...") responses of other endpoints, frontend can display directly
                context.Response.ContentType = "text/plain; charset=utf-8";

                // Return 400 for business rule exceptions thrown by us, 500 for system errors
                context.Response.StatusCode = ex switch
                {
                    ArgumentException => StatusCodes.Status400BadRequest,
                    _ => StatusCodes.Status500InternalServerError
                };

                // Do not leak internal error details to client on 500s; only log them
                if (context.Response.StatusCode == StatusCodes.Status500InternalServerError)
                    _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
                // business rule messages are shown; framework null/range errors ("Value cannot be null. (Parameter 'key')") are internal details
                var message = ex switch
                {
                    ArgumentNullException or ArgumentOutOfRangeException => "Geçersiz istek.",
                    ArgumentException => ex.Message,
                    _ => "Beklenmeyen bir hata oluştu."
                };
                await context.Response.WriteAsync(message);
            }
        }
    }
}