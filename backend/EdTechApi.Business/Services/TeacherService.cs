using EdTechApi.Core.Exceptions;
using EdTechApi.Core.Constants;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class TeacherService : ITeacherService
    {
        private readonly AppDbContext _context;

        public TeacherService(AppDbContext context)
        {
            _context = context;
        }

        public Task<Paged<TeacherDto>> GetAllTeachersAsync(PageRequest? page = null) =>
            _context.Teachers.AsNoTracking().OrderBy(t => t.Id).Select(TeacherDto.FromEntity).ToPagedAsync(page);

        public Task<TeacherDto?> GetTeacherByIdAsync(int id) =>
            _context.Teachers.AsNoTracking().Where(t => t.Id == id).Select(TeacherDto.FromEntity).FirstOrDefaultAsync();

        public async Task<TeacherDto> AddTeacherAsync(TeacherRequest request)
        {
            var teacher = new Teacher { Categories = await CategoryLookup.ByIdsAsync(_context, request.CategoryIds) };
            Copy(request, teacher);
            _context.Teachers.Add(teacher);
            await _context.SaveChangesAsync();
            teacher.TeacherNumber = MemberNumber.For(teacher.Id);
            await _context.SaveChangesAsync();
            return TeacherDto.From(teacher);
        }

        // Branches must be categories, and a branch the teacher still has courses in cannot be dropped.
        public async Task<bool> UpdateTeacherAsync(int id, TeacherRequest request)
        {
            var teacher = await _context.Teachers.Include(t => t.Categories).FirstOrDefaultAsync(t => t.Id == id);
            if (teacher == null) return false;

            var branches = await CategoryLookup.ByIdsAsync(_context, request.CategoryIds);
            await EnsureNoOrphanedCoursesAsync(teacher, branches);
            teacher.Categories = branches;
            Copy(request, teacher);
            await _context.SaveChangesAsync();
            return true;
        }

        private static void Copy(TeacherRequest request, Teacher teacher)
        {
            teacher.FirstName = request.FirstName.Trim();
            teacher.LastName = request.LastName.Trim();
            teacher.Email = request.Email.Trim();
            teacher.AboutMe = request.AboutMe;
            teacher.ProfilePictureUrl = request.ProfilePictureUrl;
        }

        public async Task DeleteTeacherAsync(int id)
        {
            // Teacher record is soft-deleted, not hard-deleted: row remains in DB,
            // only marked IsDeleted=true.
            var teacher = await _context.Teachers.FindAsync(id);
            if (teacher != null)
            {
                teacher.IsDeleted = true;
                teacher.DeletedAt = DateTime.UtcNow;

                // the login account is closed: username released, wallet history kept
                await AccountRetirement.RetireAccountOfAsync(_context, teacher.UserId);

                await _context.SaveChangesAsync();
            }
        }

        public Task<List<TeacherDto>> GetDeletedTeachersAsync() =>
            _context.Teachers.IgnoreQueryFilters().AsNoTracking().Where(t => t.IsDeleted).Select(TeacherDto.FromEntity).ToListAsync();

        // --- Branch change: teacher requests, admin approves ---

        public async Task<BranchRequestView?> GetLatestBranchRequestAsync(int teacherId) =>
            (await ViewsAsync(_context.BranchChangeRequests.Where(r => r.TeacherId == teacherId)
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(1))).FirstOrDefault();

        public Task<List<BranchRequestView>> GetBranchRequestsAsync(bool pendingOnly) =>
            ViewsAsync(_context.BranchChangeRequests.Where(r => !pendingOnly || r.Status == RequestStatus.Pending)
                .OrderBy(r => r.Status == RequestStatus.Pending ? 0 : 1).ThenByDescending(r => r.CreatedAt)
                .Take(200));

        public async Task<BranchRequestView> RequestBranchChangeAsync(int teacherId, IReadOnlyList<int>? requested)
        {
            var teacher = await _context.Teachers.Include(t => t.Categories).FirstOrDefaultAsync(t => t.Id == teacherId)
                ?? throw new NotFoundException("Öğretmen bulunamadı.");
            var branches = await CategoryLookup.ByIdsAsync(_context, requested);
            if (branches.Select(c => c.Id).ToHashSet().SetEquals(teacher.Categories.Select(c => c.Id)))
                throw new DomainException("Seçtiğiniz branşlar zaten mevcut branşlarınız.");
            await EnsureNoOrphanedCoursesAsync(teacher, branches);

            // new request replaces the pending previous one, in the same save: a failed insert keeps the old one
            await MarkPendingCancelledAsync(teacherId);
            _context.BranchChangeRequests.Add(new BranchChangeRequest
            {
                TeacherId = teacherId,
                CurrentCategoryIds = teacher.Categories.Select(c => c.Id).ToList(),
                RequestedCategoryIds = branches.Select(c => c.Id).ToList()
            });
            await _context.SaveChangesAsync();
            return (await GetLatestBranchRequestAsync(teacherId))!;
        }

        public async Task<bool> CancelBranchRequestAsync(int teacherId)
        {
            var cancelled = await MarkPendingCancelledAsync(teacherId);
            await _context.SaveChangesAsync();
            return cancelled;
        }

        private async Task<bool> MarkPendingCancelledAsync(int teacherId)
        {
            var pending = await _context.BranchChangeRequests
                .Where(r => r.TeacherId == teacherId && r.Status == RequestStatus.Pending).ToListAsync();
            foreach (var r in pending)
            {
                r.Status = RequestStatus.Cancelled;
                r.ReviewedAt = DateTime.UtcNow;
            }
            return pending.Count > 0;
        }

        public async Task ReviewBranchRequestAsync(int requestId, bool approve)
        {
            var request = await _context.BranchChangeRequests.Include(r => r.Teacher).ThenInclude(t => t.Categories)
                .FirstOrDefaultAsync(r => r.Id == requestId) ?? throw new NotFoundException("Talep bulunamadı.");
            if (request.Status != RequestStatus.Pending) throw new ConflictException("Bu talep zaten sonuçlandırılmış.");
            if (approve)
            {
                // a category may have been deleted, or a course created in an old branch, since the request: checked again
                var branches = await CategoryLookup.ByIdsAsync(_context, request.RequestedCategoryIds);
                await EnsureNoOrphanedCoursesAsync(request.Teacher, branches);
                request.Teacher.Categories = branches;
            }
            request.Status = approve ? RequestStatus.Approved : RequestStatus.Rejected;
            request.ReviewedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        // sorting, filtering and paging happen in SQL; the id lists become names afterwards
        private async Task<List<BranchRequestView>> ViewsAsync(IQueryable<BranchChangeRequest> q)
        {
            var rows = await q.AsNoTracking().Select(r => new
            {
                r.Id, r.TeacherId, TeacherName = r.Teacher.FirstName + " " + r.Teacher.LastName,
                r.CurrentCategoryIds, r.RequestedCategoryIds, r.Status, r.CreatedAt, r.ReviewedAt
            }).ToListAsync();
            var names = await _context.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name);
            return rows.Select(r => new BranchRequestView(r.Id, r.TeacherId, r.TeacherName,
                CategoryLookup.Names(r.CurrentCategoryIds, names), CategoryLookup.Names(r.RequestedCategoryIds, names),
                r.Status, r.CreatedAt, r.ReviewedAt)).ToList();
        }

        // Dropping a branch the teacher still has courses in would leave those courses outside the teacher's branches
        private async Task EnsureNoOrphanedCoursesAsync(Teacher teacher, List<Category> branches)
        {
            var kept = branches.Select(c => c.Id).ToList();
            var blocking = await _context.Courses.Where(c => c.TeacherId == teacher.Id && !kept.Contains(c.CategoryId))
                .Select(c => c.Category.Name).Distinct().ToListAsync();
            var list = string.Join(", ", blocking);
            if (blocking.Count > 0)
                throw new DomainException($"Şu branşta verdiğiniz kurslar var: {list}. Önce o kursları silmeli veya devretmelisiniz.");
        }

        // "Courses I teach": the signed-in teacher's own courses, filtered in SQL (the page used to filter the whole catalogue)
        public async Task<List<CourseDto>?> GetCoursesForUserAsync(int userId)
        {
            var teacherId = await _context.Teachers.Where(t => t.UserId == userId).Select(t => (int?)t.Id).FirstOrDefaultAsync();
            if (teacherId == null) return null;
            return await _context.Courses.AsNoTracking().Where(c => c.TeacherId == teacherId)
                .OrderByDescending(c => c.Enrollments.Count).ThenBy(c => c.Id)
                .Select(CourseDto.FromEntity).ToListAsync();
        }

        public async Task<List<CourseAnalytics>?> GetAnalyticsForUserAsync(int userId)
        {
            var teacher = await _context.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == userId);
            if (teacher == null) return null;
            var courses = await _context.Courses.AsNoTracking().Where(c => c.TeacherId == teacher.Id)
                .Select(c => new { c.Id, c.Title, Category = c.Category.Name, c.Price }).ToListAsync();
            var ids = courses.Select(c => c.Id).ToList();
            var since = DateTime.UtcNow.AddDays(-30);

            // active enrollments; dropped and refunded ones (soft-delete) count toward "toplam katılım"
            var active = await _context.Enrollments.Where(e => ids.Contains(e.CourseId))
                .GroupBy(e => e.CourseId)
                .Select(g => new { g.Key, Count = g.Count(), Recent = g.Count(e => e.EnrollmentDate >= since) })
                .ToDictionaryAsync(x => x.Key);
            var ever = await _context.Enrollments.IgnoreQueryFilters().Where(e => ids.Contains(e.CourseId))
                .GroupBy(e => e.CourseId).Select(g => new { g.Key, Count = g.Select(e => e.StudentId).Distinct().Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);
            var graduates = await _context.CourseCompletions.Where(c => ids.Contains(c.CourseId))
                .GroupBy(c => c.CourseId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);
            var lessons = await _context.Lessons.Where(l => ids.Contains(l.CourseId))
                .GroupBy(l => l.CourseId).Select(g => new { g.Key, Count = g.Count(), Seconds = g.Sum(l => l.DurationSeconds ?? 0) })
                .ToDictionaryAsync(x => x.Key);
            var ratings = await _context.CourseRatings.Where(r => ids.Contains(r.CourseId))
                .GroupBy(r => r.CourseId).Select(g => new { g.Key, Sum = g.Sum(r => r.Stars), Count = g.Count() })
                .ToDictionaryAsync(x => x.Key);
            // average progress of active students: completed lessons / total lessons
            var done = await _context.LessonCompletions
                .Where(lc => lc.Lesson != null && ids.Contains(lc.Lesson.CourseId)
                             && _context.Enrollments.Any(e => e.StudentId == lc.StudentId && e.CourseId == lc.Lesson.CourseId))
                .GroupBy(lc => lc.Lesson!.CourseId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);
            // sales and refunds belong to the course itself (course might have been transferred to another instructor later); earnings are this instructor's share:
            // Earning on sale, EarningReversal on refund (negative amount)
            var sales = await _context.WalletTransactions
                .Where(t => t.CourseId != null && ids.Contains(t.CourseId.Value) && (t.Type == WalletTransactionTypes.Purchase || t.Type == WalletTransactionTypes.Refund))
                .GroupBy(t => t.CourseId!.Value)
                .Select(g => new { g.Key, Sales = g.Count(t => t.Type == WalletTransactionTypes.Purchase), Refunds = g.Count(t => t.Type == WalletTransactionTypes.Refund) })
                .ToDictionaryAsync(x => x.Key);
            var earned = await _context.WalletTransactions
                .Where(t => t.UserId == userId && t.CourseId != null && ids.Contains(t.CourseId.Value)
                            && (t.Type == WalletTransactionTypes.Earning || t.Type == WalletTransactionTypes.EarningReversal))
                .GroupBy(t => t.CourseId!.Value)
                .Select(g => new { g.Key, Sum = g.Sum(t => t.Amount) })
                .ToDictionaryAsync(x => x.Key, x => x.Sum);

            return courses.Select(c => new CourseAnalytics(
                c.Id, c.Title, c.Category, c.Price,
                active.TryGetValue(c.Id, out var a) ? a.Count : 0,
                a?.Recent ?? 0,
                ever.GetValueOrDefault(c.Id),
                graduates.GetValueOrDefault(c.Id),
                lessons.TryGetValue(c.Id, out var l) ? l.Count : 0,
                sales.TryGetValue(c.Id, out var m) ? m.Sales : 0,
                m?.Refunds ?? 0,
                earned.GetValueOrDefault(c.Id),
                ratings.TryGetValue(c.Id, out var r) ? Math.Round((double)r.Sum / r.Count, 2) : 0,
                r?.Count ?? 0,
                l?.Seconds ?? 0,
                // average progress (%): share of lessons completed by active students
                a == null || l == null || l.Count == 0 ? 0
                    : (int)Math.Round(100.0 * Math.Min(done.GetValueOrDefault(c.Id), a.Count * l.Count) / (a.Count * l.Count))))
                .OrderByDescending(x => x.Students).ToList();
        }

        // Course students and progress: those with active enrollments and those who completed even if they left the course.
        // null if course does not belong to this instructor.
        public async Task<List<CourseStudentProgress>?> GetCourseStudentsForUserAsync(int userId, int courseId)
        {
            var owns = await _context.Courses.AnyAsync(c => c.Id == courseId && c.Teacher != null && c.Teacher.UserId == userId);
            if (!owns) return null;

            var lessonIds = await _context.Lessons.Where(l => l.CourseId == courseId).Select(l => l.Id).ToListAsync();
            var enrolled = await _context.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId)
                .Select(e => new { e.StudentId, e.EnrollmentDate }).ToListAsync();
            var completions = await _context.CourseCompletions.AsNoTracking().Where(c => c.CourseId == courseId)
                .ToDictionaryAsync(c => c.StudentId, c => c.CompletedAt);
            var studentIds = enrolled.Select(e => e.StudentId).Union(completions.Keys).ToList();
            var students = await _context.Students.IgnoreQueryFilters().AsNoTracking().Where(s => studentIds.Contains(s.Id))
                .Select(s => new { s.Id, s.FirstName, s.LastName, s.StudentNumber, s.ProfilePictureUrl, s.UserId })
                .ToDictionaryAsync(s => s.Id);
            var progress = await _context.LessonCompletions.AsNoTracking()
                .Where(lc => studentIds.Contains(lc.StudentId) && lessonIds.Contains(lc.LessonId))
                .GroupBy(lc => lc.StudentId)
                .Select(g => new { g.Key, Done = g.Count(), Last = g.Max(lc => lc.CompletedAt) })
                .ToDictionaryAsync(x => x.Key);

            return studentIds.Where(students.ContainsKey).Select(id =>
            {
                var s = students[id];
                var joined = enrolled.FirstOrDefault(e => e.StudentId == id);
                var p = progress.GetValueOrDefault(id);
                var finishedAt = completions.TryGetValue(id, out var at) ? at : (DateTime?)null;
                var doneCount = p?.Done ?? 0;
                // completer counts as 100%: lessons added later do not revoke graduation
                var percent = finishedAt != null ? 100
                    : lessonIds.Count == 0 ? 0 : (int)Math.Round(100.0 * doneCount / lessonIds.Count);
                return new CourseStudentProgress(id, s.UserId, $"{s.FirstName} {s.LastName}".Trim(), s.StudentNumber,
                    s.ProfilePictureUrl, joined?.EnrollmentDate, doneCount, lessonIds.Count, percent, finishedAt,
                    p?.Last, joined != null);
            })
            .OrderByDescending(x => x.CompletedAt != null).ThenByDescending(x => x.Percent).ThenBy(x => x.Name)
            .ToList();
        }
    }

    public record BranchRequestView(int Id, int TeacherId, string TeacherName, string CurrentBranch, string RequestedBranch,
        string Status, DateTime CreatedAt, DateTime? ReviewedAt);

    // A course row in instructor panel. EverEnrolled also counts dropped/refunded; Earned is share net of refunds.
    public record CourseAnalytics(int CourseId, string Title, string Category, decimal Price, int Students, int JoinedLast30,
        int EverEnrolled, int Graduates, int Lessons, int Sales, int Refunds, decimal Earned,
        double RatingAverage, int RatingCount, int DurationSeconds, int AverageProgress);

    // A student's status in the course on instructor panel. Active: has active enrollment (otherwise completed and left);
    // CompletedAt is completion time (permanent), LastActivity is the time of the last completed lesson.
    public record CourseStudentProgress(int StudentId, int? UserId, string Name, string StudentNumber, string? ProfilePictureUrl,
        DateTime? EnrolledAt, int CompletedLessons, int TotalLessons, int Percent, DateTime? CompletedAt,
        DateTime? LastActivity, bool Active);
}
