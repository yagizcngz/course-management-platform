using EdTechApi.API.Helpers;
using Microsoft.AspNetCore.RateLimiting;
using EdTechApi.DataAccess.Context;
using EdTechApi.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using EdTechApi.Business.Interfaces;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly AppDbContext _context;
        private readonly IMemoryCache _memoryCache;
        private readonly IEmailService _emailService;



        public AuthController(IConfiguration configuration, AppDbContext context, IMemoryCache memoryCache, IEmailService emailService)
        {
            _configuration = configuration;
            _context = context;
            _memoryCache = memoryCache;
            _emailService = emailService;
        }

        private const int MaxOtpAttempts = 5;
        public const int MinPasswordLength = 8; // registration and password change use the same rule
        private const int MinTeacherBio = 40;
        public const int MaxTeacherBio = 2000;
        private const int MaxLoginFailures = 5;
        private static readonly TimeSpan LoginLockout = TimeSpan.FromMinutes(5);
        private const string SignupPurpose = "signup", ResetPurpose = "pw-reset";
        private static readonly TimeSpan SignupCodeLifetime = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan ResetCodeLifetime = TimeSpan.FromMinutes(10);

        // One-time code sent via email: 8 characters, no confusing letters (0/O, 1/I); ~10^12 possibilities
        public const int CodeLength = 8;
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private sealed record PendingCode(string Code, DateTime ExpiresAt);
        private enum CodeCheck { Ok, Wrong, Locked }

        private static string CodeKey(string purpose, string email) => $"{purpose}:{email.Trim().ToLowerInvariant()}";

        // If an unexpired code exists, the same one is resent: someone else's "kod gönder" cannot change the owner's code
        private PendingCode IssueCode(string purpose, string email, TimeSpan lifetime)
        {
            var key = CodeKey(purpose, email);
            if (_memoryCache.TryGetValue(key, out PendingCode? live) && live!.ExpiresAt > DateTime.UtcNow) return live;
            var code = new string(Enumerable.Range(0, CodeLength)
                .Select(_ => CodeAlphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray());
            var fresh = new PendingCode(code, DateTime.UtcNow + lifetime);
            _memoryCache.Set(key, fresh, lifetime);
            return fresh;
        }

        // Failed attempts are counted per address + client (IP): attempts by a stranger do not exhaust the owner's 5 attempts.
        // Counter is tied to the code; a locked client requests a new code once the code expires.
        private CodeCheck CheckCode(string purpose, string email, string? typed)
        {
            if (!_memoryCache.TryGetValue(CodeKey(purpose, email), out PendingCode? live) || live == null) return CodeCheck.Wrong;
            var failKey = $"{CodeKey(purpose, email)}:fail:{HttpContext.Connection.RemoteIpAddress}:{live.Code}";
            var fails = _memoryCache.TryGetValue(failKey, out int f) ? f : 0;
            if (fails >= MaxOtpAttempts) return CodeCheck.Locked;
            // spaces, dashes, and lowercase letters are accepted ("abcd-2345")
            if (new string((typed ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant() == live.Code) return CodeCheck.Ok;
            _memoryCache.Set(failKey, fails + 1, live.ExpiresAt);
            return fails + 1 >= MaxOtpAttempts ? CodeCheck.Locked : CodeCheck.Wrong;
        }

        private IActionResult CodeError(CodeCheck check) => BadRequest(check == CodeCheck.Locked
            ? "Çok fazla hatalı kod denemesi. Kodun süresi dolunca yeni kod isteyin."
            : "Geçersiz veya süresi dolmuş doğrulama kodu.");

        private static int MinutesLeft(PendingCode code) => (int)Math.Ceiling((code.ExpiresAt - DateTime.UtcNow).TotalMinutes);

        [EnableRateLimiting("auth")]
        [HttpPost("send-verification-email")]
        public async Task<IActionResult> SendVerificationEmail([FromBody] SendVerificationEmailRequest request)
        {
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.Email))
                return BadRequest("Geçerli bir e-posta adresi giriniz.");

            var emailExists = await _context.Users.AnyAsync(u => u.Email == request.Email);
            if (emailExists)
                return BadRequest("Bu e-posta adresi zaten kullanımda.");

            // one code per minute to the same address: per-IP limit does not stop filling someone's inbox from different IPs
            var cooldownKey = $"otp-sent:{request.Email.ToLowerInvariant()}";
            if (_memoryCache.TryGetValue(cooldownKey, out _))
                return StatusCode(429, "Bu adrese az önce kod gönderildi. Lütfen bir dakika sonra tekrar deneyin.");
            _memoryCache.Set(cooldownKey, true, TimeSpan.FromMinutes(1));

            var code = IssueCode(SignupPurpose, request.Email, SignupCodeLifetime);

            var subject = "E-Kurs Kayıt Doğrulama Kodu";
            var body = $@"
                <h3>E-Kurs Sistemine Hoş Geldiniz!</h3>
                <p>Kayıt işleminizi tamamlamak için doğrulama kodunuz:</p>
                <h2 style='color: #4285F4; letter-spacing: 4px;'>{code.Code}</h2>
                <p>Bu kod {MinutesLeft(code)} dakika boyunca geçerlidir.</p>
            ";

            await _emailService.SendEmailAsync(request.Email, subject, body);

            return Ok(new
            {
                message = "Doğrulama kodu e-posta adresinize gönderildi.",
                expiresInSeconds = (int)(code.ExpiresAt - DateTime.UtcNow).TotalSeconds
            });
        }

        // Public registration: only creates student accounts; instructor applicant's request goes to admin approval.
        // Admin or instructor accounts are never created from this endpoint under any condition (see AdminCreate).
        [EnableRateLimiting("auth")]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            var check = CheckCode(SignupPurpose, request.Email, request.VerificationCode);
            if (check != CodeCheck.Ok) return CodeError(check);
            // code is not deleted here: remains valid during its 5-minute duration, so that in case of a taken username
            // validation error, user can retry without requesting a new code; deleted once registration completes

            var invalid = await ValidateAccountAsync(request.Email, request.Username, request.Password);
            if (invalid != null) return BadRequest(invalid);

            // Instructor application: branch must be an existing category, bio must be as long as a short resume
            var branch = request.Branch?.Trim();
            var aboutMe = request.AboutMe?.Trim();
            if (request.ApplyAsTeacher)
            {
                if (string.IsNullOrEmpty(branch) || !await _context.Categories.AnyAsync(c => c.Name == branch))
                    return BadRequest("Lütfen listeden bir branş seçin.");
                if (string.IsNullOrEmpty(aboutMe) || aboutMe.Length < MinTeacherBio)
                    return BadRequest($"Eğitmen başvurusu için en az {MinTeacherBio} karakterlik bir özgeçmiş yazın.");
                if (aboutMe.Length > MaxTeacherBio)
                    return BadRequest($"Özgeçmiş en fazla {MaxTeacherBio} karakter olabilir.");
            }

            var newUser = await CreateAccountAsync(request.FirstName, request.LastName, request.Username, request.Email,
                request.Password, "User", null, request.ApplyAsTeacher ? aboutMe : null,
                request.ApplyAsTeacher ? new TeacherApplication { Branch = branch!, AboutMe = aboutMe! } : null);

            // If registration was successful, we delete the code from cache (single use)
            _memoryCache.Remove(CodeKey(SignupPurpose, request.Email));

            return Ok(new
            {
                message = request.ApplyAsTeacher
                    ? "Hesabınız oluşturuldu. Eğitmen başvurunuz yönetici onayına gönderildi; onaylanana kadar öğrenci olarak giriş yapabilirsiniz."
                    : "Kullanıcı başarıyla oluşturuldu.",
                role = newUser.Role,
                teacherApplication = request.ApplyAsTeacher ? "Pending" : null
            });
        }

        // Password reset: code goes only to registered address; response does not state whether account exists
        [EnableRateLimiting("auth")]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] SendVerificationEmailRequest request)
        {
            var email = (request.Email ?? "").Trim();
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
                return BadRequest("Geçerli bir e-posta adresi giriniz.");

            var key = email.ToLowerInvariant();
            if (_memoryCache.TryGetValue($"{ResetPurpose}-sent:{key}", out _))
                return StatusCode(429, "Bu adrese az önce kod gönderildi. Lütfen bir dakika sonra tekrar deneyin.");
            _memoryCache.Set($"{ResetPurpose}-sent:{key}", true, TimeSpan.FromMinutes(1));

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == key);
            if (user != null && user.Role != EdTechApi.Business.Services.AccountRetirement.DeletedRole)
            {
                var code = IssueCode(ResetPurpose, email, ResetCodeLifetime);
                await _emailService.SendEmailAsync(user.Email!, "E-Kurs Şifre Sıfırlama Kodu", $@"
                <h3>Şifre sıfırlama isteği</h3>
                <p>Şifrenizi sıfırlamak için kodunuz:</p>
                <h2 style='color: #4285F4; letter-spacing: 4px;'>{code.Code}</h2>
                <p>Bu kod {MinutesLeft(code)} dakika boyunca geçerlidir. İsteği siz yapmadıysanız bu e-postayı yok sayın.</p>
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
            var check = CheckCode(ResetPurpose, email, request.Code);
            if (check != CodeCheck.Ok) return CodeError(check);
            if ((request.NewPassword ?? "").Length < MinPasswordLength)
                return BadRequest($"Şifre en az {MinPasswordLength} karakter olmalıdır.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == key);
            _memoryCache.Remove(CodeKey(ResetPurpose, email));
            if (user == null || user.Role == EdTechApi.Business.Services.AccountRetirement.DeletedRole)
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
            if (request.Role is not ("User" or "Teacher" or "Admin"))
                return BadRequest("Geçersiz rol.");
            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
                return BadRequest("Ad ve soyad zorunludur.");
            var invalid = await ValidateAccountAsync(request.Email, request.Username, request.Password);
            if (invalid != null) return BadRequest(invalid);

            var user = await CreateAccountAsync(request.FirstName.Trim(), request.LastName.Trim(), request.Username.Trim(),
                request.Email.Trim(), request.Password, request.Role, request.Branch?.Trim(), null, null);
            return Ok(new { message = "Kullanıcı oluşturuldu.", user.Id, role = user.Role });
        }

        private async Task<string?> ValidateAccountAsync(string email, string username, string password)
        {
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
                return "Geçerli bir e-posta adresi giriniz.";
            if (string.IsNullOrWhiteSpace(username))
                return "Kullanıcı adı zorunludur.";
            if (UsernameError(username) is { } usernameError)
                return usernameError;
            if ((password ?? "").Length < MinPasswordLength)
                return $"Şifre en az {MinPasswordLength} karakter olmalıdır.";
            if (await _context.Users.AnyAsync(u => u.Username == username))
                return "Bu kullanıcı adı zaten alınmış.";
            if (await _context.Users.AnyAsync(u => u.Email == email))
                return "Bu e-posta adresi zaten kullanımda.";
            return null;
        }

        // Letters, digits, _ . - and 3-30 characters. "@" forbidden: since login is also by email, if someone else's email
        // becomes a username, two accounts will match the same input.
        public static string? UsernameError(string? username) =>
            System.Text.RegularExpressions.Regex.IsMatch(username ?? "", @"^[\p{L}\p{N}_.\-]{3,30}$")
                ? null : "Geçerli bir kullanıcı adı giriniz.";

        // BCrypt runs even when there is no matching user: response time does not give away whether account exists
        private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("timing-equaliser");

        // Login account and role-appropriate profile (student or instructor) are created in a single transaction
        private async Task<User> CreateAccountAsync(string firstName, string lastName, string username, string email,
            string password, string role, string? branch, string? aboutMe, TeacherApplication? application)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            var newUser = new User
            {
                Username = username,
                Password = BCrypt.Net.BCrypt.HashPassword(password),
                Role = role,
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                AboutMe = aboutMe
            };
            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            var yearPrefix = DateTime.UtcNow.ToString("yy");
            if (role == "User")
            {
                var student = new Student { FirstName = firstName, LastName = lastName, Email = email, UserId = newUser.Id };
                _context.Students.Add(student);
                await _context.SaveChangesAsync();
                student.StudentNumber = yearPrefix + student.Id.ToString().PadLeft(7, '0');
                if (application != null)
                {
                    application.UserId = newUser.Id;
                    _context.TeacherApplications.Add(application);
                }
                await _context.SaveChangesAsync();
            }
            else if (role == "Teacher")
            {
                var teacher = new Teacher { FirstName = firstName, LastName = lastName, Email = email, UserId = newUser.Id, Branch = branch };
                _context.Teachers.Add(teacher);
                await _context.SaveChangesAsync();
                teacher.TeacherNumber = yearPrefix + teacher.Id.ToString().PadLeft(7, '0');
                await _context.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            return newUser;
        }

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
            if (user == null || user.Role == EdTechApi.Business.Services.AccountRetirement.DeletedRole || !passwordOk)
            {
                _memoryCache.Set(lockKey, failures + 1, LoginLockout);
                return Unauthorized("Geçersiz kullanıcı adı veya şifre.");
            }
            _memoryCache.Remove(lockKey);

            var tokenString = GenerateJwtToken(user);
            return Ok(new { token = tokenString });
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

        private string GenerateJwtToken(User user)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                // identity is the immutable Id; username is carried only for display in the UI
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimsPrincipalExtensions.DisplayUsernameClaim, user.Username),
                new Claim(ClaimsPrincipalExtensions.SecurityStampClaim, ClaimsPrincipalExtensions.SecurityStamp(user.Password)),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}".Trim()),
                new Claim(ClaimTypes.Email, user.Email ?? ""),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(180),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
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
        public string? Branch { get; set; }
        public string? AboutMe { get; set; }
    }

    public class AdminCreateUserRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = "User"; // User | Teacher | Admin
        public string? Branch { get; set; }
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