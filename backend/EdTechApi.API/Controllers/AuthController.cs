using EdTechApi.Core.Constants;
using EdTechApi.API.Helpers;
using Microsoft.AspNetCore.RateLimiting;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using EdTechApi.API.Services;
using EdTechApi.Business.Interfaces;
using EdTechApi.Business.Services;
using EdTechApi.Core.DTOs;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _memoryCache;
        private readonly IEmailService _emailService;
        private readonly IVerificationCodeService _codes;
        private readonly IAccountService _accounts;
        private readonly TokenService _tokens;

        public AuthController(AppDbContext context, IMemoryCache memoryCache, IEmailService emailService,
            IVerificationCodeService codes, IAccountService accounts, TokenService tokens)
        {
            _context = context;
            _memoryCache = memoryCache;
            _emailService = emailService;
            _codes = codes;
            _accounts = accounts;
            _tokens = tokens;
        }

        private const int MaxLoginFailures = 5;
        private static readonly TimeSpan LoginLockout = TimeSpan.FromMinutes(5);
        private const string SignupPurpose = "signup", ResetPurpose = "pw-reset";
        private static readonly TimeSpan SignupCodeLifetime = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan ResetCodeLifetime = TimeSpan.FromMinutes(10);

        // wrong-code tries are counted per address + client IP
        private string Client => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";

        [EnableRateLimiting("auth")]
        [HttpPost("send-verification-email")]
        public async Task<IActionResult> SendVerificationEmail([FromBody] SendVerificationEmailRequest request)
        {
            if (!EmailRule.IsValid(request.Email))
                return BadRequest(EmailRule.Error);

            var emailExists = await _context.Users.AnyAsync(u => u.Email == request.Email);
            if (emailExists)
                return BadRequest("Bu e-posta adresi zaten kullanımda.");

            // shared with the e-mail change code: one code per minute to the same address
            if (!_codes.TryStartCooldown("otp", request.Email))
                return StatusCode(429, "Bu adrese az önce kod gönderildi. Lütfen bir dakika sonra tekrar deneyin.");

            var code = _codes.Issue(SignupPurpose, request.Email, SignupCodeLifetime);

            var subject = "E-Kurs Kayıt Doğrulama Kodu";
            var body = $@"
                <h3>E-Kurs Sistemine Hoş Geldiniz!</h3>
                <p>Kayıt işleminizi tamamlamak için doğrulama kodunuz:</p>
                <h2 style='color: #4285F4; letter-spacing: 4px;'>{code.Code}</h2>
                <p>Bu kod {code.MinutesLeft} dakika boyunca geçerlidir.</p>
            ";

            await _emailService.SendEmailAsync(request.Email, subject, body);

            return Ok(new
            {
                message = "Doğrulama kodu e-posta adresinize gönderildi.",
                expiresInSeconds = code.SecondsLeft
            });
        }

        // Public registration: only creates student accounts; instructor applicant's request goes to admin approval.
        // Admin or instructor accounts are never created from this endpoint under any condition (see AdminCreate).
        [EnableRateLimiting("auth")]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            _codes.Verify(SignupPurpose, request.Email, request.VerificationCode, Client);
            // code is not deleted here: remains valid during its 5-minute duration, so that in case of a taken username
            // validation error, user can retry without requesting a new code; deleted once registration completes

            var newUser = await _accounts.RegisterAsync(
                new NewAccount(request.FirstName, request.LastName, request.Username, request.Email, request.Password, UserRoles.Student),
                request.ApplyAsTeacher, request.CategoryIds, request.AboutMe);

            // If registration was successful, we delete the code from cache (single use)
            _codes.Remove(SignupPurpose, request.Email);

            return Ok(new
            {
                message = request.ApplyAsTeacher
                    ? "Hesabınız oluşturuldu. Eğitmen başvurunuz yönetici onayına gönderildi; onaylanana kadar öğrenci olarak giriş yapabilirsiniz."
                    : "Kullanıcı başarıyla oluşturuldu.",
                role = newUser.Role,
                teacherApplication = request.ApplyAsTeacher ? RequestStatus.Pending : null
            });
        }

        // Password reset: code goes only to registered address; response does not state whether account exists
        [EnableRateLimiting("auth")]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] SendVerificationEmailRequest request)
        {
            var email = (request.Email ?? "").Trim();
            if (!EmailRule.IsValid(email))
                return BadRequest(EmailRule.Error);

            var key = email.ToLowerInvariant();
            if (!_codes.TryStartCooldown(ResetPurpose, email))
                return StatusCode(429, "Bu adrese az önce kod gönderildi. Lütfen bir dakika sonra tekrar deneyin.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == key);
            if (user != null && user.Role != UserRoles.Deleted)
            {
                var code = _codes.Issue(ResetPurpose, email, ResetCodeLifetime);
                await _emailService.SendEmailAsync(user.Email!, "E-Kurs Şifre Sıfırlama Kodu", $@"
                <h3>Şifre sıfırlama isteği</h3>
                <p>Şifrenizi sıfırlamak için kodunuz:</p>
                <h2 style='color: #4285F4; letter-spacing: 4px;'>{code.Code}</h2>
                <p>Bu kod {code.MinutesLeft} dakika boyunca geçerlidir. İsteği siz yapmadıysanız bu e-postayı yok sayın.</p>
            ");
            }

            return Ok(new { message = "Bu adrese kayıtlı bir hesap varsa sıfırlama kodu gönderildi." });
        }

        // New password changes the old one's security stamp, so active sessions are also closed
        [EnableRateLimiting("auth")]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var email = (request.Email ?? "").Trim();
            var key = email.ToLowerInvariant();
            _codes.Verify(ResetPurpose, email, request.Code, Client);
            if ((request.NewPassword ?? "").Length < AccountService.MinPasswordLength)
                return BadRequest($"Şifre en az {AccountService.MinPasswordLength} karakter olmalıdır.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == key);
            _codes.Remove(ResetPurpose, email);
            if (user == null || user.Role == UserRoles.Deleted)
                return BadRequest("Geçersiz veya süresi dolmuş doğrulama kodu.");

            user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            await _context.SaveChangesAsync();
            return Ok(new { message = "Şifreniz güncellendi." });
        }

        // Creating student, instructor, or admin account from admin panel. Permission comes from role in JWT; email verification not required.
        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("admin-create")]
        public async Task<IActionResult> AdminCreate([FromBody] AdminCreateUserRequest request)
        {
            var user = await _accounts.CreateAsync(new NewAccount(request.FirstName, request.LastName, request.Username,
                request.Email, request.Password, request.Role, request.CategoryIds));
            return Ok(new { message = "Kullanıcı oluşturuldu.", user.Id, role = user.Role });
        }

        // BCrypt runs even when there is no matching user: response time does not give away whether account exists
        private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("timing-equaliser");

        [EnableRateLimiting("auth")]
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            // lockout is per account + IP: attempting wrong passwords from another IP cannot lock the real owner out of their account
            var lockKey = $"login-fail:{request.Username?.ToLowerInvariant()}:{HttpContext.Connection.RemoteIpAddress}";
            if (_memoryCache.TryGetValue(lockKey, out int failures) && failures >= MaxLoginFailures)
                return StatusCode(429, "Çok fazla hatalı giriş denemesi. Lütfen 5 dakika sonra tekrar deneyin.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username || u.Email == request.Username);

            // a closed account has no password; never enters verification
            var passwordOk = BCrypt.Net.BCrypt.Verify(request.Password ?? "", user?.Password is { Length: > 0 } hash ? hash : DummyHash);
            if (user == null || user.Role == UserRoles.Deleted || !passwordOk)
            {
                _memoryCache.Set(lockKey, failures + 1, LoginLockout);
                return Unauthorized("Geçersiz kullanıcı adı veya şifre.");
            }
            _memoryCache.Remove(lockKey);

            return Ok(new { token = _tokens.Issue(user) });
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> GetMe()
        {
            var username = GetCurrentUsername();
            if (string.IsNullOrEmpty(username)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null) return NotFound();

            return Ok(new
            {
                user.Id,
                user.Username,
                user.Role,
                user.AboutMe,
                user.ProfilePictureUrl,
            });
        }

        private string? GetCurrentUsername()
        {
            return User.GetUsername();
        }
    }

    public class LoginRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string VerificationCode { get; set; } = string.Empty;

        // Instructor application: account is opened as student, application goes to admin approval
        public bool ApplyAsTeacher { get; set; }
        public List<int>? CategoryIds { get; set; }
        public string? AboutMe { get; set; }
    }

    public class AdminCreateUserRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = UserRoles.Student; // User | Teacher | Admin
        public List<int>? CategoryIds { get; set; } // a teacher's branches
    }

    public class ResetPasswordRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class SendVerificationEmailRequest
    {
        public string Email { get; set; } = string.Empty;
    }
}