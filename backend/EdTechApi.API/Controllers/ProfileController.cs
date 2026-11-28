using Microsoft.Extensions.Logging;
﻿using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Business.Services;
using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ProfileController : ControllerBase
    {
        private readonly IStudentService _studentService;
        private readonly ITeacherService _teacherService;
        private readonly AppDbContext _context;
        private readonly IEnrollmentService _enrollmentService;
        private readonly IMemoryCache _cache;
        private readonly IEmailService _emailService;
        private readonly ILogger<ProfileController> _logger;

        public ProfileController(IStudentService studentService, ITeacherService teacherService, AppDbContext context,
            IEnrollmentService enrollmentService, IMemoryCache cache, IEmailService emailService, ILogger<ProfileController> logger)
        {
            _studentService = studentService;
            _teacherService = teacherService;
            _context = context;
            _enrollmentService = enrollmentService;
            _cache = cache;
            _emailService = emailService;
            _logger = logger;
        }

        // Raw counts for badges (learning and teaching); badge rules in UI, lib/badges.ts
        [HttpGet("achievements")]
        public async Task<IActionResult> GetAchievements()
        {
            var username = GetCurrentUsername();
            if (string.IsNullOrEmpty(username)) return Unauthorized();
            var userId = await _context.Users.Where(u => u.Username == username).Select(u => (int?)u.Id).FirstOrDefaultAsync();
            if (userId == null) return NotFound();

            var studentId = await _context.Students.Where(s => s.UserId == userId).Select(s => (int?)s.Id).FirstOrDefaultAsync();
            var teacher = await _context.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == userId);
            return Ok(new { learning = await LearningAsync(studentId), teaching = await TeachingAsync(teacher), social = await SocialAsync(userId.Value) });
        }

        // Public profile card (forum, messages, instructors) and admin view. kind: user | student | teacher.
        // In private profile, learning progress and badges are visible only to admin and owner; teaching info is already public.
        [AllowAnonymous]
        [HttpGet("public/{kind}/{id:int}")]
        public async Task<IActionResult> GetPublicProfile(string kind, int id)
        {
            int? userId = null, studentId = null;
            Teacher? teacher = null;
            switch (kind)
            {
                case "user":
                    userId = id;
                    break;
                case "student":
                    var s = await _context.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
                    if (s == null) return NotFound();
                    (studentId, userId) = (s.Id, s.UserId);
                    break;
                case "teacher":
                    teacher = await _context.Teachers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
                    if (teacher == null) return NotFound();
                    userId = teacher.UserId;
                    break;
                default:
                    return NotFound();
            }

            var user = userId == null ? null : await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user?.Role == UserRoles.Deleted || (kind == "user" && user == null))
                return NotFound();
            if (user != null)
            {
                studentId ??= await _context.Students.Where(x => x.UserId == user.Id).Select(x => (int?)x.Id).FirstOrDefaultAsync();
                teacher ??= await _context.Teachers.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == user.Id);
            }
            // a student without an account (added by admin) is not public; instructor is already visible at /egitmenler
            if (user == null && teacher == null && !User.IsAdmin()) return NotFound();

            var full = User.IsAdmin() || (user != null && (user.IsProfilePublic || user.Id == User.GetUserId()));
            var studentRow = studentId == null ? null : await _context.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == studentId);
            var taught = teacher == null ? null : await _context.Courses.AsNoTracking().Where(c => c.TeacherId == teacher.Id)
                .Select(c => new { c.Id, c.Title, c.Category, c.ImageUrl }).ToListAsync();

            return Ok(new
            {
                userId = user?.Id,
                username = user?.Username,
                firstName = user?.FirstName ?? teacher?.FirstName ?? studentRow?.FirstName,
                lastName = user?.LastName ?? teacher?.LastName ?? studentRow?.LastName,
                role = user?.Role ?? (teacher != null ? UserRoles.Teacher : UserRoles.Student),
                aboutMe = user?.AboutMe ?? teacher?.AboutMe ?? studentRow?.AboutMe,
                profilePictureUrl = user?.ProfilePictureUrl ?? teacher?.ProfilePictureUrl ?? studentRow?.ProfilePictureUrl,
                branch = teacher?.Branch,
                joinedAt = teacher?.CreatedAt ?? studentRow?.CreatedAt,
                isPrivate = !full,
                featuredBadges = full ? SplitBadges(user?.FeaturedBadges) : null,
                learning = full ? await LearningAsync(studentId) : null,
                social = full && user != null ? await SocialAsync(user.Id) : null,
                teaching = await TeachingAsync(teacher),
                taughtCourses = taught
            });
        }

        public const int MaxFeaturedBadges = 5;

        // Badges to feature on profile (max 5). Since badge rules are in UI, only format is checked.
        [HttpPut("badges")]
        public async Task<IActionResult> UpdateFeaturedBadges([FromBody] FeaturedBadgesRequest request)
        {
            var username = GetCurrentUsername();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null) return NotFound();
            var ids = (request.BadgeIds ?? new()).Select(b => b?.Trim() ?? "").Where(b => b.Length > 0).Distinct().ToList();
            if (ids.Count > MaxFeaturedBadges)
                return BadRequest($"En fazla {MaxFeaturedBadges} rozet öne çıkarılabilir.");
            if (ids.Any(b => b.Length > 64 || b.Contains(',')))
                return BadRequest("Geçersiz rozet.");
            user.FeaturedBadges = ids.Count == 0 ? null : string.Join(",", ids);
            await _context.SaveChangesAsync();
            return Ok(new { featuredBadges = ids });
        }

        private static List<string> SplitBadges(string? value) =>
            string.IsNullOrEmpty(value) ? new() : value.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

        private record LearningCourse(int CourseId, string Category, string Title, string? ImageUrl, int Percent,
            DateTime? StartedAt, DateTime? CompletedAt, string? Level = null);

        // Raw badge data. Completed courses come from permanent completion record (CourseCompletion): leaving a course,
        // refund, newly added lessons, or course deletion does not drop completion; recompleting the same course counts once.
        private async Task<object?> LearningAsync(int? studentId)
        {
            if (studentId == null) return null;
            var sid = studentId.Value;
            var enrolled = await _context.Enrollments.AsNoTracking().Where(e => e.StudentId == sid)
                .Select(e => new { e.CourseId, e.Course.Category, e.Course.Title, e.Course.ImageUrl, e.Course.Level }).ToListAsync();
            var completions = (await _enrollmentService.GetCompletionsAsync(sid)).ToDictionary(c => c.CourseId);
            var progress = await _enrollmentService.GetProgressAsync(sid, enrolled.Select(c => c.CourseId).ToList());
            var lessonTimes = await _context.LessonCompletions.Where(c => c.StudentId == sid && c.Lesson != null)
                .Select(c => new { c.Lesson!.CourseId, c.CompletedAt }).ToListAsync();
            // for speed badge: timestamp of the first completed lesson in course
            var startedAt = lessonTimes.GroupBy(x => x.CourseId).ToDictionary(g => g.Key, g => g.Min(x => x.CompletedAt));
            DateTime? Started(int id) => startedAt.TryGetValue(id, out var at) ? at : null;
            var leftIds = completions.Keys.Except(enrolled.Select(e => e.CourseId)).ToList();
            var left = await _context.Courses.AsNoTracking().Where(c => leftIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => new { c.ImageUrl, c.Level });

            var courses = enrolled.Select(e => new LearningCourse(e.CourseId, e.Category, e.Title, e.ImageUrl,
                    progress[e.CourseId].Percent, Started(e.CourseId),
                    completions.GetValueOrDefault(e.CourseId)?.CompletedAt, e.Level))
                .Concat(leftIds.Select(id => completions[id]).Select(c => new LearningCourse(c.CourseId, c.Category, c.Title,
                    left.GetValueOrDefault(c.CourseId)?.ImageUrl, 100, Started(c.CourseId), c.CompletedAt,
                    left.GetValueOrDefault(c.CourseId)?.Level)));
            return new
            {
                completedLessons = await _context.LessonCompletions.CountAsync(c => c.StudentId == sid),
                // days lessons were completed (UTC) for streak badges
                lessonDays = lessonTimes.Select(x => x.CompletedAt.ToString("yyyy-MM-dd")).Distinct().Order().ToList(),
                // watched video duration: known lengths of completed lessons
                watchedSeconds = await _context.LessonCompletions.Where(c => c.StudentId == sid && c.Lesson != null)
                    .SumAsync(c => c.Lesson!.DurationSeconds ?? 0),
                ratingsGiven = await _context.CourseRatings.CountAsync(r => r.StudentId == sid),
                courses
            };
        }

        // For community badges: for created threads and first replies to discussions (started by others), the
        // dates, accepted friend count, and likes received from others. Because numbers derive from records,
        // badges are also unlocked retroactively.
        private async Task<object> SocialAsync(int userId) => new
        {
            Threads = await _context.ForumThreads.Where(t => t.AuthorId == userId).Select(t => t.CreatedAt).ToListAsync(),
            Joined = await _context.ForumPosts.Where(p => p.AuthorId == userId && p.Thread!.AuthorId != userId)
                .GroupBy(p => p.ThreadId).Select(g => g.Min(p => p.CreatedAt)).ToListAsync(),
            Friends = await _context.Friendships.CountAsync(f => f.Status == RequestStatus.Accepted
                && (f.RequesterId == userId || f.AddresseeId == userId)),
            Likes = await _context.ForumPostLikes.CountAsync(l => l.UserId != userId
                && _context.ForumPosts.Any(p => p.Id == l.PostId && p.AuthorId == userId))
        };

        private async Task<object?> TeachingAsync(Teacher? teacher)
        {
            if (teacher == null) return null;
            var courses = await _context.Courses.Where(c => c.TeacherId == teacher.Id).Select(c => new { c.Id, c.Category }).ToListAsync();
            var courseIds = courses.Select(c => c.Id).ToList();
            var userId = teacher.UserId ?? 0;
            return new
            {
                JoinedAt = teacher.CreatedAt,
                Courses = courseIds.Count,
                Students = await _context.Enrollments.Where(e => courseIds.Contains(e.CourseId)).Select(e => e.StudentId).Distinct().CountAsync(),
                Lessons = await _context.Lessons.CountAsync(l => courseIds.Contains(l.CourseId)),
                Fields = courses.Select(c => c.Category).Distinct().Count(),
                // refunded sales are deducted (each refund records a share clawback)
                Sales = await _context.WalletTransactions.CountAsync(t => t.UserId == userId && t.Type == WalletTransactionTypes.Earning)
                        - await _context.WalletTransactions.CountAsync(t => t.UserId == userId && t.Type == WalletTransactionTypes.EarningReversal),
                Graduates = await _context.CourseCompletions.CountAsync(c => courseIds.Contains(c.CourseId)),
                RatingsReceived = await _context.CourseRatings.CountAsync(r => courseIds.Contains(r.CourseId)),
                // courses with at least 5 ratings and an average of 4,5 and above
                TopRatedCourses = await _context.CourseRatings.Where(r => courseIds.Contains(r.CourseId))
                    .GroupBy(r => r.CourseId)
                    .Select(g => new { Count = g.Count(), Average = g.Average(r => (double)r.Stars) })
                    .CountAsync(x => x.Count >= 5 && x.Average >= 4.5),
                // published video duration
                ContentSeconds = await _context.Lessons.Where(l => courseIds.Contains(l.CourseId)).SumAsync(l => l.DurationSeconds ?? 0)
            };
        }

        // Self-service account deletion; reuses the admin soft-delete so reports stay correct.
        // Current password is required: a stolen token alone cannot close the account.
        [EnableRateLimiting("auth")]
        [HttpDelete("me")]
        public async Task<IActionResult> DeleteMe([FromBody] DeleteAccountRequest request)
        {
            var username = GetCurrentUsername();
            if (string.IsNullOrEmpty(username)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null) return NotFound();
            if (UserRoles.IsAdmin(user.Role))
                return BadRequest("Yönetici hesapları buradan silinemez.");
            if (!BCrypt.Net.BCrypt.Verify(request?.CurrentPassword ?? "", user.Password))
                return BadRequest("Mevcut şifre hatalı.");

            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == user.Id);
            if (teacher != null)
            {
                await _teacherService.DeleteTeacherAsync(teacher.Id);
                return NoContent();
            }

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
            if (student != null)
            {
                await _studentService.DeleteStudentsAsync(student.Id);
                return NoContent();
            }

            await EdTechApi.Business.Services.AccountRetirement.RetireAsync(_context, user);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMe()
        {
            var username = GetCurrentUsername();
            if (string.IsNullOrEmpty(username)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null) return NotFound();

            string? branch = null;
            int? teacherId = null; // the same row the course endpoints treat as "my teacher profile"
            if (user.Role == UserRoles.Teacher || user.Role == "Eğitmen")
            {
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == user.Id);
                if (teacher != null)
                {
                    branch = teacher.Branch;
                    teacherId = teacher.Id;
                }
            }

            var response = new
            {
                source = user.Role.ToLower(),
                username = user.Username,
                email = user.Email,
                aboutMe = user.AboutMe,
                profilePictureUrl = user.ProfilePictureUrl,
                firstName = user.FirstName,
                lastName = user.LastName,
                isProfilePublic = user.IsProfilePublic,
                receiveEmailNotifications = user.ReceiveEmailNotifications,
                branch = branch,
                teacherId = teacherId,
                id = user.Id,
                featuredBadges = SplitBadges(user.FeaturedBadges)
            };

            return Ok(response);
        }

        [HttpPut("me")]
        public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileRequest request)
        {
            var username = GetCurrentUsername();
            if (string.IsNullOrEmpty(username)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null) return NotFound("Bu hesaba karşılık gelen bir kayıt bulunamadı.");
            // the profile page saves the upload as an absolute URL on this API, which is plain http in development
            var ownOrigin = $"{Request.Scheme}://{Request.Host}";
            var picture = request.ProfilePictureUrl;
            if (picture != null && picture.StartsWith(ownOrigin + "/")) picture = picture[ownOrigin.Length..];
            if (!SafeUrl.IsAllowed(picture, "/uploads/"))
                return BadRequest(SafeUrl.Error);
            if (request.AboutMe?.Length > AuthController.MaxTeacherBio)
                return BadRequest($"Özgeçmiş en fazla {AuthController.MaxTeacherBio} karakter olabilir.");
            if (request.FirstName?.Length > MaxNameLength || request.LastName?.Length > MaxNameLength)
                return BadRequest($"Ad ve soyad en fazla {MaxNameLength} karakter olabilir.");

            // Update User table
            user.AboutMe = request.AboutMe;
            user.ProfilePictureUrl = request.ProfilePictureUrl;
            user.FirstName = request.FirstName ?? user.FirstName;
            user.LastName = request.LastName ?? user.LastName;
            
            if (request.IsProfilePublic.HasValue) user.IsProfilePublic = request.IsProfilePublic.Value;
            if (request.ReceiveEmailNotifications.HasValue) user.ReceiveEmailNotifications = request.ReceiveEmailNotifications.Value;

            // Update Student table if exists
            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
            if (student != null)
            {
                student.AboutMe = request.AboutMe;
                student.ProfilePictureUrl = request.ProfilePictureUrl;
                student.FirstName = user.FirstName;
                student.LastName = user.LastName;
            }

            // Update Teacher table if exists
            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == user.Id);
            if (teacher != null)
            {
                teacher.AboutMe = request.AboutMe;
                teacher.ProfilePictureUrl = request.ProfilePictureUrl;
                teacher.FirstName = user.FirstName;
                teacher.LastName = user.LastName;

                // branch cannot be changed here: POST /api/teachers/me/branch-request submits for admin approval
            }

            await _context.SaveChangesAsync();
            if (teacher != null) await EdTechApi.Business.Services.TeacherService.SyncInstructorNameAsync(_context, teacher);
            return Ok(new { message = "Kullanıcı profili başarıyla güncellendi." });
        }

        public const int MaxNameLength = 50;

        // when password changes, the stamp derived from password hash changes; all sessions including this one close (re-login required)
        [EnableRateLimiting("auth")]
        [HttpPut("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            var username = GetCurrentUsername();
            if (string.IsNullOrEmpty(username)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null) return NotFound("Kullanıcı bulunamadı.");

            if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword ?? "", user.Password))
            {
                return BadRequest("Mevcut şifre hatalı.");
            }

            if ((request.NewPassword ?? "").Length < AuthController.MinPasswordLength)
                return BadRequest($"Yeni şifre en az {AuthController.MinPasswordLength} karakter olmalıdır.");

            user.Password = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Şifreniz başarıyla değiştirildi." });
        }

        public const int MaxEmailCodeAttempts = 5;
        private static readonly TimeSpan EmailCodeLifetime = TimeSpan.FromMinutes(10);
        private record PendingEmailChange(string Email, string Code);
        private static string EmailChangeKey(int userId) => $"email-change:{userId}";
        private static string EmailChangeFailKey(int userId) => $"email-change-fail:{userId}";

        // Email change is two-step: first request a code to the new address using current password, address changes only with that code.
        // Requiring password prevents a stolen token from moving account to its own address; code verifies address owner.
        [EnableRateLimiting("auth")]
        [HttpPost("change-email/send-code")]
        public async Task<IActionResult> SendEmailChangeCode([FromBody] EmailChangeCodeRequest request)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == User.GetUserId());
            if (user == null) return NotFound("Kullanıcı bulunamadı.");
            if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword ?? "", user.Password))
                return BadRequest("Mevcut şifre hatalı.");

            var newEmail = (request.NewEmail ?? "").Trim();
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(newEmail))
                return BadRequest("Geçerli bir e-posta adresi giriniz.");
            if (await _context.Users.AnyAsync(u => u.Email == newEmail && u.Id != user.Id))
                return BadRequest("Bu e-posta adresi zaten kullanımda.");

            // same rate limit as registration code: one code per address per minute
            var cooldownKey = $"otp-sent:{newEmail.ToLowerInvariant()}";
            if (_cache.TryGetValue(cooldownKey, out _))
                return StatusCode(429, "Bu adrese az önce kod gönderildi. Lütfen bir dakika sonra tekrar deneyin.");
            _cache.Set(cooldownKey, true, TimeSpan.FromMinutes(1));

            var code = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            _cache.Set(EmailChangeKey(user.Id), new PendingEmailChange(newEmail, code), EmailCodeLifetime);
            _cache.Remove(EmailChangeFailKey(user.Id));

            await _emailService.SendEmailAsync(newEmail, "E-Kurs E-posta Değişikliği Doğrulama Kodu", $@"
                <p>E-Kurs hesabınızın e-posta adresini bu adresle değiştirmek için doğrulama kodunuz:</p>
                <h2 style='color: #4285F4;'>{code}</h2>
                <p>Bu kod {EmailCodeLifetime.TotalMinutes:0} dakika boyunca geçerlidir. Bu isteği siz yapmadıysanız bu e-postayı yok sayın.</p>");
            return Ok(new { message = "Doğrulama kodu e-posta adresinize gönderildi." });
        }

        [EnableRateLimiting("auth")]
        [HttpPut("change-email")]
        public async Task<IActionResult> ChangeEmail([FromBody] ChangeEmailRequest request)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == User.GetUserId());
            if (user == null) return NotFound("Kullanıcı bulunamadı.");

            var newEmail = (request.NewEmail ?? "").Trim();
            var key = EmailChangeKey(user.Id);
            if (!_cache.TryGetValue(key, out PendingEmailChange? pending) || pending == null
                || pending.Code != request.VerificationCode || !string.Equals(pending.Email, newEmail, StringComparison.OrdinalIgnoreCase))
            {
                // against brute force: code becomes invalid after 5 failed attempts, a new one must be requested
                var failKey = EmailChangeFailKey(user.Id);
                var fails = _cache.Get<int>(failKey) + 1;
                _cache.Set(failKey, fails, EmailCodeLifetime);
                if (fails >= MaxEmailCodeAttempts) _cache.Remove(key);
                return BadRequest("Geçersiz veya süresi dolmuş doğrulama kodu.");
            }

            // address might have been transferred to another account after code was requested
            if (await _context.Users.AnyAsync(u => u.Email == pending.Email && u.Id != user.Id))
                return BadRequest("Bu e-posta adresi zaten kullanımda.");

            var oldEmail = user.Email;
            user.Email = pending.Email;
            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
            if (student != null) student.Email = pending.Email;
            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == user.Id);
            if (teacher != null) teacher.Email = pending.Email;
            await _context.SaveChangesAsync();
            _cache.Remove(key);
            _cache.Remove(EmailChangeFailKey(user.Id));

            // notify old address: so owner notices if they didn't make the change. Delivery failure does not revert change.
            if (!string.IsNullOrWhiteSpace(oldEmail))
            {
                try
                {
                    await _emailService.SendEmailAsync(oldEmail, "E-Kurs e-posta adresiniz değişti",
                        "<p>E-Kurs hesabınızın e-posta adresi değiştirildi. Bu değişikliği siz yapmadıysanız hemen destek ile iletişime geçin.</p>");
                }
                catch (Exception ex) { _logger.LogWarning(ex, "Could not tell the old address about user {UserId}'s e-mail change", user.Id); }
            }
            return Ok(new { message = "E-posta adresiniz başarıyla güncellendi." });
        }

        [EnableRateLimiting("auth")]
        [HttpPut("change-username")]
        public async Task<IActionResult> ChangeUsername([FromBody] ChangeUsernameRequest request)
        {
            var currentUsername = GetCurrentUsername();
            if (string.IsNullOrEmpty(currentUsername)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == currentUsername);
            if (user == null) return NotFound("Kullanıcı bulunamadı.");

            request.NewUsername = request.NewUsername?.Trim() ?? "";
            if (AuthController.UsernameError(request.NewUsername) is { } usernameError)
                return BadRequest(usernameError);

            var usernameExists = await _context.Users.AnyAsync(u => u.Username == request.NewUsername && u.Id != user.Id);
            if (usernameExists)
                return BadRequest("Bu kullanıcı adı zaten alınmış.");

            user.Username = request.NewUsername;
            await _context.SaveChangesAsync();

            // Return new token? Or just force re-login. Re-login is safer.
            return Ok(new { message = "Kullanıcı adınız güncellendi. Lütfen yeniden giriş yapın." });
        }

        private string? GetCurrentUsername()
        {
            return User.GetUsername();
        }
    }

    public class UpdateProfileRequest
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? AboutMe { get; set; }
        public string? ProfilePictureUrl { get; set; }
        public bool? IsProfilePublic { get; set; }
        public bool? ReceiveEmailNotifications { get; set; }
    }

    public class DeleteAccountRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
    }

    public class FeaturedBadgesRequest
    {
        public List<string?>? BadgeIds { get; set; }
    }

    public class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class EmailChangeCodeRequest
    {
        public string NewEmail { get; set; } = string.Empty;
        public string CurrentPassword { get; set; } = string.Empty;
    }

    public class ChangeEmailRequest
    {
        public string NewEmail { get; set; } = string.Empty;
        public string VerificationCode { get; set; } = string.Empty;
    }

    public class ChangeUsernameRequest
    {
        public string NewUsername { get; set; } = string.Empty;
    }
}