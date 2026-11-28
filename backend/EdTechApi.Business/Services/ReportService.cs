using EdTechApi.Business.Interfaces;
using EdTechApi.Core.DTOs;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class ReportService : IReportService
    {
        public const int RecentStudentCount = 5;
        private const int TrendMonths = 12;

        private readonly AppDbContext _context;

        public ReportService(AppDbContext context)
        {
            _context = context;
        }

        // Months are calendar months in the viewer's time zone; each month start is turned into its UTC instant
        // (so a daylight-saving change inside the window still lands on the right hour).
        public async Task<ReportSummary> GetSummaryAsync(DateTime now, TimeZoneInfo zone)
        {
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(now, zone);
            var thisMonth = new DateTime(localNow.Year, localNow.Month, 1);
            DateTime StartUtc(DateTime localMonth) =>
                DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(localMonth, zone), DateTimeKind.Utc);
            var monthStart = StartUtc(thisMonth);
            var lastMonthStart = StartUtc(thisMonth.AddMonths(-1));
            var days30 = now.AddDays(-30);
            var days60 = now.AddDays(-60);

            // one COUNT per month: grouping by Year/Month in SQL would group by UTC dates
            var monthly = new List<MonthlyCount>();
            for (var i = 1 - TrendMonths; i <= 0; i++)
            {
                var m = thisMonth.AddMonths(i);
                var (from, to) = (StartUtc(m), StartUtc(m.AddMonths(1)));
                monthly.Add(new MonthlyCount(m.Year, m.Month,
                    await _context.Enrollments.CountAsync(e => e.EnrollmentDate >= from && e.EnrollmentDate < to)));
            }

            var recent = await _context.Students.AsNoTracking()
                .OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
                .Take(RecentStudentCount)
                .Select(s => new RecentStudent(s.Id, s.FirstName, s.LastName, s.Email, s.CreatedAt,
                    s.Enrollments.Select(e => e.Course.Title).ToList(),
                    s.Enrollments.Max(e => (DateTime?)e.EnrollmentDate)))
                .ToListAsync();

            return new ReportSummary(
                await _context.Students.CountAsync(),
                await _context.Teachers.CountAsync(),
                await _context.Courses.CountAsync(),
                await _context.Students.IgnoreQueryFilters().CountAsync(s => s.IsDeleted),
                await _context.Teachers.IgnoreQueryFilters().CountAsync(t => t.IsDeleted),
                await _context.Courses.IgnoreQueryFilters().CountAsync(c => c.IsDeleted),
                await _context.Enrollments.IgnoreQueryFilters().CountAsync(e => e.IsDeleted),
                await _context.Students.CountAsync(s => s.CreatedAt >= monthStart),
                await _context.Students.CountAsync(s => s.CreatedAt >= lastMonthStart && s.CreatedAt < monthStart),
                await _context.Enrollments.CountAsync(e => e.EnrollmentDate >= days30),
                await _context.Enrollments.CountAsync(e => e.EnrollmentDate >= days60 && e.EnrollmentDate < days30),
                monthly,
                recent);
        }
    }
}
