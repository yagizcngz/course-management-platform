using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class ProfileStatsService : IProfileStatsService
    {
        private readonly AppDbContext _context;
        private readonly IEnrollmentService _enrollments;

        public ProfileStatsService(AppDbContext context, IEnrollmentService enrollments)
        {
            _context = context;
            _enrollments = enrollments;
        }

        // Completed courses come from the permanent CourseCompletion record: leaving, a refund, new lessons or a deleted
        // course do not undo a completion, and completing the same course again counts once.
        public async Task<LearningStats?> LearningAsync(int? studentId)
        {
            if (studentId == null) return null;
            var sid = studentId.Value;
            var enrolled = await _context.Enrollments.AsNoTracking().Where(e => e.StudentId == sid)
                .Select(e => new { e.CourseId, Category = e.Course.Category.Name, e.Course.Title, e.Course.ImageUrl, e.Course.Level }).ToListAsync();
            var completions = (await _enrollments.GetCompletionsAsync(sid)).ToDictionary(c => c.CourseId);
            var progress = await _enrollments.GetProgressAsync(sid, enrolled.Select(c => c.CourseId).ToList());
            var lessonTimes = await _context.LessonCompletions.Where(c => c.StudentId == sid && c.Lesson != null)
                .Select(c => new { c.Lesson!.CourseId, c.CompletedAt }).ToListAsync();
            var startedAt = lessonTimes.GroupBy(x => x.CourseId).ToDictionary(g => g.Key, g => g.Min(x => x.CompletedAt));
            DateTime? Started(int id) => startedAt.TryGetValue(id, out var at) ? at : null;
            var leftIds = completions.Keys.Except(enrolled.Select(e => e.CourseId)).ToList();
            var left = await _context.Courses.AsNoTracking().Where(c => leftIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => new { c.ImageUrl, c.Level });

            var courses = enrolled.Select(e => new LearningCourse(e.CourseId, e.Category, e.Title, e.ImageUrl,
                    progress[e.CourseId].Percent, Started(e.CourseId),
                    completions.GetValueOrDefault(e.CourseId)?.CompletedAt, e.Level))
                .Concat(leftIds.Select(id => completions[id]).Select(c => new LearningCourse(c.CourseId, c.Category, c.Title,
                    left.GetValueOrDefault(c.CourseId)?.ImageUrl, 100, Started(c.CourseId), c.CompletedAt,
                    left.GetValueOrDefault(c.CourseId)?.Level)))
                .ToList();
            return new LearningStats(
                await _context.LessonCompletions.CountAsync(c => c.StudentId == sid),
                lessonTimes.Select(x => x.CompletedAt.ToString("yyyy-MM-dd")).Distinct().Order().ToList(),
                await _context.LessonCompletions.Where(c => c.StudentId == sid && c.Lesson != null)
                    .SumAsync(c => c.Lesson!.DurationSeconds ?? 0),
                await _context.CourseRatings.CountAsync(r => r.StudentId == sid),
                courses);
        }

        // Numbers derive from records, so community badges also unlock retroactively
        public async Task<SocialStats> SocialAsync(int userId) => new(
            await _context.ForumThreads.Where(t => t.AuthorId == userId).Select(t => t.CreatedAt).ToListAsync(),
            await _context.ForumPosts.Where(p => p.AuthorId == userId && p.Thread!.AuthorId != userId)
                .GroupBy(p => p.ThreadId).Select(g => g.Min(p => p.CreatedAt)).ToListAsync(),
            await _context.Friendships.CountAsync(f => f.Status == RequestStatus.Accepted
                && (f.RequesterId == userId || f.AddresseeId == userId)),
            await _context.ForumPostLikes.CountAsync(l => l.UserId != userId
                && _context.ForumPosts.Any(p => p.Id == l.PostId && p.AuthorId == userId)));

        public async Task<TeachingStats?> TeachingAsync(Teacher? teacher)
        {
            if (teacher == null) return null;
            var courses = await _context.Courses.Where(c => c.TeacherId == teacher.Id).Select(c => new { c.Id, c.CategoryId }).ToListAsync();
            var courseIds = courses.Select(c => c.Id).ToList();
            var userId = teacher.UserId ?? 0;
            return new TeachingStats(
                teacher.CreatedAt,
                courseIds.Count,
                await _context.Enrollments.Where(e => courseIds.Contains(e.CourseId)).Select(e => e.StudentId).Distinct().CountAsync(),
                await _context.Lessons.CountAsync(l => courseIds.Contains(l.CourseId)),
                courses.Select(c => c.CategoryId).Distinct().Count(),
                // each refund records a share clawback
                await _context.WalletTransactions.CountAsync(t => t.UserId == userId && t.Type == WalletTransactionTypes.Earning)
                    - await _context.WalletTransactions.CountAsync(t => t.UserId == userId && t.Type == WalletTransactionTypes.EarningReversal),
                await _context.CourseCompletions.CountAsync(c => courseIds.Contains(c.CourseId)),
                await _context.CourseRatings.CountAsync(r => courseIds.Contains(r.CourseId)),
                await _context.CourseRatings.Where(r => courseIds.Contains(r.CourseId))
                    .GroupBy(r => r.CourseId)
                    .Select(g => new { Count = g.Count(), Average = g.Average(r => (double)r.Stars) })
                    .CountAsync(x => x.Count >= 5 && x.Average >= 4.5),
                await _context.Lessons.Where(l => courseIds.Contains(l.CourseId)).SumAsync(l => l.DurationSeconds ?? 0));
        }
    }
}
