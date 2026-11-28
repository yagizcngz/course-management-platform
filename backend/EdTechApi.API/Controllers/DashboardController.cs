using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.API.Helpers;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IReportService _reports;

        public DashboardController(AppDbContext context, IReportService reports)
        {
            _context = context;
            _reports = reports;
        }

        // GET: api/dashboard/report — totals, growth and the enrollment trend for the admin Reports page
        [HttpGet("report")]
        [Authorize(Roles = RoleNames.Admins)]
        // tz: the viewer's IANA time zone (e.g. Europe/Istanbul) so months match the page's labels; UTC when missing or unknown
        public async Task<IActionResult> GetReport([FromQuery] string? tz)
        {
            var zone = tz != null && TimeZoneInfo.TryFindSystemTimeZoneById(tz, out var found) ? found : TimeZoneInfo.Utc;
            return Ok(await _reports.GetSummaryAsync(DateTime.UtcNow, zone));
        }

        [HttpGet("GuestStats")]
        public async Task<IActionResult> GetGuestStats()
        {
            var totalStudents = await _context.Students.IgnoreQueryFilters().CountAsync(s => !s.IsDeleted);
            var totalTeachers = await _context.Teachers.IgnoreQueryFilters().CountAsync(t => !t.IsDeleted);
            var totalCourses = await _context.Courses.IgnoreQueryFilters().CountAsync(c => !c.IsDeleted);

            return Ok(new
            {
                totalStudents,
                totalTeachers,
                totalCourses
            });
        }

        // GET: api/dashboard/pending-requests — the admin's pending work; the sidebar badge and the Requests page tabs read it.
        // The counts see the same rows as the lists on the Requests page (except deleted courses/teachers and requests the admin deleted).
        [HttpGet("pending-requests")]
        [Authorize(Roles = RoleNames.Admins)]
        public async Task<IActionResult> GetPendingRequests()
        {
            var teaching = await _context.TeachingRequests.CountAsync(r =>
                r.Status == RequestStatus.Pending && !r.IsDeletedByAdmin && !r.Course.IsDeleted && !r.Teacher.IsDeleted);
            var applications = await _context.TeacherApplications.CountAsync(a => a.Status == RequestStatus.Pending);
            var branches = await _context.BranchChangeRequests.CountAsync(r => r.Status == RequestStatus.Pending);
            var support = await _context.SupportRequests.CountAsync(r => !r.IsResolved && !r.IsDeletedByAdmin);

            return Ok(new { teaching, applications, branches, support, total = teaching + applications + branches + support });
        }
    }
}
