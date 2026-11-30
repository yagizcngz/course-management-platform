using EdTechApi.Core.Exceptions;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class EnrollmentService : IEnrollmentService
    {
        private readonly AppDbContext _context;

        public EnrollmentService(AppDbContext context)
        {
            _context = context;
        }

        public async Task EnrollStudentAsync(int studentId, int courseId)
        {
            var studentExists = await _context.Students.AnyAsync(s => s.Id == studentId);
            if (!studentExists)
                throw new NotFoundException("Öğrenci bulunamadı.");

            var course = await _context.Courses.FindAsync(courseId);
            if (course == null)
                throw new NotFoundException("Kurs bulunamadı.");

            var isAlreadyEnrolled = await _context.Enrollments
                .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);

            if (isAlreadyEnrolled)
                throw new ConflictException("Öğrenci bu kursa zaten kayıtlı.");

            // Locks course row (non-modifying UPDATE): concurrent enrollments to same course are serialized until transaction ends,
            // preventing capacity overflow. If caller is already in a transaction (purchase), runs within it.
            await using var tx = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await _context.Courses.Where(c => c.Id == courseId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.MaxCapacity, c => c.MaxCapacity));

            var currentEnrollmentCount = await _context.Enrollments
                .CountAsync(e => e.CourseId == courseId);

            if (currentEnrollmentCount >= course.MaxCapacity)
                throw new DomainException("Kurs kapasitesi tamamen dolu.");

            var enrollment = new Enrollment
            {
                StudentId = studentId,
                CourseId = courseId,
                EnrollmentDate = DateTime.UtcNow
            };

            await _context.Enrollments.AddAsync(enrollment);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // a parallel request enrolled first (unique index); the caller's transaction rolls back, e.g. the purchase debit
                if (await _context.Enrollments.AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId))
                    throw new ConflictException("Öğrenci bu kursa zaten kayıtlı.");
                throw;
            }
            if (tx != null) await tx.CommitAsync();
        }

        public async Task<Student?> GetOrCreateStudentForUserAsync(User user)
        {
            var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == user.Id);
            if (student != null || !UserRoles.IsTeacher(user.Role)) return student;

            student = new Student
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                CreatedAt = DateTime.UtcNow,
                UserId = user.Id
            };
            _context.Students.Add(student);
            await _context.SaveChangesAsync();
            student.StudentNumber = MemberNumber.For(student.Id);
            await _context.SaveChangesAsync();
            return student;
        }

        public async Task LeaveCourseAsync(int studentId, int courseId)
        {
            var enrollment = await _context.Enrollments
                .FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId);

            if (enrollment == null)
                throw new NotFoundException("Kayıt bulunamadı.");

            enrollment.IsDeleted = true;
            enrollment.DeletedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        public async Task DeleteEnrollmentAsync(int enrollmentId)
        {
            // Soft delete instead of hard delete: row remains in DB,
            // only marked as IsDeleted=true.
            var enrollment = await _context.Enrollments.FindAsync(enrollmentId);
            if (enrollment == null)
                throw new NotFoundException("Kayıt bulunamadı.");

            enrollment.IsDeleted = true;
            enrollment.DeletedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<EnrollmentDto>> GetDeletedEnrollmentsAsync()
        {
            // IgnoreQueryFilters: bypasses both Enrollment's own filter and included
            // Disables filters on Student/Course navigations, so that
            // the related record is returned in all cases (even if it is also deleted).
            return await _context.Enrollments
                .IgnoreQueryFilters()
                .Where(e => e.IsDeleted)
                .Select(EnrollmentDto.FromEntity)
                .ToListAsync();
        }

        // C2: admins see every row; others see full rows for themselves and for the courses they teach. Every other
        // row comes back without student id, name or number (course cards still count it), decided in SQL so the
        // other students' names never leave the database.
        public Task<Paged<EnrollmentDto>> GetVisibleEnrollmentsAsync(int userId, bool isAdmin, PageRequest page, int? courseId = null, string? q = null)
        {
            q = q?.Trim();
            var search = !string.IsNullOrEmpty(q);
            return _context.Enrollments
                .Where(e => courseId == null || e.CourseId == courseId)
                .OrderBy(e => e.Id)
                .Select(e => new { e, Visible = isAdmin || e.Student.UserId == userId || e.Course.Teacher!.UserId == userId })
                // the search reads the course title, and the student's name or number only where the caller may see them
                .Where(x => !search || x.e.Course.Title.Contains(q!) || (x.Visible &&
                    ((x.e.Student.FirstName + " " + x.e.Student.LastName).Contains(q!) || x.e.Student.StudentNumber.Contains(q!))))
                .Select(x => new EnrollmentDto
                {
                    Id = x.e.Id,
                    StudentId = x.Visible ? x.e.StudentId : 0,
                    StudentFullName = x.Visible ? x.e.Student.FirstName + " " + x.e.Student.LastName : "",
                    StudentNumber = x.Visible ? x.e.Student.StudentNumber : "",
                    CourseTitle = x.e.Course.Title,
                    CourseId = x.e.CourseId,
                    Status = x.e.Status,
                    EnrollmentDate = x.e.EnrollmentDate
                })
                .ToPagedAsync(page);
        }


        public async Task<Dictionary<int, CourseProgress>> GetProgressAsync(int studentId, IReadOnlyCollection<int> courseIds)
        {
            // lesson filter deducts deleted lessons from both total and completed
            var totals = await _context.Lessons.Where(l => courseIds.Contains(l.CourseId))
                .GroupBy(l => l.CourseId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);
            var done = await _context.LessonCompletions
                .Where(c => c.StudentId == studentId && courseIds.Contains(c.Lesson!.CourseId))
                .GroupBy(c => c.Lesson!.CourseId)
                .Select(g => new { g.Key, Count = g.Count(), Last = g.Max(c => c.CompletedAt) })
                .ToDictionaryAsync(x => x.Key);
            return courseIds.Distinct().ToDictionary(id => id, id => new CourseProgress(
                done.TryGetValue(id, out var d) ? d.Count : 0, totals.GetValueOrDefault(id), d?.Last));
        }

        public async Task<List<int>> GetCompletedCourseIdsAsync(int studentId) =>
            (await GetCompletionsAsync(studentId)).Select(c => c.CourseId).ToList();

        // DataSanitizer writes completions predating the enrollment table at startup
        public async Task<List<CourseCompletion>> GetCompletionsAsync(int studentId) =>
            await _context.CourseCompletions.AsNoTracking().Where(c => c.StudentId == studentId).ToListAsync();

        // Writes the completion once; a concurrent second write hits unique index and is ignored
        private async Task RecordCompletionAsync(int studentId, int courseId, DateTime? at)
        {
            if (await _context.CourseCompletions.AnyAsync(c => c.StudentId == studentId && c.CourseId == courseId)) return;
            var course = await _context.Courses.IgnoreQueryFilters().Where(c => c.Id == courseId)
                .Select(c => new { Category = c.Category.Name, c.Title }).FirstOrDefaultAsync();
            if (course == null) return;
            var row = new CourseCompletion
            {
                StudentId = studentId, CourseId = courseId, Category = course.Category, Title = course.Title,
                CompletedAt = at ?? DateTime.UtcNow
            };
            _context.CourseCompletions.Add(row);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _context.Entry(row).State = EntityState.Detached;
            }
        }

        public const double WatchedShare = 0.85;

        // A video lesson completes only after at least 85% of it was watched. The player measures this (the server does not
        // decode videos), so the check stops a skipped player or a hand-made call, not a determined attacker.
        public async Task<CourseProgress> CompleteWatchedLessonAsync(int studentId, int courseId, int lessonId,
            double watchedSeconds, double durationSeconds, bool skipWatchCheck = false)
        {
            var hasVideo = await _context.Lessons.Where(l => l.Id == lessonId && l.CourseId == courseId)
                .Select(l => l.VideoUrl != null && l.VideoUrl != "").FirstOrDefaultAsync();
            if (hasVideo && !skipWatchCheck && (durationSeconds <= 0 || watchedSeconds < durationSeconds * WatchedShare))
                throw new DomainException("Dersi tamamlamak için videonun en az %85'ini izleyin.");
            var progress = await CompleteLessonAsync(studentId, courseId, lessonId);
            // an old video lesson with no known length takes the player's measurement once (catalogue duration filter)
            if (hasVideo && LessonDuration.Valid((int)durationSeconds) is int measured)
                await _context.Lessons.Where(l => l.Id == lessonId && l.DurationSeconds == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(l => l.DurationSeconds, measured));
            return progress;
        }

        public async Task<CourseProgress> CompleteLessonAsync(int studentId, int courseId, int lessonId)
        {
            var enrollment = await _context.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId)
                ?? throw new ForbiddenException("Bu kursa kayıtlı değilsiniz.");
            if (!await _context.Lessons.AnyAsync(l => l.Id == lessonId && l.CourseId == courseId))
                throw new NotFoundException("Ders bulunamadı.");
            if (!await _context.LessonCompletions.AnyAsync(c => c.StudentId == studentId && c.LessonId == lessonId))
            {
                var done = new LessonCompletion { StudentId = studentId, LessonId = lessonId };
                _context.LessonCompletions.Add(done);
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    // concurrent second request (double click): the first one already marked the lesson
                    _context.Entry(done).State = EntityState.Detached;
                }
            }

            var progress = (await GetProgressAsync(studentId, new[] { courseId }))[courseId];
            enrollment.Status = progress.IsComplete ? EnrollmentStatus.Completed : EnrollmentStatus.InProgress;
            await _context.SaveChangesAsync();
            if (progress.IsComplete) await RecordCompletionAsync(studentId, courseId, progress.LastCompletedAt);
            return progress;
        }

        public async Task<IEnumerable<EnrollmentDto>> GetStudentEnrollmentsAsync(int studentId)
        {
            var list = await _context.Enrollments
                .Where(e => e.StudentId == studentId && !e.IsDeleted)
                .Select(EnrollmentDto.FromEntity)
                .ToListAsync();
            var progress = await GetProgressAsync(studentId, list.Select(e => e.CourseId).ToList());
            foreach (var e in list)
            {
                var p = progress[e.CourseId];
                e.CompletedLessons = p.Done;
                e.TotalLessons = p.Total;
                e.ProgressPercent = p.Percent;
                e.CompletedAt = p.IsComplete ? p.LastCompletedAt : null;
            }
            return list;
        }
    }
}