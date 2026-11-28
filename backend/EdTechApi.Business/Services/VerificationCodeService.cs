using System.Security.Cryptography;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Exceptions;
using Microsoft.Extensions.Caching.Memory;

namespace EdTechApi.Business.Services
{
    // Letters: 8 characters without look-alikes (0/O, 1/I), ~10^12 codes, for sign-up and reset.
    // Digits: 6 digits for the e-mail change, which already needs a signed-in user and the password.
    public enum CodeFormat { Letters, Digits }

    public sealed record PendingCode(string Code, DateTime ExpiresAt)
    {
        public int MinutesLeft => (int)Math.Ceiling((ExpiresAt - DateTime.UtcNow).TotalMinutes);
        public int SecondsLeft => (int)(ExpiresAt - DateTime.UtcNow).TotalSeconds;
    }

    public class VerificationCodeService : IVerificationCodeService
    {
        public const int MaxAttempts = 5;
        public const int LetterCodeLength = 8;
        private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);

        private readonly IMemoryCache _cache;

        public VerificationCodeService(IMemoryCache cache)
        {
            _cache = cache;
        }

        private static string Key(string purpose, string email) => $"{purpose}:{email.Trim().ToLowerInvariant()}";

        // the per-address limit stops filling someone's inbox from many IPs, which the per-IP rate limit cannot
        public bool TryStartCooldown(string kind, string email)
        {
            var key = $"{kind}-sent:{email.Trim().ToLowerInvariant()}";
            if (_cache.TryGetValue(key, out _)) return false;
            _cache.Set(key, true, Cooldown);
            return true;
        }

        public PendingCode Issue(string purpose, string email, TimeSpan lifetime, CodeFormat format = CodeFormat.Letters)
        {
            var key = Key(purpose, email);
            if (_cache.TryGetValue(key, out PendingCode? live) && live!.ExpiresAt > DateTime.UtcNow) return live;
            var (alphabet, length) = format == CodeFormat.Digits ? ("0123456789", 6) : (Letters, LetterCodeLength);
            var code = new string(Enumerable.Range(0, length).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray());
            var fresh = new PendingCode(code, DateTime.UtcNow + lifetime);
            _cache.Set(key, fresh, lifetime);
            return fresh;
        }

        // Wrong tries count per address + client, so a stranger cannot use up the owner's tries. The counter belongs to
        // the code: a locked client asks for a new code once this one expires.
        public void Verify(string purpose, string email, string? typed, string client)
        {
            var check = Check(purpose, email, typed, client);
            if (check == CodeCheck.Locked) throw new DomainException("Çok fazla hatalı kod denemesi. Kodun süresi dolunca yeni kod isteyin.");
            if (check == CodeCheck.Wrong) throw new DomainException("Geçersiz veya süresi dolmuş doğrulama kodu.");
        }

        private enum CodeCheck { Ok, Wrong, Locked }

        private CodeCheck Check(string purpose, string email, string? typed, string client)
        {
            if (!_cache.TryGetValue(Key(purpose, email), out PendingCode? live) || live == null) return CodeCheck.Wrong;
            var failKey = $"{Key(purpose, email)}:fail:{client}:{live.Code}";
            var fails = _cache.TryGetValue(failKey, out int f) ? f : 0;
            if (fails >= MaxAttempts) return CodeCheck.Locked;
            // spaces, dashes and lower case are accepted ("abcd-2345")
            if (new string((typed ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant() == live.Code) return CodeCheck.Ok;
            _cache.Set(failKey, fails + 1, live.ExpiresAt);
            return fails + 1 >= MaxAttempts ? CodeCheck.Locked : CodeCheck.Wrong;
        }

        public void Remove(string purpose, string email) => _cache.Remove(Key(purpose, email));
    }
}
