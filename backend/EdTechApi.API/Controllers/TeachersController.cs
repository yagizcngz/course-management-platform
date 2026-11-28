using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class TeachersController : ControllerBase
    {
        private readonly ITeacherService _teacherService;
        private readonly AppDbContext _context;

        public TeachersController(ITeacherService teacherService, AppDbContext context)
        {
            _teacherService = teacherService;
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var teachers = await _teacherService.GetAllTeachersAsync();
            foreach (var t in teachers) HidePrivate(t);
            return Ok(teachers);
        }

        // Email and instructor number are returned only to admin and instructor themselves (enrollment not tracked, not saved)
        private void HidePrivate(Teacher t)
        {
            if (User.IsAdmin() || (t.UserId != null && t.UserId == User.GetUserId())) return;
            t.Email = "";
            t.TeacherNumber = "";
        }

        // --- Branch change requests: teacher cannot change branch directly, admin approves ---

        [Authorize(Roles = UserRoles.Teacher)]
        [HttpGet("me/branch-request")]
        public async Task<IActionResult> GetMyBranchRequest()
        {
            var teacherId = await OwnTeacherIdAsync();
            if (teacherId == null) return NotFound("Öğretmen profili bulunamadı.");
            var request = await _teacherService.GetLatestBranchRequestAsync(teacherId.Value);
            return request == null ? NoContent() : Ok(request);
        }

        public record BranchChangeBody(string? Branch);

        [Authorize(Roles = UserRoles.Teacher)]
        [HttpPost("me/branch-request")]
        public async Task<IActionResult> RequestBranchChange([FromBody] BranchChangeBody body)
        {
            var teacherId = await OwnTeacherIdAsync();
            if (teacherId == null) return NotFound("Öğretmen profili bulunamadı.");
            return await Run(async () => Ok(await _teacherService.RequestBranchChangeAsync(teacherId.Value, body.Branch)));
        }

        [Authorize(Roles = UserRoles.Teacher)]
        [HttpDelete("me/branch-request")]
        public async Task<IActionResult> CancelBranchRequest()
        {
            var teacherId = await OwnTeacherIdAsync();
            if (teacherId == null) return NotFound("Öğretmen profili bulunamadı.");
            await _teacherService.CancelBranchRequestAsync(teacherId.Value);
            return NoContent();
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpGet("branch-requests")]
        public async Task<IActionResult> GetBranchRequests([FromQuery] bool pendingOnly = false) =>
            Ok(await _teacherService.GetBranchRequestsAsync(pendingOnly));

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("branch-requests/{id}/approve")]
        public Task<IActionResult> ApproveBranchRequest(int id) =>
            Run(async () => { await _teacherService.ReviewBranchRequestAsync(id, true); return NoContent(); });

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("branch-requests/{id}/reject")]
        public Task<IActionResult> RejectBranchRequest(int id) =>
            Run(async () => { await _teacherService.ReviewBranchRequestAsync(id, false); return NoContent(); });

        // service rule errors: not found -> 404, invalid input or rule -> 400
        private static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try { return await action(); }
            catch (KeyNotFoundException ex) { return new NotFoundObjectResult(ex.Message); }
            catch (ArgumentException ex) { return new BadRequestObjectResult(ex.Message); }
            catch (InvalidOperationException ex) { return new BadRequestObjectResult(ex.Message); }
        }

        private Task<int?> OwnTeacherIdAsync()
        {
            var username = User.GetUsername();
            return _context.Teachers.Where(t => t.User != null && t.User.Username == username)
                .Select(t => (int?)t.Id).FirstOrDefaultAsync();
        }

        // Dashboard data per course for logged-in instructor (Instructor Dashboard page)
        [Authorize(Roles = UserRoles.Teacher)]
        [HttpGet("me/analytics")]
        public async Task<IActionResult> GetMyAnalytics()
        {
            var userId = User.GetUserId();
            if (userId == null) return Unauthorized();
            var rows = await _teacherService.GetAnalyticsForUserAsync(userId.Value);
            return rows == null ? NotFound() : Ok(rows);
        }

        // Student list and progress of a course on instructor dashboard (only their own course)
        [Authorize(Roles = UserRoles.Teacher)]
        [HttpGet("me/analytics/{courseId}/students")]
        public async Task<IActionResult> GetMyCourseStudents(int courseId)
        {
            var userId = User.GetUserId();
            if (userId == null) return Unauthorized();
            var rows = await _teacherService.GetCourseStudentsForUserAsync(userId.Value, courseId);
            return rows == null ? NotFound("Kurs bulunamadı.") : Ok(rows);
        }

        // Instructor showcase visible to guests: email, number, and account info are not returned.
        // Biography and photo of teacher with private profile (IsProfilePublic=false) are not displayed.
        [AllowAnonymous]
        [HttpGet("public")]
        public async Task<IActionResult> GetPublic()
        {
            var teachers = await _context.Teachers.AsNoTracking()
                .OrderBy(t => t.FirstName).ThenBy(t => t.LastName)
                .Select(t => new
                {
                    t.Id,
                    t.FirstName,
                    t.LastName,
                    t.Branch,
                    AboutMe = t.User == null || t.User.IsProfilePublic ? t.AboutMe : null,
                    ProfilePictureUrl = t.User == null || t.User.IsProfilePublic ? t.ProfilePictureUrl : null,
                    Courses = t.Courses.Select(c => new { c.Id, c.Title, c.Category }).ToList()
                })
                .ToListAsync();
            return Ok(teachers);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var teacher = await _teacherService.GetTeacherByIdAsync(id);
            if (teacher == null)
            {
                return NotFound("Öğretmen bulunamadı.");
            }
            _context.Entry(teacher).State = EntityState.Detached;
            HidePrivate(teacher);
            return Ok(teacher);
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost]
        public async Task<IActionResult> CreateTeacher([FromBody] Teacher newTeacher)
        {
            // Branch, to allow matching with course categories, from a fixed list
            // must be selected — free text is no longer accepted.
            var category = await _context.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == (newTeacher.Branch ?? "").ToLower());
            if (category == null)
            {
                var allCategories = await _context.Categories.Select(c => c.Name).ToListAsync();
                return BadRequest($"Geçersiz branş. Lütfen şu değerlerden birini seçin: {string.Join(", ", allCategories)}");
            }
            newTeacher.Branch = category.Name;
            // Ignore relationship/system fields from body (over-posting)
            newTeacher.Id = 0; newTeacher.User = null; newTeacher.UserId = null; newTeacher.IsDeleted = false;
            newTeacher.Courses = new List<Course>();

            await _teacherService.AddTeacherAsync(newTeacher);
            // same number format as registration and application approval: year + 7-digit ID
            newTeacher.TeacherNumber = DateTime.UtcNow.ToString("yy") + newTeacher.Id.ToString().PadLeft(7, '0');
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetById), new { id = newTeacher.Id }, newTeacher);
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateTeacher(int id, [FromBody] Teacher updatedTeacher)
        {
            // Branch, to allow matching with course categories, from a fixed list
            // must be selected — free text is no longer accepted.
            // Branch can be multiple comma-separated branches; each must be from list
            var allCategoryNames = await _context.Categories.Select(c => c.Name).ToListAsync();
            var requested = (updatedTeacher.Branch ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var normalized = requested.Select(b => allCategoryNames.FirstOrDefault(n => string.Equals(n, b, StringComparison.OrdinalIgnoreCase))).ToList();
            if (normalized.Count == 0 || normalized.Any(n => n == null))
            {
                return BadRequest($"Geçersiz branş. Lütfen şu değerlerden birini seçin: {string.Join(", ", allCategoryNames)}");
            }
            var normalizedBranch = string.Join(", ", normalized);
            updatedTeacher.Branch = normalizedBranch;

            var existingTeacher = await _teacherService.GetTeacherByIdAsync(id);
            if (existingTeacher == null)
            {
                return NotFound("Öğretmen bulunamadı.");
            }

            // If branch is actually being changed and matching teacher's current (old) branch,
            // there are still course(s) assigned to them, do not allow change — otherwise those courses
            // become "yetim" records that do not match teacher's new branch.
            var removedBranches = (existingTeacher.Branch ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(b => !normalized.Contains(b, StringComparer.OrdinalIgnoreCase)).ToList();
            if (removedBranches.Count > 0)
            {
                var coursesInCurrentBranch = await _context.Courses
                    .Where(c => c.TeacherId == id && removedBranches.Contains(c.Category))
                    .ToListAsync();

                if (coursesInCurrentBranch.Any())
                {
                    var titles = string.Join(", ", coursesInCurrentBranch.Select(c => c.Title ?? "Bilinmeyen Kurs"));
                    return BadRequest(
                        $"Bu öğretmenin branşı değiştirilemez: '{existingTeacher.Branch}' branşındaki şu kurs(lar)a hâlâ atanmış: {titles}. Önce bu kursları başka bir eğitmene atayın, sonra branşı değiştirin.");
                }
            }

            var success = await _teacherService.UpdateTeacherAsync(id, updatedTeacher);
            if (!success)
            {
                return NotFound("Öğretmen bulunamadı.");
            }
            return NoContent();
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTeacher(int id)
        {
            await _teacherService.DeleteTeacherAsync(id);
            return NoContent();
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("bulk-delete")]
        public async Task<IActionResult> DeleteMultipleTeachers([FromBody] List<int> ids)
        {
            if (ids == null || !ids.Any()) return BadRequest("Silinecek öğretmen seçilmedi.");

            foreach (var id in ids)
            {
                await _teacherService.DeleteTeacherAsync(id);
            }

            return Ok();
        }

        // Soft-deleted teachers — for "Silinen Öğretmenler" card on Reports page
        [Authorize(Roles = RoleNames.Admins)]
        [HttpGet("deleted")]
        public async Task<IActionResult> GetDeletedTeachers()
        {
            var deleted = await _teacherService.GetDeletedTeachersAsync();
            return Ok(deleted);
        }
    }
}