using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CoursesController : ControllerBase
    {
        private readonly ICourseService _courseService;
        private readonly AppDbContext _context;

        public CoursesController(ICourseService courseService, AppDbContext context)
        {
            _courseService = courseService;
            _context = context;
        }

        [Authorize]
        [HttpGet("recommended")]
        public async Task<IActionResult> GetRecommended([FromQuery] int count = 5)
        {
            var username = User.GetUsername();
                
            if (string.IsNullOrEmpty(username)) return Unauthorized();

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null || !UserRoles.IsParticipant(user.Role)) return StatusCode(403, "Sadece katılımcılar önerilen kursları görebilir.");

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
            if (student == null) return Ok(Array.Empty<CourseDto>());

            var recommended = await _courseService.GetRecommendedCoursesAsync(student.Id, count);
            return Ok(recommended);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] string? category, [FromQuery] bool? isFeatured,
            [FromQuery] int? page, [FromQuery] int? pageSize)
        {
            var courses = await _courseService.GetAllCoursesAsync(search, category, isFeatured, PageRequest.From(page, pageSize));
            return this.OkPage(courses);
        }

        [HttpGet("popular")]
        public async Task<IActionResult> GetPopular([FromQuery] int count = 4)
        {
            var courses = await _courseService.GetPopularCoursesAsync(count);
            return Ok(courses);
        }

        // Enrollment counts per course for catalog showcases (no auth required; no personal data)
        [HttpGet("stats")]
        public async Task<IActionResult> GetStats() => Ok(await _courseService.GetCourseStatsAsync());

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var course = await _courseService.GetCourseByIdAsync(id);
            if (course == null)
            {
                return NotFound("Kurs bulunamadı.");
            }
            return Ok(course);
        }

        // Rating summary is public; logged-in student also sees their own rating and whether they can rate
        [HttpGet("{id}/rating")]
        public async Task<IActionResult> GetRating(int id)
        {
            if (!await _context.Courses.AnyAsync(c => c.Id == id)) return NotFound("Kurs bulunamadı.");
            return Ok(await _courseService.GetRatingAsync(id, await OwnStudentIdAsync()));
        }

        public record RatingRequest(int Stars);

        [Authorize]
        [HttpPut("{id}/rating")]
        public async Task<IActionResult> Rate(int id, [FromBody] RatingRequest request)
        {
            var studentId = await OwnStudentIdAsync();
            if (studentId == null) return StatusCode(403, "Yalnızca kayıtlı olduğunuz veya bitirdiğiniz kursu puanlayabilirsiniz.");
            return Ok(await _courseService.RateAsync(studentId.Value, id, request.Stars));
        }

        [Authorize]
        [HttpDelete("{id}/rating")]
        public async Task<IActionResult> RemoveRating(int id)
        {
            var studentId = await OwnStudentIdAsync();
            if (studentId == null) return NoContent();
            return Ok(await _courseService.RemoveRatingAsync(studentId.Value, id));
        }

        // Current user's student record (created when teachers take courses); null for admin and guest
        private async Task<int?> OwnStudentIdAsync()
        {
            var username = User.GetUsername();
            if (string.IsNullOrEmpty(username) || User.IsAdmin()) return null;
            return await _context.Students
                .Where(s => s.User != null && s.User.Username == username)
                .Select(s => (int?)s.Id)
                .FirstOrDefaultAsync();
        }

        // NOTE: Previously was only "Admin". Frontend (kurslar.tsx) canManage check
        // allowed "Eğitmen", "Admin", and "superadmin" roles; therefore an Instructor
        // or superadmin logged in could see the course creation button, but backend
        // returned 403. Role list to match canManage in the frontend was
        // expanded.
        [Authorize(Roles = RoleNames.AdminsAndTeachers)]
        [HttpPost]
        public async Task<IActionResult> CreateCourse([FromBody] CourseRequest request)
        {
            if (!User.IsAdmin()) request.IsFeatured = false; // featuring is an admin decision

            // a teacher creates courses only in their own name; anyone else without a pick gets their own teacher profile, if any
            var ownTeacherId = await GetOwnTeacherIdAsync();
            if (User.IsInRole(UserRoles.Teacher))
            {
                if (ownTeacherId == null) return StatusCode(403, "Öğretmen profili bulunamadı.");
                request.TeacherId = ownTeacherId;
            }
            if (request.TeacherId is null or 0) request.TeacherId = ownTeacherId;

            var course = await _courseService.AddCourseAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = course.Id }, CourseDto.From(course));
        }

        // NOTE: For the same reason, PUT was opened to "Eğitmen" and "superadmin" roles — so teacher
        // assignment/editing can be done with these roles via CourseDetailModal.
        [Authorize(Roles = RoleNames.AdminsAndTeachers)]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCourse(int id, [FromBody] CourseRequest request)
        {
            if (User.IsInRole(UserRoles.Teacher))
            {
                var ownTeacherId = await GetOwnTeacherIdAsync();
                var ownerId = await _context.Courses.Where(c => c.Id == id).Select(c => c.TeacherId).FirstOrDefaultAsync();
                if (ownTeacherId == null || ownerId != ownTeacherId) return StatusCode(403, "Sadece kendi kurslarınızı düzenleyebilirsiniz.");
                request.TeacherId = ownTeacherId; // teacher cannot transfer the course to someone else
            }

            var success = await _courseService.UpdateCourseAsync(id, request);
            if (!success)
            {
                return NotFound("Kurs bulunamadı.");
            }
            return NoContent();
        }

        // NOTE: Previously had no [Authorize] at all, meaning even without authentication it
        // could be called. Restricted to the same set of roles as POST/PUT.
        [Authorize(Roles = RoleNames.AdminsAndTeachers)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCourse(int id)
        {
            if (User.IsInRole(UserRoles.Teacher))
            {
                var ownTeacherId = await GetOwnTeacherIdAsync();
                var ownerId = await _context.Courses.Where(c => c.Id == id).Select(c => c.TeacherId).FirstOrDefaultAsync();
                if (ownTeacherId == null || ownerId != ownTeacherId) return StatusCode(403, "Sadece kendi kurslarınızı silebilirsiniz.");
            }
            await _courseService.DeleteCourseAsync(id);
            return NoContent();
        }

        // Soft-deleted courses — for the "Silinen Kurslar" card on the Raporlar page
        [Authorize(Roles = RoleNames.Admins)]
        [HttpGet("deleted")]
        public async Task<IActionResult> GetDeletedCourses()
        {
            var deleted = await _courseService.GetDeletedCoursesAsync();
            return Ok(deleted);
        }

        private async Task<int?> GetOwnTeacherIdAsync()
        {
            var username = User.GetUsername();
            if (string.IsNullOrEmpty(username)) return null;
            return await _context.Teachers
                .Where(t => t.User != null && t.User.Username == username)
                .Select(t => (int?)t.Id)
                .FirstOrDefaultAsync();
        }
    }
}
