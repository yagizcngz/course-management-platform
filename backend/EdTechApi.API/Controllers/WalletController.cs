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
        public async Task<IActionResult> Summary()
        {
            // Sales and refunds are calculated net: Purchase is negative, Refund is positive amount
            var sales = _context.WalletTransactions.Where(t => t.Type == WalletTransactionTypes.Purchase || t.Type == WalletTransactionTypes.Refund);
            var gross = -(await sales.SumAsync(t => (decimal?)t.Amount) ?? 0);
            var teacherEarnings = await _context.WalletTransactions
                .Where(t => t.Type == WalletTransactionTypes.Earning || t.Type == WalletTransactionTypes.EarningReversal).SumAsync(t => (decimal?)t.Amount) ?? 0;
            var monthly = await sales
                .GroupBy(t => new { t.CreatedAt.Year, t.CreatedAt.Month })
                .Select(g => new
                {
                    g.Key.Year, g.Key.Month,
                    Revenue = -g.Sum(t => t.Amount),
                    Sales = g.Count(t => t.Type == WalletTransactionTypes.Purchase),
                    Refunds = g.Count(t => t.Type == WalletTransactionTypes.Refund)
                })
                .OrderBy(x => x.Year).ThenBy(x => x.Month)
                .ToListAsync();
            var topCourses = await _context.WalletTransactions
                .Where(t => (t.Type == WalletTransactionTypes.Purchase || t.Type == WalletTransactionTypes.Refund) && t.CourseId != null)
                .GroupBy(t => new { t.CourseId, t.Description })
                .Select(g => new { CourseId = g.Key.CourseId, Title = g.Key.Description, Revenue = -g.Sum(t => t.Amount), Sales = g.Count(t => t.Type == WalletTransactionTypes.Purchase) - g.Count(t => t.Type == WalletTransactionTypes.Refund) })
                .Where(x => x.Sales > 0)
                .OrderByDescending(x => x.Revenue).Take(5)
                .ToListAsync();
            return Ok(new
            {
                sales = await _context.WalletTransactions.CountAsync(t => t.Type == WalletTransactionTypes.Purchase),
                refunds = await _context.WalletTransactions.CountAsync(t => t.Type == WalletTransactionTypes.Refund),
                grossRevenue = gross,
                teacherEarnings,
                platformRevenue = gross - teacherEarnings,
                totalBalances = await _context.Users.SumAsync(u => (decimal?)u.Balance) ?? 0,
                monthly,
                topCourses
            });
        }
    }
}
