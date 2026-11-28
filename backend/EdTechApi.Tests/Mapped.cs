using EdTechApi.Core.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EdTechApi.Tests
{
    // Calls a controller action the way the pipeline would answer: ExceptionMiddleware turns a plain DomainException into 400.
    internal static class Mapped
    {
        public static async Task<IActionResult> Run(Task<IActionResult> action)
        {
            try
            {
                return await action;
            }
            catch (DomainException e) when (e.GetType() == typeof(DomainException))
            {
                return new BadRequestObjectResult(e.Message);
            }
        }
    }
}
