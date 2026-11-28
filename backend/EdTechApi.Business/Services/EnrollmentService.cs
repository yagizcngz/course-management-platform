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
                throw new ArgumentException("Öğrenci bulunamadı.");

            var course = await _context.Courses.FindAsync(courseId);
            if (course == null)
                throw new ArgumentException("Kurs bulunamadı.");

            var isAlreadyEnrolled = await _context.Enrollments
                .AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);

            if (isAlreadyEnrolled)
                throw new ArgumentException("Öğrenci bu kursa zaten kayıtlı.");

            // Locks course row (non-modifying UPDATE): concurrent enrollments to same course are serialized until transaction ends,
            // preventing capacity overflow. If caller is already in a transaction (purchase), runs within it.
            await using var tx = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await _context.Courses.Where(c => c.Id == courseId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.MaxCapacity, c => c.MaxCapacity));

            var currentEnrollmentCount = await _context.Enrollments
                .CountAsync(e => e.CourseId == courseId);

            if (currentEnrollmentCount >= course.MaxCapacity)
                throw new ArgumentException("Kurs kapasitesi tamamen dolu.");

            var enrollment = new Enrollment
            {
                StudentId = studentId,
                CourseId = courseId,
                EnrollmentDate = DateTime.UtcNow
            };

            await _context.Enrollments.AddAsync(enrollment);
            await _context.SaveChangesAsync();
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
            student.StudentNumber = DateTime.UtcNow.ToString("yy") + student.Id.ToString().PadLeft(7, '0');
            await _context.SaveChangesAsync();
            return student;
        }

        public async Task LeaveCourseAsync(int studentId, int courseId)
        {
            var enrollment = await _context.Enrollments
                .FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId);

            if (enrollment == null)
                throw new ArgumentException("Kayıt bulunamadı.");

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
                throw new ArgumentException("Kayıt bulunamadı.");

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
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Select(e => new EnrollmentDto
                {
                    Id = e.Id,
                    StudentId = e.StudentId,
                    StudentFullName = e.Student.FirstName + " " + e.Student.LastName,
                    StudentNumber = e.Student.StudentNumber,
                    CourseTitle = e.Course.Title,
                    CourseId = e.CourseId,
                    Status = e.Status,
                    EnrollmentDate = e.EnrollmentDate
                })
                .ToListAsync();
        }

        public async Task<IEnumerable<EnrollmentDto>> GetAllEnrollmentsAsync()
        {
            return await _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Select(e => new EnrollmentDto
                {
                    Id = e.Id,
                    StudentId = e.StudentId,
                    StudentFullName = e.Student.FirstName + " " + e.Student.LastName,
                    StudentNumber = e.Student.StudentNumber,
                    CourseTitle = e.Course.Title,
                    CourseId = e.CourseId,
                    Status = e.Status,
                    EnrollmentDate = e.EnrollmentDate 
                })
                .ToListAsync();
        }

        public const string InProgress = "Devam Ediyor", Completed = "Tamamlandı";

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
                .Select(c => new { c.Category, c.Title }).FirstOrDefaultAsync();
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

        public async Task<CourseProgress> CompleteLessonAsync(int studentId, int courseId, int lessonId)
        {
            var enrollment = await _context.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.CourseId == courseId)
                ?? throw new ArgumentException("Bu kursa kayıtlı değilsiniz.");
            if (!await _context.Lessons.AnyAsync(l => l.Id == lessonId && l.CourseId == courseId))
                throw new ArgumentException("Ders bulunamadı.");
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
            enrollment.Status = progress.IsComplete ? Completed : InProgress;
            await _context.SaveChangesAsync();
            if (progress.IsComplete) await RecordCompletionAsync(studentId, courseId, progress.LastCompletedAt);
            return progress;
        }

        public async Task<IEnumerable<EnrollmentDto>> GetStudentEnrollmentsAsync(int studentId)
        {
            var list = await _context.Enrollments
                .Include(e => e.Course)
                .Where(e => e.StudentId == studentId && !e.IsDeleted)
                .Select(e => new EnrollmentDto
                {
                    Id = e.Id,
                    StudentId = e.StudentId,
                    StudentFullName = e.Student.FirstName + " " + e.Student.LastName,
                    StudentNumber = e.Student.StudentNumber,
                    CourseTitle = e.Course.Title,
                    CourseId = e.CourseId,
                    Status = e.Status,
                    EnrollmentDate = e.EnrollmentDate
                })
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