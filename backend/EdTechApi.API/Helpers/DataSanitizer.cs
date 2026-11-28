using EdTechApi.Core.Entities;
using EdTechApi.Core.Constants;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Helpers
{
    // On startup (after seed), brings legacy or incomplete records into expected format. Only uses EF queries
    // (SQLite in tests). Returns number of modified rows.
    public static class DataSanitizer
    {
        public static int Run(AppDbContext db)
        {
            var changed = 0;

            // legacy profiles with empty numbers are numbered like registration flow (number is unique: written one by one)
            void Number()
            {
                foreach (var s in db.Students.IgnoreQueryFilters().Where(s => s.StudentNumber == "").ToList())
                { s.StudentNumber = MemberNumber.For(s.Id); db.SaveChanges(); changed++; }
                foreach (var t in db.Teachers.IgnoreQueryFilters().Where(t => t.TeacherNumber == "").ToList())
                { t.TeacherNumber = MemberNumber.For(t.Id); db.SaveChanges(); changed++; }
            }
            Number();

            // student account (User) cannot buy or join courses without an enrollment profile; created for those missing one
            foreach (var u in db.Users.Where(u => u.Role == UserRoles.Student
                         && !db.Students.IgnoreQueryFilters().Any(s => s.UserId == u.Id)).ToList())
            {
                db.Students.Add(new Student { FirstName = u.FirstName, LastName = u.LastName, Email = u.Email, UserId = u.Id });
                db.SaveChanges();
                changed++;
                Number();
            }
            // teacher account cannot create courses without a teacher profile
            // first category as a starting branch (none while the list is empty); the admin changes it later
            var branch = db.Categories.OrderBy(c => c.Id).FirstOrDefault();
            foreach (var u in db.Users.Where(u => u.Role == UserRoles.Teacher
                         && !db.Teachers.IgnoreQueryFilters().Any(t => t.UserId == u.Id)).ToList())
            {
                db.Teachers.Add(new Teacher { FirstName = u.FirstName, LastName = u.LastName, Email = u.Email, UserId = u.Id,
                    Categories = branch == null ? new List<Category>() : new List<Category> { branch } });
                db.SaveChanges();
                changed++;
                Number();
            }

            // courses older than the CreatedAt column carry its default (0001-01-01), so the catalogue's newest-first
            // order misplaces them: their first known enrollment date stands in, otherwise the time of this fix
            foreach (var c in db.Courses.IgnoreQueryFilters().Where(c => c.CreatedAt == DateTime.MinValue).ToList())
            {
                c.CreatedAt = db.Enrollments.IgnoreQueryFilters().Where(e => e.CourseId == c.Id && e.EnrollmentDate > DateTime.MinValue)
                    .Min(e => (DateTime?)e.EnrollmentDate) ?? DateTime.UtcNow;
                changed++;
            }
            db.SaveChanges();

            changed += RecordCourseCompletions(db);
            return changed;
        }

        // Persists completions completed before CourseCompletion table or derived from lesson completions
        // written directly by seed: badges and teacher's graduate count are read from this table.
        public static int RecordCourseCompletions(AppDbContext db)
        {
            var totals = db.Lessons.GroupBy(l => l.CourseId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionary(x => x.Key, x => x.Count);
            var done = db.LessonCompletions.Where(c => c.Lesson != null)
                .GroupBy(c => new { c.StudentId, c.Lesson!.CourseId })
                .Select(g => new { g.Key.StudentId, g.Key.CourseId, Count = g.Count(), At = g.Max(c => c.CompletedAt) })
                .ToList()
                .Where(d => totals.TryGetValue(d.CourseId, out var n) && d.Count >= n)
                .ToList();
            if (done.Count == 0) return 0;
            var have = db.CourseCompletions.Select(c => new { c.StudentId, c.CourseId }).ToList()
                .Select(c => (c.StudentId, c.CourseId)).ToHashSet();
            var courseIds = done.Select(d => d.CourseId).Distinct().ToList();
            var courses = db.Courses.IgnoreQueryFilters().Where(c => courseIds.Contains(c.Id))
                .Select(c => new { c.Id, Category = c.Category.Name, c.Title }).ToDictionary(c => c.Id);
            var added = 0;
            foreach (var d in done.Where(d => !have.Contains((d.StudentId, d.CourseId)) && courses.ContainsKey(d.CourseId)))
            {
                var c = courses[d.CourseId];
                db.CourseCompletions.Add(new CourseCompletion
                {
                    StudentId = d.StudentId, CourseId = d.CourseId, Category = c.Category, Title = c.Title, CompletedAt = d.At
                });
                added++;
            }
            db.SaveChanges();
            return added;
        }
    }
}
