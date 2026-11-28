using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EdTechApi.API.Controllers
{
    // Teacher applications made during registration (there is no invite code); only admins see and decide them.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = RoleNames.Admins)]
    public class TeacherApplicationsController : ControllerBase
    {
        private readonly ITeacherApplicationService _applications;

        public TeacherApplicationsController(ITeacherApplicationService applications)
        {
            _applications = applications;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? q, [FromQuery] int? page, [FromQuery] int? pageSize) =>
            this.OkPage(await _applications.GetAllAsync(PageRequest.Require(page, pageSize), q));

        [HttpPost("{id}/approve")]
        public async Task<IActionResult> Approve(int id)
        {
            await _applications.ApproveAsync(id);
            return Ok(new { message = "Başvuru onaylandı; kullanıcı bir sonraki girişinde eğitmen olarak oturum açar." });
        }

        [HttpPost("{id}/reject")]
        public async Task<IActionResult> Reject(int id)
        {
            await _applications.RejectAsync(id);
            return Ok(new { message = "Başvuru reddedildi." });
        }
    }
}
