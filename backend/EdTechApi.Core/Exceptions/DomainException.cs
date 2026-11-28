namespace EdTechApi.Core.Exceptions
{
    // A business rule the request broke; the message is shown to the user. ExceptionMiddleware maps each kind to an
    // HTTP status (400 / 404 / 403 / 409) and writes it as ProblemDetails.detail.
    public class DomainException(string message) : Exception(message);

    public sealed class NotFoundException(string message) : DomainException(message);

    public sealed class ForbiddenException(string message) : DomainException(message);

    public sealed class ConflictException(string message) : DomainException(message);
}
