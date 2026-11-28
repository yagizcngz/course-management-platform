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

        public Task<List<TeacherDto>> GetAllTeachersAsync() =>
            _context.Teachers.AsNoTracking().Select(TeacherDto.FromEntity).ToListAsync();

        public Task<TeacherDto?> GetTeacherByIdAsync(int id) =>
            _context.Teachers.AsNoTracking().Where(t => t.Id == id).Select(TeacherDto.FromEntity).FirstOrDefaultAsync();

        public async Task<TeacherDto> AddTeacherAsync(TeacherRequest request)
        {
            var teacher = new Teacher { Branch = await NormalizeBranchesAsync(request.Branch) };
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
            var teacher = await _context.Teachers.FindAsync(id);
            if (teacher == null) return false;

            var branch = await NormalizeBranchesAsync(request.Branch);
            await EnsureNoOrphanedCoursesAsync(teacher, branch);
            teacher.Branch = branch;
            Copy(request, teacher);
            await _context.SaveChangesAsync();
            await SyncInstructorNameAsync(_context, teacher);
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

        // Course.Instructor is a copy of instructor name: updated across all instructor's courses when name changes
        public static Task SyncInstructorNameAsync(AppDbContext db, Teacher teacher)
        {
            var name = $"{teacher.FirstName} {teacher.LastName}".Trim();
            return db.Courses.IgnoreQueryFilters().Where(c => c.TeacherId == teacher.Id && c.Instructor != name)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Instructor, name));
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

                // Associated login account is closed (AccountRetirement): username is released, wallet history remains.
                if (teacher.UserId.HasValue)
                {
                    var user = await _context.Users.FindAsync(teacher.UserId.Value);
                    if (user != null)
                    {
                        teacher.UserId = null;
                        // prevent a student profile remaining linked to the same account (e.g. student transitioned to instructor) from blocking deletion
                        foreach (var s in await _context.Students.IgnoreQueryFilters().Where(s => s.UserId == user.Id).ToListAsync())
                            s.UserId = null;
                        await AccountRetirement.RetireAsync(_context, user);
                    }
                }

                await _context.SaveChangesAsync();
            }
        }

        public Task<List<TeacherDto>> GetDeletedTeachersAsync() =>
            _context.Teachers.IgnoreQueryFilters().AsNoTracking().Where(t => t.IsDeleted).Select(TeacherDto.FromEntity).ToListAsync();

        // --- Branch change: teacher requests, admin approves ---

        public async Task<BranchRequestView?> GetLatestBranchRequestAsync(int teacherId) =>
            await View(_context.BranchChangeRequests.Where(r => r.TeacherId == teacherId)
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)).FirstOrDefaultAsync();

        public async Task<List<BranchRequestView>> GetBranchRequestsAsync(bool pendingOnly) =>
            await View(_context.BranchChangeRequests.Where(r => !pendingOnly || r.Status == RequestStatus.Pending)
                .OrderBy(r => r.Status == RequestStatus.Pending ? 0 : 1).ThenByDescending(r => r.CreatedAt)
                .Take(200)).ToListAsync();

        public async Task<BranchRequestView> RequestBranchChangeAsync(int teacherId, string? requested)
        {
            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.Id == teacherId)
                ?? throw new NotFoundException("Öğretmen bulunamadı.");
            var branch = await NormalizeBranchesAsync(requested);
            if (SameBranches(branch, teacher.Branch))
                throw new DomainException("Seçtiğiniz branşlar zaten mevcut branşlarınız.");
            await EnsureNoOrphanedCoursesAsync(teacher, branch);

            // new request replaces the pending previous one
            await CancelBranchRequestAsync(teacherId);
            _context.BranchChangeRequests.Add(new BranchChangeRequest
            {
                TeacherId = teacherId, CurrentBranch = teacher.Branch, RequestedBranch = branch
            });
            await _context.SaveChangesAsync();
            return (await GetLatestBranchRequestAsync(teacherId))!;
        }

        public async Task<bool> CancelBranchRequestAsync(int teacherId)
        {
            var pending = await _context.BranchChangeRequests
                .Where(r => r.TeacherId == teacherId && r.Status == RequestStatus.Pending).ToListAsync();
            foreach (var r in pending)
            {
                r.Status = RequestStatus.Cancelled;
                r.ReviewedAt = DateTime.UtcNow;
            }
            await _context.SaveChangesAsync();
            return pending.Count > 0;
        }

        public async Task ReviewBranchRequestAsync(int requestId, bool approve)
        {
            var request = await _context.BranchChangeRequests.Include(r => r.Teacher)
                .FirstOrDefaultAsync(r => r.Id == requestId) ?? throw new NotFoundException("Talep bulunamadı.");
            if (request.Status != RequestStatus.Pending) throw new ConflictException("Bu talep zaten sonuçlandırılmış.");
            if (approve)
            {
                // a course may have been created in the old branch after request: re-checked at approval time
                var branch = await NormalizeBranchesAsync(request.RequestedBranch);
                await EnsureNoOrphanedCoursesAsync(request.Teacher, branch);
                request.Teacher.Branch = branch;
            }
            request.Status = approve ? RequestStatus.Approved : RequestStatus.Rejected;
            request.ReviewedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        // sorting and filtering are done on the entity; record projection is at the very end
        private static IQueryable<BranchRequestView> View(IQueryable<BranchChangeRequest> q) =>
            q.AsNoTracking().Select(r => new BranchRequestView(
                r.Id, r.TeacherId, r.Teacher.FirstName + " " + r.Teacher.LastName, r.CurrentBranch, r.RequestedBranch,
                r.Status, r.CreatedAt, r.ReviewedAt));

        // Each branch must be from the category list; returned in canonical casing, deduplicated, and joined with ", "
        private async Task<string> NormalizeBranchesAsync(string? csv)
        {
            var names = await _context.Categories.AsNoTracking().Select(c => c.Name).ToListAsync();
            var picked = SplitBranches(csv)
                .Select(b => names.FirstOrDefault(n => string.Equals(n, b, StringComparison.OrdinalIgnoreCase))).ToList();
            if (picked.Count == 0) throw new DomainException("En az bir branş seçin.");
            if (picked.Any(n => n == null))
                throw new DomainException($"Geçersiz branş. Lütfen şu değerlerden birini seçin: {string.Join(", ", names)}");
            return string.Join(", ", picked.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        // If there are still courses taught in the abandoned branch, the change would leave those courses branchless
        private async Task EnsureNoOrphanedCoursesAsync(Teacher teacher, string branch)
        {
            var kept = SplitBranches(branch);
            var removed = SplitBranches(teacher.Branch).Where(b => !kept.Contains(b, StringComparer.OrdinalIgnoreCase)).ToList();
            if (removed.Count == 0) return;
            var blocking = await _context.Courses.Where(c => c.TeacherId == teacher.Id && removed.Contains(c.Category))
                .Select(c => c.Category).Distinct().ToListAsync();
            var list = string.Join(", ", blocking);
            if (blocking.Count > 0)
                throw new DomainException($"Şu branşta verdiğiniz kurslar var: {list}. Önce o kursları silmeli veya devretmelisiniz.");
        }

        private static List<string> SplitBranches(string? csv) =>
            (csv ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

        private static bool SameBranches(string a, string? b) =>
            SplitBranches(a).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(SplitBranches(b));

        public async Task<List<CourseAnalytics>?> GetAnalyticsForUserAsync(int userId)
        {
            var teacher = await _context.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == userId);
            if (teacher == null) return null;
            var courses = await _context.Courses.AsNoTracking().Where(c => c.TeacherId == teacher.Id)
                .Select(c => new { c.Id, c.Title, c.Category, c.Price }).ToListAsync();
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

    public record BranchRequestView(int Id, int TeacherId, string TeacherName, string? CurrentBranch, string RequestedBranch,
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
