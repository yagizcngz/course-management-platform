using EdTechApi.Core.Exceptions;
using EdTechApi.Core.Constants;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class WalletService : IWalletService
    {
        public const decimal MaxTopUp = 10_000m;
        private const decimal DefaultTeacherSharePercent = 70m;
        public static readonly TimeSpan RefundWindow = TimeSpan.FromDays(7);

        private readonly AppDbContext _context;
        private readonly IEnrollmentService _enrollmentService;

        public WalletService(AppDbContext context, IEnrollmentService enrollmentService)
        {
            _context = context;
            _enrollmentService = enrollmentService;
        }

        public async Task<IEnumerable<WalletTransaction>> GetTransactionsAsync(int userId, int take = 100)
        {
            // AsNoTracking: prevent attaching to tracked User and being included in JSON with password hash
            return await _context.WalletTransactions
                .AsNoTracking()
                .Where(t => t.UserId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .Take(take)
                .ToListAsync();
        }

        // reference: idempotency key (see WalletTransaction.Reference). If same key arrives a second time, balance does not change.
        public async Task<decimal> TopUpAsync(int userId, decimal amount, string? reference = null)
        {
            if (amount <= 0 || amount > MaxTopUp || decimal.Round(amount, 2) != amount)
                throw new DomainException($"Yükleme tutarı 0 ile {MaxTopUp:N0} TL arasında, en fazla 2 ondalıklı olmalı.");

            if (reference == null || !await _context.WalletTransactions.AnyAsync(t => t.UserId == userId && t.Reference == reference))
            {
                await using var tx = await _context.Database.BeginTransactionAsync();
                await _context.Users.Where(u => u.Id == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.Balance, u => u.Balance + amount));
                var entry = new WalletTransaction { UserId = userId, Amount = amount, Type = WalletTransactionTypes.TopUp, Description = "Bakiye yükleme", Reference = reference };
                _context.WalletTransactions.Add(entry);
                try
                {
                    await _context.SaveChangesAsync();
                    await tx.CommitAsync();
                }
                catch (DbUpdateException) when (reference != null)
                {
                    // concurrent second request with same key: unique index rejected, balance increment is rolled back
                    await tx.RollbackAsync();
                    _context.Entry(entry).State = EntityState.Detached;
                    // other database errors are not responded to as if a top-up succeeded
                    if (!await _context.WalletTransactions.AnyAsync(t => t.UserId == userId && t.Reference == reference)) throw;
                }
            }

            return await _context.Users.Where(u => u.Id == userId).Select(u => u.Balance).FirstAsync();
        }

        public async Task<decimal> PurchaseCourseAsync(User buyer, int courseId)
        {
            var course = await _context.Courses.Include(c => c.Teacher).FirstOrDefaultAsync(c => c.Id == courseId)
                ?? throw new NotFoundException("Kurs bulunamadı.");
            if (course.Price <= 0)
                throw new DomainException("Bu kurs ücretsiz; doğrudan katılabilirsiniz.");
            // the soft-delete filter leaves Teacher null: nobody would receive the teacher's share
            if (course.TeacherId != null && course.Teacher == null)
                throw new DomainException("Bu kursun eğitmeni artık platformda değil; kurs satın alınamaz.");
            if (course.Teacher?.UserId == buyer.Id)
                throw new DomainException("Kendi kursunuzu satın alamazsınız.");
            // a purchased or completed course cannot be purchased again; free re-enrollment is available
            if (await OwnsCourseAsync(buyer.Id, courseId))
                throw new ConflictException("Bu kursa zaten sahipsiniz. Kurs sayfasından ücretsiz olarak tekrar katılabilirsiniz.");

            var student = await _enrollmentService.GetOrCreateStudentForUserAsync(buyer)
                ?? throw new NotFoundException("Katılımcı profili bulunamadı.");
            // no payment is taken if already enrolled (e.g. joined while free, later priced course)
            if (await _context.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.CourseId == courseId))
                throw new ConflictException("Bu kursa zaten kayıtlısınız.");

            var sharePercent = DefaultTeacherSharePercent;
            var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == "TEACHER_SHARE_PERCENT");
            if (setting != null && decimal.TryParse(setting.SettingValue, out var parsed) && parsed >= 0 && parsed <= 100)
                sharePercent = parsed;
            var teacherShare = decimal.Round(course.Price * sharePercent / 100m, 2);

            await using var tx = await _context.Database.BeginTransactionAsync();

            // Atomic deduction: no rows updated if balance is insufficient (does not go negative on concurrent requests)
            var debited = await _context.Users
                .Where(u => u.Id == buyer.Id && u.Balance >= course.Price)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Balance, u => u.Balance - course.Price));
            if (debited == 0)
                throw new DomainException("Yetersiz bakiye. Lütfen cüzdanınıza bakiye yükleyin.");

            // Capacity and duplicate enrollment checks inside EnrollStudentAsync; if error is thrown, transaction is rolled back
            await _enrollmentService.EnrollStudentAsync(student.Id, courseId);

            var purchase = new WalletTransaction
            {
                UserId = buyer.Id, Amount = -course.Price, Type = WalletTransactionTypes.Purchase, CourseId = courseId, Description = course.Title
            };
            _context.WalletTransactions.Add(purchase);
            await _context.SaveChangesAsync();

            var teacherUserId = course.Teacher?.UserId;
            if (teacherUserId != null && teacherShare > 0)
            {
                await _context.Users.Where(u => u.Id == teacherUserId)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.Balance, u => u.Balance + teacherShare));
                _context.WalletTransactions.Add(new WalletTransaction
                {
                    UserId = teacherUserId.Value, Amount = teacherShare, Type = WalletTransactionTypes.Earning, CourseId = courseId,
                    Description = course.Title, RelatedTransactionId = purchase.Id
                });
            }

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return await _context.Users.Where(u => u.Id == buyer.Id).Select(u => u.Balance).FirstAsync();
        }

        // Refund: if last purchase is within 7 days (even if course completed), fee returned to student, teacher share clawed back,
        // enrollment deleted. Completion record (CourseCompletion) and badges remain; only one refund per course allowed.
        public async Task<decimal> RefundCourseAsync(User buyer, int courseId)
        {
            var purchase = await _context.WalletTransactions
                .Where(t => t.UserId == buyer.Id && t.CourseId == courseId && t.Type == WalletTransactionTypes.Purchase)
                .OrderByDescending(t => t.CreatedAt)
                .FirstOrDefaultAsync();
            if (purchase == null || !await HasActivePurchaseAsync(buyer.Id, courseId))
                throw new DomainException("Bu kurs için iade edilebilir bir satın alma yok.");
            if (DateTime.UtcNow - purchase.CreatedAt > RefundWindow)
                throw new DomainException($"İade süresi ({RefundWindow.TotalDays:0} gün) doldu.");
            // closes buy-watch-refund loop: a student who repurchases a refunded course cannot refund a second time
            if (await RefundedCourseIdsQuery(buyer.Id).ContainsAsync(courseId))
                throw new DomainException("Bu kurs daha önce iade edildi; ikinci kez iade edilemez.");

            var earning = await _context.WalletTransactions
                .FirstOrDefaultAsync(t => t.Type == WalletTransactionTypes.Earning && t.RelatedTransactionId == purchase.Id);
            var refundAmount = -purchase.Amount;

            await using var tx = await _context.Database.BeginTransactionAsync();

            await _context.Users.Where(u => u.Id == buyer.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Balance, u => u.Balance + refundAmount));
            _context.WalletTransactions.Add(new WalletTransaction
            {
                UserId = buyer.Id, Amount = refundAmount, Type = WalletTransactionTypes.Refund, CourseId = courseId,
                Description = purchase.Description, RelatedTransactionId = purchase.Id
            });

            if (earning != null)
            {
                // Teacher balance may go negative because of this; offset against future earnings
                await _context.Users.Where(u => u.Id == earning.UserId)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.Balance, u => u.Balance - earning.Amount));
                _context.WalletTransactions.Add(new WalletTransaction
                {
                    UserId = earning.UserId, Amount = -earning.Amount, Type = WalletTransactionTypes.EarningReversal, CourseId = courseId,
                    Description = purchase.Description, RelatedTransactionId = purchase.Id
                });
            }

            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == buyer.Id);
            if (student != null)
            {
                var enrollment = await _context.Enrollments.FirstOrDefaultAsync(e => e.StudentId == student.Id && e.CourseId == courseId);
                if (enrollment != null)
                {
                    enrollment.IsDeleted = true;
                    enrollment.DeletedAt = DateTime.UtcNow;
                }
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // concurrent second refund for same purchase: unique index rejected, transaction is rolled back
                throw new DomainException("Bu kurs için iade edilebilir bir satın alma yok.");
            }
            await tx.CommitAsync();

            return await _context.Users.Where(u => u.Id == buyer.Id).Select(u => u.Balance).FirstAsync();
        }

        // Whether there is an unrefunded purchase (purchase count exceeds refund count)
        public async Task<bool> HasActivePurchaseAsync(int userId, int courseId) =>
            (await GetActivePurchaseCourseIdsAsync(userId)).Contains(courseId);

        // Owned courses: unrefunded purchases and completed courses. These can be re-joined for free,
        // cannot be purchased again. Since money is refunded for a completed and refunded course, ownership ends (can be bought again).
        // UI gets the same list from /api/wallet/me.
        public async Task<List<int>> GetOwnedCourseIdsAsync(int userId)
        {
            var active = await GetActivePurchaseCourseIdsAsync(userId);
            var refunded = await RefundedCourseIdsQuery(userId).ToListAsync();
            return active.Union((await CompletedCourseIdsAsync(userId)).Except(refunded)).ToList();
        }

        public async Task<bool> OwnsCourseAsync(int userId, int courseId) =>
            (await GetOwnedCourseIdsAsync(userId)).Contains(courseId);

        // Unrefunded purchases within refund window; excluding previously refunded courses (RefundCourseAsync rules)
        public async Task<List<int>> GetRefundableCourseIdsAsync(int userId) =>
            (await GetActivePurchasesAsync(userId))
                .Where(p => p.Refundable).Select(p => p.CourseId).ToList();

        // Unrefunded purchases: last purchase time, refund deadline, and whether refundable (UI shows the reason)
        public async Task<List<ActivePurchase>> GetActivePurchasesAsync(int userId)
        {
            var active = await GetActivePurchaseCourseIdsAsync(userId);
            var refunded = await RefundedCourseIdsQuery(userId).ToListAsync();
            var latest = await _context.WalletTransactions
                .Where(t => t.UserId == userId && t.Type == WalletTransactionTypes.Purchase && t.CourseId != null && active.Contains(t.CourseId.Value))
                .GroupBy(t => t.CourseId!.Value)
                .Select(g => new { CourseId = g.Key, At = g.Max(t => t.CreatedAt), Title = g.Max(t => t.Description) })
                .ToListAsync();
            var now = DateTime.UtcNow;
            return latest.Select(p => new ActivePurchase(p.CourseId, p.Title ?? "", p.At, p.At + RefundWindow,
                now - p.At <= RefundWindow && !refunded.Contains(p.CourseId), refunded.Contains(p.CourseId))).ToList();
        }

        private IQueryable<int> RefundedCourseIdsQuery(int userId) => _context.WalletTransactions
            .Where(t => t.UserId == userId && t.Type == WalletTransactionTypes.Refund && t.CourseId != null)
            .Select(t => t.CourseId!.Value).Distinct();

        private async Task<List<int>> CompletedCourseIdsAsync(int userId)
        {
            var studentId = await _context.Students.Where(s => s.UserId == userId).Select(s => (int?)s.Id).FirstOrDefaultAsync();
            return studentId == null ? new() : await _enrollmentService.GetCompletedCourseIdsAsync(studentId.Value);
        }

        public async Task<List<int>> GetActivePurchaseCourseIdsAsync(int userId)
        {
            var counts = await _context.WalletTransactions
                .Where(t => t.UserId == userId && t.CourseId != null && (t.Type == WalletTransactionTypes.Purchase || t.Type == WalletTransactionTypes.Refund))
                .GroupBy(t => t.CourseId!.Value)
                .Select(g => new { CourseId = g.Key, Purchases = g.Count(t => t.Type == WalletTransactionTypes.Purchase), Refunds = g.Count(t => t.Type == WalletTransactionTypes.Refund) })
                .ToListAsync();
            return counts.Where(c => c.Purchases > c.Refunds).Select(c => c.CourseId).ToList();
        }

        public async Task<WalletSummary> GetSummaryAsync()
        {
            // sales are counted net: a purchase is a negative amount, a refund a positive one
            var sales = _context.WalletTransactions.Where(t => t.Type == WalletTransactionTypes.Purchase || t.Type == WalletTransactionTypes.Refund);
            var gross = -(await sales.SumAsync(t => (decimal?)t.Amount) ?? 0);
            var teacherEarnings = await _context.WalletTransactions
                .Where(t => t.Type == WalletTransactionTypes.Earning || t.Type == WalletTransactionTypes.EarningReversal)
                .SumAsync(t => (decimal?)t.Amount) ?? 0;
            var monthly = await sales
                .GroupBy(t => new { t.CreatedAt.Year, t.CreatedAt.Month })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .Select(g => new MonthlySales(g.Key.Year, g.Key.Month, -g.Sum(t => t.Amount),
                    g.Count(t => t.Type == WalletTransactionTypes.Purchase), g.Count(t => t.Type == WalletTransactionTypes.Refund)))
                .ToListAsync();
            var topCourses = await sales
                .Where(t => t.CourseId != null)
                .GroupBy(t => new { t.CourseId, t.Description })
                .Select(g => new
                {
                    g.Key.CourseId, g.Key.Description, Revenue = -g.Sum(t => t.Amount),
                    Sales = g.Count(t => t.Type == WalletTransactionTypes.Purchase) - g.Count(t => t.Type == WalletTransactionTypes.Refund)
                })
                .Where(x => x.Sales > 0)
                .OrderByDescending(x => x.Revenue).Take(5)
                .Select(x => new CourseSales(x.CourseId, x.Description, x.Revenue, x.Sales))
                .ToListAsync();
            return new WalletSummary(
                await _context.WalletTransactions.CountAsync(t => t.Type == WalletTransactionTypes.Purchase),
                await _context.WalletTransactions.CountAsync(t => t.Type == WalletTransactionTypes.Refund),
                gross, teacherEarnings, gross - teacherEarnings,
                await _context.Users.SumAsync(u => (decimal?)u.Balance) ?? 0,
                monthly, topCourses);
        }
    }

    public record ActivePurchase(int CourseId, string Title, DateTime PurchasedAt, DateTime RefundableUntil, bool Refundable, bool RefundedBefore);

    // Admin report: platform revenue is gross sales minus the teachers' share; TotalBalances is what users still hold
    public record WalletSummary(int Sales, int Refunds, decimal GrossRevenue, decimal TeacherEarnings, decimal PlatformRevenue,
        decimal TotalBalances, List<MonthlySales> Monthly, List<CourseSales> TopCourses);
    public record MonthlySales(int Year, int Month, decimal Revenue, int Sales, int Refunds);
    // Title is the purchase description (the course title at the time of sale)
    public record CourseSales(int? CourseId, string? Title, decimal Revenue, int Sales);
}
