using EdTechApi.Business.Services;
using EdTechApi.Core.Constants;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class WalletController : ControllerBase
    {
        private readonly IWalletService _walletService;
        private readonly AppDbContext _context;
        private readonly bool _simulatedTopUp;

        public WalletController(IWalletService walletService, AppDbContext context, IConfiguration configuration, IWebHostEnvironment env)
        {
            _walletService = walletService;
            _context = context;
            _simulatedTopUp = SimulatedTopUpEnabled(configuration, env);
        }

        // Simulated top-up: balance increases without actual payment. Enabled in development; test/staging environment
        // can enable via Wallet:SimulatedTopUp=true; never enabled in Production with any setting (until real payment provider is integrated).
        public static bool SimulatedTopUpEnabled(IConfiguration configuration, IWebHostEnvironment env) =>
            !env.IsProduction() && (configuration.GetValue<bool?>("Wallet:SimulatedTopUp") ?? env.IsDevelopment());

        public record TopUpRequest(decimal Amount);

        [HttpGet("me")]
        public async Task<IActionResult> GetMine()
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == User.GetUserId());
            if (user == null) return Unauthorized();
            var transactions = await _walletService.GetTransactionsAsync(user.Id);
            var ownedCourseIds = await _walletService.GetOwnedCourseIdsAsync(user.Id);
            var purchases = await _walletService.GetActivePurchasesAsync(user.Id);
            var refundableCourseIds = purchases.Where(p => p.Refundable).Select(p => p.CourseId).ToList();
            // totals from entire history (list is limited to last 100 transactions): net spending and instructor earnings minus refunds
            var mine = _context.WalletTransactions.Where(t => t.UserId == user.Id);
            var spent = -await mine.Where(t => t.Type == WalletTransactionTypes.Purchase || t.Type == WalletTransactionTypes.Refund).SumAsync(t => t.Amount);
            var earned = await mine.Where(t => t.Type == WalletTransactionTypes.Earning || t.Type == WalletTransactionTypes.EarningReversal).SumAsync(t => t.Amount);
            return Ok(new
            {
                balance = user.Balance, transactions, ownedCourseIds, refundableCourseIds, purchases, spent, earned,
                refundWindowDays = (int)WalletService.RefundWindow.TotalDays,
                topUpEnabled = _simulatedTopUp
            });
        }

        [HttpPost("top-up")]
        public async Task<IActionResult> TopUp([FromBody] TopUpRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
        {
            if (!_simulatedTopUp) return NotFound();
            if (idempotencyKey?.Length > 100) return BadRequest();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == User.GetUserId());
            if (user == null) return Unauthorized();
            if (!UserRoles.IsParticipant(user.Role))
                return StatusCode(403, "Sadece katılımcılar cüzdan kullanabilir.");
            var balance = await _walletService.TopUpAsync(user.Id, request.Amount, idempotencyKey);
            return Ok(new { balance });
        }

        [HttpPost("purchase/{courseId}")]
        public async Task<IActionResult> Purchase(int courseId)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == User.GetUserId());
            if (user == null) return Unauthorized();
            if (!UserRoles.IsParticipant(user.Role))
                return StatusCode(403, "Sadece katılımcılar kurs satın alabilir.");
            var balance = await _walletService.PurchaseCourseAsync(user, courseId);
            return Ok(new { balance, message = "Kurs satın alındı." });
        }

        [HttpPost("refund/{courseId}")]
        public async Task<IActionResult> Refund(int courseId)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == User.GetUserId());
            if (user == null) return Unauthorized();
            var balance = await _walletService.RefundCourseAsync(user, courseId);
            return Ok(new { balance, message = "İade edildi." });
        }

        // Admin summary: sales count, total revenue, amount paid to teachers, and platform share
        [Authorize(Roles = RoleNames.Admins)]
        [HttpGet("summary")]
        public async Task<IActionResult> Summary() => Ok(await _walletService.GetSummaryAsync());
    }
}
