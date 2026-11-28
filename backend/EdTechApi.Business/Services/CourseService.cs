using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Exceptions;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class CourseService : ICourseService
    {
        private readonly AppDbContext _context;

        public CourseService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<CourseDto>> GetAllCoursesAsync(string? search = null, string? category = null, bool? isFeatured = null)
        {
            var query = _context.Courses.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(c => c.Title.Contains(search) || c.Description.Contains(search) || c.Category.Contains(search) || (c.SubCategory != null && c.SubCategory.Contains(search)) || c.Instructor.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(c => c.Category.ToLower() == category.ToLower());
            }

            if (isFeatured.HasValue)
            {
                query = query.Where(c => c.IsFeatured == isFeatured.Value);
            }

            return await query
                .AsNoTracking()
                .OrderByDescending(c => c.Enrollments.Count)
                .Select(CourseDto.FromEntity)
                .ToListAsync();
        }

        public async Task<IEnumerable<CourseDto>> GetPopularCoursesAsync(int count)
        {
            return await _context.Courses
                .AsNoTracking()
                .OrderByDescending(c => c.Enrollments.Count)
                .Take(count)
                .Select(CourseDto.FromEntity)
                .ToListAsync();
        }

        public async Task<List<CourseStats>> GetCourseStatsAsync()
        {
            var now = DateTime.UtcNow;
            DateTime d7 = now.AddDays(-7), d14 = now.AddDays(-14), d30 = now.AddDays(-30);
            var joins = await _context.Enrollments.AsNoTracking()
                .GroupBy(e => e.CourseId)
                .Select(g => new
                {
                    CourseId = g.Key,
                    Students = g.Count(),
                    Last7 = g.Count(e => e.EnrollmentDate >= d7),
                    Prev7 = g.Count(e => e.EnrollmentDate >= d14 && e.EnrollmentDate < d7),
                    Last30 = g.Count(e => e.EnrollmentDate >= d30)
                })
                .ToDictionaryAsync(x => x.CourseId);
            var ratings = await _context.CourseRatings.AsNoTracking()
                .GroupBy(r => r.CourseId)
                .Select(g => new { CourseId = g.Key, Sum = g.Sum(r => r.Stars), Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId);
            var lessons = await _context.Lessons.AsNoTracking()
                .GroupBy(l => l.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count(), Seconds = g.Sum(l => l.DurationSeconds ?? 0) })
                .ToDictionaryAsync(x => x.CourseId);

            return (await _context.Courses.AsNoTracking().Select(c => c.Id).ToListAsync())
                .Select(id =>
                {
                    joins.TryGetValue(id, out var j);
                    ratings.TryGetValue(id, out var r);
                    lessons.TryGetValue(id, out var l);
                    return new CourseStats(id, j?.Students ?? 0, j?.Last7 ?? 0, j?.Prev7 ?? 0, j?.Last30 ?? 0,
                        r == null ? 0 : Math.Round((double)r.Sum / r.Count, 2), r?.Count ?? 0,
                        l?.Count ?? 0, l?.Seconds ?? 0);
                })
                .ToList();
        }

        public async Task<CourseRatingSummary> GetRatingAsync(int courseId, int? studentId)
        {
            var q = _context.CourseRatings.AsNoTracking().Where(r => r.CourseId == courseId);
            var count = await q.CountAsync();
            var average = count == 0 ? 0 : Math.Round(await q.AverageAsync(r => r.Stars), 2);
            int? mine = studentId == null ? null
                : await q.Where(r => r.StudentId == studentId).Select(r => (int?)r.Stars).FirstOrDefaultAsync();
            var canRate = studentId != null && await OwnsCourseAsync(studentId.Value, courseId);
            return new CourseRatingSummary(average, count, mine, canRate);
        }

        public async Task<CourseRatingSummary> RateAsync(int studentId, int courseId, int stars)
        {
            if (stars is < 1 or > 5) throw new DomainException("Puan 1 ile 5 arasında olmalı.");
            if (!await _context.Courses.AnyAsync(c => c.Id == courseId)) throw new NotFoundException("Kurs bulunamadı.");
            if (!await OwnsCourseAsync(studentId, courseId))
                throw new ForbiddenException("Yalnızca kayıtlı olduğunuz veya bitirdiğiniz kursu puanlayabilirsiniz.");

            var rating = await _context.CourseRatings.FirstOrDefaultAsync(r => r.StudentId == studentId && r.CourseId == courseId);
            if (rating == null)
            {
                var added = new CourseRating { StudentId = studentId, CourseId = courseId, Stars = stars };
                _context.CourseRatings.Add(added);
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    // concurrent second request wrote first: that row is updated with this rating
                    _context.Entry(added).State = EntityState.Detached;
                    await _context.CourseRatings.Where(r => r.StudentId == studentId && r.CourseId == courseId)
                        .ExecuteUpdateAsync(s => s.SetProperty(r => r.Stars, stars).SetProperty(r => r.UpdatedAt, DateTime.UtcNow));
                }
            }
            else
            {
                rating.Stars = stars;
                rating.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
            return await GetRatingAsync(courseId, studentId);
        }

        public async Task<CourseRatingSummary> RemoveRatingAsync(int studentId, int courseId)
        {
            await _context.CourseRatings.Where(r => r.StudentId == studentId && r.CourseId == courseId).ExecuteDeleteAsync();
            return await GetRatingAsync(courseId, studentId);
        }

        // Enrolled (active enrollment) or completed students can rate; refunded and withdrawn students cannot
        private async Task<bool> OwnsCourseAsync(int studentId, int courseId) =>
            await _context.Enrollments.AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId)
            || await _context.CourseCompletions.AnyAsync(c => c.StudentId == studentId && c.CourseId == courseId);

        public async Task<CourseDto?> GetCourseByIdAsync(int id) =>
            await _context.Courses.AsNoTracking().Where(c => c.Id == id).Select(CourseDto.FromEntity).FirstOrDefaultAsync();

        public async Task<Course> AddCourseAsync(CourseRequest request)
        {
            var course = new Course { IsFeatured = request.IsFeatured };
            await ApplyAsync(course, request);
            await SyncInstructorFromTeacherAsync(course);
            _context.Courses.Add(course);
            await _context.SaveChangesAsync();
            return course;
        }

        public async Task<bool> UpdateCourseAsync(int id, CourseRequest request)
        {
            var course = await _context.Courses.FindAsync(id);
            if (course == null) return false;
            await ApplyAsync(course, request);
            await SyncInstructorFromTeacherAsync(course);
            await _context.SaveChangesAsync();
            return true;
        }

        // Copies the form onto the course after the rules that need the database: the category must be in the list
        // (stored in its canonical casing), subcategory and languages are normalised, and the teacher must teach that
        // category (Teacher.Branch may hold several comma-separated branches).
        private async Task ApplyAsync(Course course, CourseRequest request)
        {
            var category = await _context.Categories.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Name.ToLower() == request.Category.ToLower());
            if (category == null)
            {
                var all = await _context.Categories.Select(c => c.Name).ToListAsync();
                throw new DomainException($"Geçersiz kategori. Lütfen şu değerlerden birini seçin: {string.Join(", ", all)}");
            }
            if (request.TeacherId == null) throw new DomainException("Lütfen bir eğitmen seçin.");
            var teacher = await _context.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TeacherId)
                ?? throw new DomainException("Seçilen öğretmen bulunamadı.");
            var branches = (teacher.Branch ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (!branches.Contains(category.Name, StringComparer.OrdinalIgnoreCase))
            {
                var teacherBranch = string.IsNullOrWhiteSpace(teacher.Branch) ? "belirtilmemiş" : teacher.Branch;
                throw new DomainException($"Bu öğretmenin branşı ('{teacherBranch}') kursun kategorisiyle ('{category.Name}') eşleşmiyor.");
            }

            course.Title = request.Title;
            course.Description = request.Description;
            course.Category = category.Name;
            course.SubCategory = BranchOptions.NormalizeSubCategory(category.Name, request.SubCategory);
            course.Topic = string.IsNullOrWhiteSpace(request.Topic) ? null : request.Topic.Trim();
            course.Level = string.IsNullOrWhiteSpace(request.Level) ? null : request.Level;
            course.Language = CourseLanguages.Normalize(request.Language) ?? CourseLanguages.Default;
            course.SubtitleLanguages = CourseLanguages.NormalizeList(request.SubtitleLanguages, course.Language);
            course.Price = request.Price;
            course.MaxCapacity = request.MaxCapacity;
            course.ImageUrl = request.ImageUrl;
            course.TeacherId = teacher.Id;
        }

        public async Task DeleteCourseAsync(int id)
        {
            // Soft delete instead of hard delete: row remains in DB,
            // only marked as IsDeleted=true.
            var course = await _context.Courses.FindAsync(id);
            if (course != null)
            {
                course.IsDeleted = true;
                course.DeletedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
        }

        public async Task<IEnumerable<CourseDto>> GetDeletedCoursesAsync()
        {
            return await _context.Courses
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(c => c.IsDeleted)
                .Select(CourseDto.FromEntity)
                .ToListAsync();
        }

        public async Task<IEnumerable<CourseDto>> GetRecommendedCoursesAsync(int studentId, int count)
        {
            var enrolledCourseIds = await _context.Enrollments
                .Where(e => e.StudentId == studentId && !e.IsDeleted)
                .Select(e => e.CourseId)
                .ToListAsync();

            return await _context.Courses
                .AsNoTracking()
                .Where(c => !enrolledCourseIds.Contains(c.Id))
                .OrderByDescending(c => c.CreatedAt)
                .Take(count)
                .Select(CourseDto.FromEntity)
                .ToListAsync();
        }

        // If TeacherId is assigned to a course, automatically syncs Instructor free text field with that teacher's
        // name. This way legacy code paths (reports, card
        // view, etc.) can continue reading Instructor string, but this field
        // becomes "tek doğru kaynak" (source of truth) derived from TeacherId.
        private async Task SyncInstructorFromTeacherAsync(Course course)
        {
            if (!course.TeacherId.HasValue)
            {
                return;
            }

            var teacher = await _context.Teachers.FindAsync(course.TeacherId.Value);
            if (teacher != null)
            {
                course.Instructor = $"{teacher.FirstName} {teacher.LastName}".Trim();
            }
        }
    }

    // Active enrollments (total, last 7 days, prior 7 days, last 30 days), rating average and count, lesson count and total video duration
    public record CourseStats(int CourseId, int Students, int Last7, int Prev7, int Last30,
        double RatingAverage, int RatingCount, int Lessons, int DurationSeconds);

    // Average 0-5 (0 if no ratings); Mine is session student's rating, CanRate is whether they have the course
    public record CourseRatingSummary(double Average, int Count, int? Mine, bool CanRate);
}
