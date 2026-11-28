using EdTechApi.API.Helpers;
using EdTechApi.Core.Constants;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Controllers
{
    [Route("api/courses/{courseId}/lessons")]
    [ApiController]
    [Authorize]
    public class LessonsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly IEnrollmentService _enrollments;

        public LessonsController(AppDbContext context, IConfiguration config, IWebHostEnvironment env, IEnrollmentService enrollments)
        {
            _context = context;
            _config = config;
            _env = env;
            _enrollments = enrollments;
        }

        // Signed video stream; protected by signature because <video> tag cannot send Authorization header.
        [AllowAnonymous]
        [HttpGet("/api/lessons/stream/{file}")]
        public IActionResult Stream(string file, [FromQuery] long exp, [FromQuery] string sig)
        {
            if (file != Path.GetFileName(file) || !VideoUrlSigner.IsValid(file, exp, sig, _config["Jwt:Key"]!))
                return StatusCode(403, "Video bağlantısının süresi dolmuş veya geçersiz.");
            var path = Path.Combine(VideoUrlSigner.FolderPath(_env), file);
            if (!System.IO.File.Exists(path)) return NotFound();
            var contentType = Path.GetExtension(file).ToLowerInvariant() == ".webm" ? "video/webm" : "video/mp4";
            return PhysicalFile(path, contentType, enableRangeProcessing: true);
        }

        // Public curriculum: course id -> ordered lesson title and description (does not contain video link).
        [AllowAnonymous]
        [HttpGet("/api/lessons/outline")]
        public async Task<IActionResult> Outline() =>
            Ok((await _context.Lessons.AsNoTracking()
                    // lessons of deleted course are not listed (Course filter also applied in subquery)
                    .Where(l => _context.Courses.Any(c => c.Id == l.CourseId))
                    .OrderBy(l => l.Order).ThenBy(l => l.Id)
                    .Select(l => new { l.CourseId, l.Title, l.Description })
                    .ToListAsync())
                .GroupBy(l => l.CourseId)
                .ToDictionary(g => g.Key.ToString(), g => g.Select(l => new { l.Title, l.Description }).ToList()));

        public record LessonRequest(string Title, string? Description, string? VideoUrl, int? Order, int? DurationSeconds = null);

        // Everyone sees lesson titles; video link is only returned to enrolled student, course teacher, and admin.
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> GetAll(int courseId)
        {
            var course = await _context.Courses.Include(c => c.Teacher).FirstOrDefaultAsync(c => c.Id == courseId);
            if (course == null) return NotFound("Kurs bulunamadı.");

            var canEdit = await CanEditAsync(course);
            var studentId = await EnrolledStudentIdAsync(courseId);
            var hasAccess = canEdit || studentId != null;
            var key = _config["Jwt:Key"]!;
            var lessons = (await _context.Lessons
                .AsNoTracking()
                .Where(l => l.CourseId == courseId)
                .OrderBy(l => l.Order).ThenBy(l => l.Id)
                .ToListAsync())
                .Select(l => new
                {
                    l.Id, l.Title, l.Description, l.Order, l.DurationSeconds,
                    VideoUrl = !hasAccess || l.VideoUrl == null ? null
                        : l.VideoUrl.StartsWith(VideoUrlSigner.Prefix) ? VideoUrlSigner.Sign(l.VideoUrl, key) : l.VideoUrl,
                    // Raw value stored for edit form
                    StoredVideoUrl = canEdit ? l.VideoUrl : null
                });
            // progress is only returned to enrolled student
            var completed = studentId == null ? new List<int>() : await _context.LessonCompletions
                .Where(c => c.StudentId == studentId && c.Lesson!.CourseId == courseId).Select(c => c.LessonId).ToListAsync();
            var progress = studentId == null ? null : (await _enrollments.GetProgressAsync(studentId.Value, new[] { courseId }))[courseId];
            return Ok(new
            {
                hasAccess,
                canEdit,
                isEnrolled = studentId != null,
                completedLessonIds = completed,
                progressPercent = progress?.Percent ?? 0,
                course = new { course.Id, course.Title, course.Description, course.Instructor, course.ImageUrl, course.Price, course.Category },
                lessons
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create(int courseId, [FromBody] LessonRequest request)
        {
            var course = await _context.Courses.Include(c => c.Teacher).FirstOrDefaultAsync(c => c.Id == courseId);
            if (course == null) return NotFound("Kurs bulunamadı.");
            if (!await CanEditAsync(course)) return StatusCode(403, "Bu kursun derslerini düzenleyemezsiniz.");
            if (string.IsNullOrWhiteSpace(request.Title)) return BadRequest("Ders başlığı zorunludur.");
            if (!EdTechApi.Core.Constants.SafeUrl.IsAllowed(request.VideoUrl, VideoUrlSigner.Prefix, "/uploads/"))
                return BadRequest(EdTechApi.Core.Constants.SafeUrl.Error);

            var nextOrder = request.Order ?? (await _context.Lessons.Where(l => l.CourseId == courseId).MaxAsync(l => (int?)l.Order) ?? 0) + 1;
            var lesson = new Lesson
            {
                CourseId = courseId,
                Title = request.Title.Trim(),
                Description = request.Description,
                VideoUrl = request.VideoUrl,
                DurationSeconds = ValidDuration(request.DurationSeconds),
                Order = nextOrder
            };
            _context.Lessons.Add(lesson);
            await _context.SaveChangesAsync();
            return Ok(new { lesson.Id, lesson.Title, lesson.Description, lesson.VideoUrl, lesson.Order });
        }

        // Enrolled student completed lesson (via button or at video end); returns progress
        public const double WatchedShare = 0.85;

        [HttpPost("{id}/complete")]
        public async Task<IActionResult> Complete(int courseId, int id, [FromBody] CompleteLessonRequest? request)
        {
            var studentId = await EnrolledStudentIdAsync(courseId);
            if (studentId == null) return StatusCode(403, "Bu kursa kayıtlı değilsiniz.");
            // A video lesson completes only when at least %85 of the duration is actually watched. Client measures duration (video on server
            // is not decoded); this check stops a bypassed player and manual call, not a determined attacker.
            var hasVideo = await _context.Lessons.Where(l => l.Id == id && l.CourseId == courseId).Select(l => l.VideoUrl != null && l.VideoUrl != "").FirstOrDefaultAsync();
            // In development environment, the "Tamamlandı" button (DevOverride) bypasses video condition; for testing, ignored in production.
            var devOverride = request?.DevOverride == true && _env.IsDevelopment();
            if (hasVideo && !devOverride && (request == null || request.DurationSeconds <= 0 || request.WatchedSeconds < request.DurationSeconds * WatchedShare))
                return BadRequest("Dersi tamamlamak için videonun en az %85'ini izleyin.");
            // player-measured duration is written once to old video lesson with unknown duration (for catalog duration filter)
            if (hasVideo && request != null && ValidDuration((int)request.DurationSeconds) is int measured)
                await _context.Lessons.Where(l => l.Id == id && l.DurationSeconds == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(l => l.DurationSeconds, measured));
            try
            {
                var p = await _enrollments.CompleteLessonAsync(studentId.Value, courseId, id);
                return Ok(new { completedLessons = p.Done, totalLessons = p.Total, progressPercent = p.Percent, completed = p.IsComplete });
            }
            catch (ArgumentException ex)
            {
                return NotFound(ex.Message);
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int courseId, int id, [FromBody] LessonRequest request)
        {
            var lesson = await _context.Lessons.Include(l => l.Course).ThenInclude(c => c!.Teacher)
                .FirstOrDefaultAsync(l => l.Id == id && l.CourseId == courseId);
            // lesson of a deleted course: course filter leaves navigation empty
            if (lesson?.Course == null) return NotFound("Ders bulunamadı.");
            if (!await CanEditAsync(lesson.Course)) return StatusCode(403, "Bu kursun derslerini düzenleyemezsiniz.");
            if (string.IsNullOrWhiteSpace(request.Title)) return BadRequest("Ders başlığı zorunludur.");

            lesson.Title = request.Title.Trim();
            lesson.Description = request.Description;
            // new video invalidates old duration; if measured by form, new one is written
            if (lesson.VideoUrl != request.VideoUrl || request.DurationSeconds != null)
                lesson.DurationSeconds = ValidDuration(request.DurationSeconds);
            if (!EdTechApi.Core.Constants.SafeUrl.IsAllowed(request.VideoUrl, VideoUrlSigner.Prefix, "/uploads/"))
                return BadRequest(EdTechApi.Core.Constants.SafeUrl.Error);
            lesson.VideoUrl = request.VideoUrl;
            if (request.Order.HasValue) lesson.Order = request.Order.Value;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int courseId, int id)
        {
            var lesson = await _context.Lessons.Include(l => l.Course).ThenInclude(c => c!.Teacher)
                .FirstOrDefaultAsync(l => l.Id == id && l.CourseId == courseId);
            if (lesson?.Course == null) return NotFound("Ders bulunamadı.");
            if (!await CanEditAsync(lesson.Course)) return StatusCode(403, "Bu kursun derslerini düzenleyemezsiniz.");

            lesson.IsDeleted = true;
            lesson.DeletedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // duration outside 1 second - 6 hours is a measurement error, not saved
        private static int? ValidDuration(int? seconds) => seconds is > 0 and <= 6 * 3600 ? seconds : null;

        private async Task<bool> CanEditAsync(Course course)
        {
            if (User.IsAdmin()) return true;
            var teacherUserId = course.Teacher?.UserId;
            if (!User.IsInRole(UserRoles.Teacher) || teacherUserId == null) return false;
            var username = User.GetUsername();
            return await _context.Users.AnyAsync(u => u.Id == teacherUserId && u.Username == username);
        }

        // Student profile with active enrollment in the course; null otherwise
        private async Task<int?> EnrolledStudentIdAsync(int courseId)
        {
            var username = User.GetUsername();
            if (username == null) return null;
            return await _context.Enrollments
                .Where(e => e.CourseId == courseId && e.Student.User != null && e.Student.User.Username == username)
                .Select(e => (int?)e.StudentId).FirstOrDefaultAsync();
        }
    }

    public class CompleteLessonRequest
    {
        public double WatchedSeconds { get; set; }
        public double DurationSeconds { get; set; }
        /// <summary>Valid only in Development environment: lesson is completed without requiring watch time.</summary>
        public bool DevOverride { get; set; }
    }
}
