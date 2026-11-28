using EdTechApi.Business.Services;

namespace EdTechApi.Business.Interfaces
{
    // One-time codes mailed for sign-up, password reset and e-mail change (kept in memory, never in the database)
    public interface IVerificationCodeService
    {
        // One mail of this kind per address per minute; false while the last one is still that fresh
        bool TryStartCooldown(string kind, string email);
        // Resends the live code if there is one, so someone else asking cannot replace the owner's code
        PendingCode Issue(string purpose, string email, TimeSpan lifetime, CodeFormat format = CodeFormat.Letters);
        // DomainException when the code is wrong, expired or locked after too many wrong tries from this client
        void Verify(string purpose, string email, string? typed, string client);
        void Remove(string purpose, string email);
    }
}
