using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Business.Services;
using EdTechApi.API.Helpers;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EdTechApi.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SupportRequestsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<SupportRequestsController> _logger;

        public SupportRequestsController(AppDbContext context, IEmailService emailService, ILogger<SupportRequestsController> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        // Public form: fields are limited, exceeding request returns 400 via [ApiController] validation
        public class CreateSupportRequestDto
        {
            [StringLength(100)] public string Name { get; set; } = string.Empty;
            [StringLength(200)] public string Email { get; set; } = string.Empty;
            [StringLength(30)] public string? Phone { get; set; }
            [StringLength(4000)] public string Message { get; set; } = string.Empty;
        }

        // POST /api/supportrequests
        // Anyone (including Guest) can submit form. UserId is added if logged in.
        [HttpPost]
        [EnableRateLimiting("support")]
        public async Task<IActionResult> CreateSupportRequest([FromBody] CreateSupportRequestDto dto)
        {
            int? userId = null;
            if (User.Identity?.IsAuthenticated == true)
            {
                var username = User.GetUsername();
                
                var currentUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
                if (currentUser != null)
                {
                    userId = currentUser.Id;
                    
                    // Auto-fill name and email of logged-in user
                    dto.Name = $"{currentUser.FirstName} {currentUser.LastName}".Trim();
                    dto.Email = currentUser.Email ?? "";
                }
            }

            // Whitespace check for Guest users (only if not logged in)
            if (userId == null && (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Email)))
            {
                return BadRequest("Name and Email are required for guest users.");
            }
            // admin reply is emailed to this address; non-address text is not accepted
            if (userId == null && !EmailRule.IsValid(dto.Email))
                return BadRequest(EmailRule.Error);

            var request = new SupportRequest
            {
                UserId = userId,
                Name = dto.Name,
                Email = dto.Email,
                Phone = dto.Phone,
                Message = dto.Message,
                CreatedAt = DateTime.UtcNow,
                IsResolved = false
            };

            _context.SupportRequests.Add(request);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Support request created successfully." });
        }

        // GET /api/supportrequests
        // Only Admin can view. All support requests.
        [HttpGet]
        [Authorize(Roles = RoleNames.Admins)]
        // ?resolved= picks the open or the answered tab; q searches name, e-mail and message. Answered ones sort by reply date.
        public async Task<IActionResult> GetAllRequests([FromQuery] string? q, [FromQuery] bool? resolved,
            [FromQuery] int? page, [FromQuery] int? pageSize)
        {
            q = q?.Trim();
            var search = !string.IsNullOrEmpty(q);
            var requests = await _context.SupportRequests
                .Where(r => !r.IsDeletedByAdmin)
                .Where(r => resolved == null || r.IsResolved == resolved)
                .Where(r => !search || r.Name.Contains(q!) || r.Email.Contains(q!) || r.Message.Contains(q!))
                .OrderByDescending(x => x.IsResolved ? x.RepliedAt ?? x.CreatedAt : x.CreatedAt).ThenByDescending(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.UserId,
                    x.Name,
                    x.Email,
                    x.Phone,
                    x.Message,
                    x.CreatedAt,
                    x.IsResolved,
                    x.ReplyMessage,
                    x.RepliedAt,
                    UserRole = x.User != null ? x.User.Role : "Guest"
                })
                .ToPagedAsync(PageRequest.Require(page, pageSize));

            return this.OkPage(requests);
        }

        // GET /api/supportrequests/my-requests
        // Logged-in student/teacher can see their own requests and admin replies.
        [HttpGet("my-requests")]
        [Authorize]
        public async Task<IActionResult> GetMyRequests()
        {
            var username = User.GetUsername();

            var currentUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (currentUser == null)
            {
                return Unauthorized();
            }

            var requests = await _context.SupportRequests
                .AsNoTracking()
                .Where(x => x.UserId == currentUser.Id)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            return Ok(requests);
        }

        private const int MaxReply = 4000; // same limit as request text

        public class ReplySupportRequestDto
        {
            public string ReplyMessage { get; set; } = string.Empty;
        }

        // POST /api/supportrequests/{id}/reply
        // Reply to a request by Admin
        [HttpPost("{id}/reply")]
        [Authorize(Roles = RoleNames.Admins)]
        public async Task<IActionResult> ReplyToRequest(int id, [FromBody] ReplySupportRequestDto dto)
        {
            var reply = (dto.ReplyMessage ?? "").Trim();
            if (reply.Length == 0 || reply.Length > MaxReply) return BadRequest($"Mesaj 1-{MaxReply} karakter olmalıdır.");

            var request = await _context.SupportRequests.FindAsync(id);
            if (request == null)
            {
                return NotFound("Support request not found.");
            }

            request.ReplyMessage = reply;
            request.RepliedAt = DateTime.UtcNow;
            request.IsResolved = true;

            await _context.SaveChangesAsync();

            // reply email: not sent if registered user disabled email notifications in Settings
            var owner = request.UserId == null ? null
                : await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.UserId);
            var to = owner?.Email ?? request.Email;
            if (!string.IsNullOrWhiteSpace(to) && (owner == null || (owner.ReceiveEmailNotifications && owner.Role != UserRoles.Deleted)))
            {
                try
                {
                    await _emailService.SendEmailAsync(to, "E-Kurs destek talebiniz yanıtlandı",
                        $"Merhaba,\n\nDestek talebinize yanıt verildi:\n\n{reply}\n\nYanıtı Yardım Taleplerim sayfasında da görebilirsiniz.");
                }
                catch (Exception ex)
                {
                    // reply saved; even if email fails to send, requester sees it in app
                    _logger.LogWarning(ex, "Destek yanıtı e-postası gönderilemedi (talep {Id}).", id);
                }
            }

            return Ok(new { message = "Reply sent successfully." });
        }

        // DELETE /api/supportrequests/clear-resolved
        [HttpDelete("clear-resolved")]
        [Authorize(Roles = RoleNames.Admins)]
        public async Task<IActionResult> ClearResolvedRequests()
        {
            await _context.SupportRequests.Where(r => r.IsResolved && !r.IsDeletedByAdmin)
                .ExecuteUpdateAsync(u => u.SetProperty(r => r.IsDeletedByAdmin, true));

            return Ok(new { message = "Resolved requests cleared." });
        }

        // DELETE /api/supportrequests/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = RoleNames.Admins)]
        public async Task<IActionResult> DeleteRequest(int id)
        {
            var request = await _context.SupportRequests.FindAsync(id);
            if (request == null) return NotFound("Support request not found.");

            request.IsDeletedByAdmin = true;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Request deleted." });
        }
    }
}
