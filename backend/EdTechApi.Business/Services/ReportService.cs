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

        public async Task<ReportSummary> GetSummaryAsync(DateTime now)
        {
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var lastMonthStart = monthStart.AddMonths(-1);
            var trendStart = monthStart.AddMonths(1 - TrendMonths);
            var days30 = now.AddDays(-30);
            var days60 = now.AddDays(-60);

            var byMonth = await _context.Enrollments
                .Where(e => e.EnrollmentDate >= trendStart)
                .GroupBy(e => new { e.EnrollmentDate.Year, e.EnrollmentDate.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
                .ToListAsync();
            var monthly = Enumerable.Range(0, TrendMonths).Select(i => trendStart.AddMonths(i))
                .Select(m => new MonthlyCount(m.Year, m.Month,
                    byMonth.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Count ?? 0))
                .ToList();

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
