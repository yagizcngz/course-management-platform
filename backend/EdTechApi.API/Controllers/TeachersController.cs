using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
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
        public async Task<IActionResult> GetAll([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            var teachers = await _teacherService.GetAllTeachersAsync(PageRequest.From(page, pageSize));
            return this.OkPage(teachers with { Items = teachers.Items.Select(HidePrivate).ToList() });
        }

        // E-mail and teacher number are returned only to admins and the teacher themselves
        private TeacherDto HidePrivate(TeacherDto t) =>
            User.IsAdmin() || (t.UserId != null && t.UserId == User.GetUserId()) ? t : t with { Email = "", TeacherNumber = "" };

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

        public record BranchChangeBody(List<int>? CategoryIds);

        [Authorize(Roles = UserRoles.Teacher)]
        [HttpPost("me/branch-request")]
        public async Task<IActionResult> RequestBranchChange([FromBody] BranchChangeBody body)
        {
            var teacherId = await OwnTeacherIdAsync();
            if (teacherId == null) return NotFound("Öğretmen profili bulunamadı.");
            return Ok(await _teacherService.RequestBranchChangeAsync(teacherId.Value, body.CategoryIds));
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
        public async Task<IActionResult> ApproveBranchRequest(int id)
        {
            await _teacherService.ReviewBranchRequestAsync(id, true);
            return NoContent();
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("branch-requests/{id}/reject")]
        public async Task<IActionResult> RejectBranchRequest(int id)
        {
            await _teacherService.ReviewBranchRequestAsync(id, false);
            return NoContent();
        }

        private Task<int?> OwnTeacherIdAsync()
        {
            var username = User.GetUsername();
            return _context.Teachers.Where(t => t.User != null && t.User.Username == username)
                .Select(t => (int?)t.Id).FirstOrDefaultAsync();
        }

        // Courses the logged-in teacher teaches ("Verdiğim Kurslar" page)
        [Authorize(Roles = UserRoles.Teacher)]
        [HttpGet("me/courses")]
        public async Task<IActionResult> GetMyCourses()
        {
            var userId = User.GetUserId();
            if (userId == null) return Unauthorized();
            var courses = await _teacherService.GetCoursesForUserAsync(userId.Value);
            return courses == null ? NotFound("Öğretmen profili bulunamadı.") : Ok(courses);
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
            // split: one join over branches and courses would return branches x courses rows per teacher
            var teachers = await _context.Teachers.AsNoTracking().AsSplitQuery()
                .OrderBy(t => t.FirstName).ThenBy(t => t.LastName)
                .Select(t => new
                {
                    t.Id,
                    t.FirstName,
                    t.LastName,
                    Branch = string.Join(", ", t.Categories.OrderBy(c => c.Name).Select(c => c.Name)),
                    AboutMe = t.User == null || t.User.IsProfilePublic ? t.AboutMe : null,
                    ProfilePictureUrl = t.User == null || t.User.IsProfilePublic ? t.ProfilePictureUrl : null,
                    Courses = t.Courses.Select(c => new { c.Id, c.Title, Category = c.Category.Name }).ToList()
                })
                .ToListAsync();
            return Ok(teachers);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var teacher = await _teacherService.GetTeacherByIdAsync(id);
            return teacher == null ? NotFound("Öğretmen bulunamadı.") : Ok(HidePrivate(teacher));
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost]
        public async Task<IActionResult> CreateTeacher([FromBody] TeacherRequest request)
        {
            if (!PictureUrl.IsAllowed(Request, request.ProfilePictureUrl)) return BadRequest(SafeUrl.Error);
            var teacher = await _teacherService.AddTeacherAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = teacher.Id }, teacher);
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateTeacher(int id, [FromBody] TeacherRequest request)
        {
            if (!PictureUrl.IsAllowed(Request, request.ProfilePictureUrl)) return BadRequest(SafeUrl.Error);
            return await _teacherService.UpdateTeacherAsync(id, request) ? NoContent() : NotFound("Öğretmen bulunamadı.");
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