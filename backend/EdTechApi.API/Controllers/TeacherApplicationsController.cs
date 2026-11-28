using EdTechApi.Core.Constants;
using EdTechApi.API.Helpers;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Controllers
{
    // Instructor applications made without invite code during registration; only admin sees and decides.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class TeacherApplicationsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public TeacherApplicationsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (!User.IsAdmin()) return StatusCode(403, "Admin access required.");
            var list = await _context.TeacherApplications.AsNoTracking()
                .OrderBy(a => a.Status != RequestStatus.Pending).ThenByDescending(a => a.CreatedAt)
                .Select(a => new
                {
                    a.Id,
                    a.UserId,
                    a.User.Username,
                    FullName = a.User.FirstName + " " + a.User.LastName,
                    a.User.Email,
                    a.Branch,
                    a.AboutMe,
                    a.Status,
                    a.CreatedAt
                })
                .ToListAsync();
            return Ok(list);
        }

        [HttpPost("{id}/approve")]
        public async Task<IActionResult> Approve(int id)
        {
            if (!User.IsAdmin()) return StatusCode(403, "Admin access required.");
            var app = await _context.TeacherApplications.Include(a => a.User).FirstOrDefaultAsync(a => a.Id == id);
            if (app == null) return NotFound();
            if (app.Status != RequestStatus.Pending) return BadRequest("Başvuru zaten sonuçlandırılmış.");

            // two records required for new profile number; if error occurs in between, no partial approval remains
            await using var tx = await _context.Database.BeginTransactionAsync();
            var user = app.User;
            if (user.Role == UserRoles.Student) user.Role = UserRoles.Teacher;
            if (string.IsNullOrWhiteSpace(user.AboutMe)) user.AboutMe = app.AboutMe;

            // if there is a previously deleted teacher profile it is restored, otherwise created with application info
            var teacher = await _context.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.UserId == user.Id);
            if (teacher == null)
            {
                teacher = new Teacher
                {
                    FirstName = user.FirstName, LastName = user.LastName, Email = user.Email, UserId = user.Id,
                    Branch = app.Branch, AboutMe = app.AboutMe, ProfilePictureUrl = user.ProfilePictureUrl,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Teachers.Add(teacher);
                await _context.SaveChangesAsync();
                teacher.TeacherNumber = DateTime.UtcNow.ToString("yy") + teacher.Id.ToString().PadLeft(7, '0');
            }
            else
            {
                teacher.IsDeleted = false;
                teacher.DeletedAt = null;
                if (string.IsNullOrWhiteSpace(teacher.Branch)) teacher.Branch = app.Branch;
                if (string.IsNullOrWhiteSpace(teacher.AboutMe)) teacher.AboutMe = app.AboutMe;
            }

            // account is single-role: student profile created during application is retired and detached from account,
            // otherwise deleting account (deleting teacher also removes User) hits Students -> Users FK
            foreach (var s in await _context.Students.IgnoreQueryFilters().Where(s => s.UserId == user.Id).ToListAsync())
            {
                s.UserId = null;
                s.IsDeleted = true;
                s.DeletedAt ??= DateTime.UtcNow;
            }

            app.Status = RequestStatus.Approved;
            app.ReviewedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { message = "Başvuru onaylandı; kullanıcı bir sonraki girişinde eğitmen olarak oturum açar." });
        }

        [HttpPost("{id}/reject")]
        public async Task<IActionResult> Reject(int id)
        {
            if (!User.IsAdmin()) return StatusCode(403, "Admin access required.");
            var app = await _context.TeacherApplications.FindAsync(id);
            if (app == null) return NotFound();
            if (app.Status != RequestStatus.Pending) return BadRequest("Başvuru zaten sonuçlandırılmış.");
            app.Status = RequestStatus.Rejected;
            app.ReviewedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok(new { message = "Başvuru reddedildi." });
        }
    }
}
