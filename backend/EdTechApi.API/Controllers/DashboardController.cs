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

        public DashboardController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("GuestStats")]
        public async Task<IActionResult> GetGuestStats()
        {
            var totalStudents = await _context.Students.IgnoreQueryFilters().CountAsync(s => !s.IsDeleted);
            var totalTeachers = await _context.Teachers.IgnoreQueryFilters().CountAsync(t => !t.IsDeleted);
            var totalCourses = await _context.Courses.IgnoreQueryFilters().CountAsync(c => !c.IsDeleted);

            return Ok(new
            {
                TotalStudents = totalStudents,
                TotalTeachers = totalTeachers,
                TotalCourses = totalCourses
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
