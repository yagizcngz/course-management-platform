using System.Reflection;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using Microsoft.AspNetCore.Authorization;

namespace EdTechApi.Tests
{
    // GET /api/dashboard/report: the Reports page totals come from SQL instead of the page adding up full lists.
    public class ReportSummaryTests : SqliteTest
    {
        private static readonly DateTime Now = new(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public async Task Counts_totals_growth_trend_and_recent_students()
        {
            var cat = Cat("Genel");
            var teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Categories = [cat] };
            var goneTeacher = new Teacher { FirstName = "G", LastName = "G", Email = "g@test", TeacherNumber = "T2", IsDeleted = true };
            var course = new Course { Title = "Algebra", Category = cat, MaxCapacity = 10, Teacher = teacher };
            var goneCourse = new Course { Title = "Old", Category = cat, MaxCapacity = 10, IsDeleted = true };
            Student S(int n, DateTime created, bool deleted = false) => new()
            {
                FirstName = $"S{n}", LastName = "L", Email = $"s{n}@test", StudentNumber = $"N{n}", CreatedAt = created, IsDeleted = deleted
            };
            var students = new List<Student>
            {
                S(1, Now.AddDays(-1)),               // this month
                S(2, Now.AddDays(-2)),               // this month
                S(3, new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc)), // last month
                S(4, new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc)),
                S(5, new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc)),
                S(6, new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc)),
                S(7, Now, deleted: true)
            };
            Db.AddRange(teacher, goneTeacher, course, goneCourse);
            Db.Students.AddRange(students);
            Db.SaveChanges();
            Db.Enrollments.AddRange(
                new Enrollment { StudentId = students[0].Id, CourseId = course.Id, EnrollmentDate = Now.AddDays(-3) },
                new Enrollment { StudentId = students[1].Id, CourseId = course.Id, EnrollmentDate = Now.AddDays(-40) },
                new Enrollment { StudentId = students[2].Id, CourseId = course.Id, EnrollmentDate = Now.AddMonths(-13) },
                new Enrollment { StudentId = students[3].Id, CourseId = course.Id, EnrollmentDate = Now, IsDeleted = true });
            Db.SaveChanges();

            var r = await new ReportService(Db).GetSummaryAsync(Now, TimeZoneInfo.Utc);

            Assert.Equal((6, 1, 1), (r.Students, r.Teachers, r.Courses));
            Assert.Equal((1, 1, 1, 1), (r.DeletedStudents, r.DeletedTeachers, r.DeletedCourses, r.DeletedEnrollments));
            Assert.Equal((2, 1), (r.NewStudentsThisMonth, r.NewStudentsLastMonth));
            Assert.Equal((1, 1), (r.EnrollmentsLast30Days, r.EnrollmentsPrevious30Days));

            Assert.Equal(12, r.MonthlyEnrollments.Count);
            Assert.Equal((2025, 4), (r.MonthlyEnrollments[0].Year, r.MonthlyEnrollments[0].Month));
            Assert.Equal((2026, 3, 1), (r.MonthlyEnrollments[^1].Year, r.MonthlyEnrollments[^1].Month, r.MonthlyEnrollments[^1].Count));
            Assert.Equal(1, r.MonthlyEnrollments.Single(m => m.Year == 2026 && m.Month == 2).Count);
            Assert.Equal(2, r.MonthlyEnrollments.Sum(m => m.Count)); // the 13-month-old and the deleted one are out

            Assert.Equal(["S1", "S2", "S3", "S4", "S5"], r.RecentStudents.Select(s => s.FirstName));
            Assert.Equal(["Algebra"], r.RecentStudents[0].Courses);
            Assert.Equal(Now.AddDays(-3), r.RecentStudents[0].LastEnrolledAt);
            Assert.Empty(r.RecentStudents[4].Courses);
            Assert.Null(r.RecentStudents[4].LastEnrolledAt);
        }

        [Fact]
        public async Task January_compares_with_the_previous_December()
        {
            Db.Students.AddRange(
                new Student { FirstName = "A", LastName = "L", Email = "a@test", StudentNumber = "N1", CreatedAt = new DateTime(2027, 1, 2, 9, 0, 0, DateTimeKind.Utc) },
                new Student { FirstName = "B", LastName = "L", Email = "b@test", StudentNumber = "N2", CreatedAt = new DateTime(2026, 12, 31, 9, 0, 0, DateTimeKind.Utc) },
                new Student { FirstName = "C", LastName = "L", Email = "c@test", StudentNumber = "N3", CreatedAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc) });
            Db.SaveChanges();

            var r = await new ReportService(Db).GetSummaryAsync(new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc), TimeZoneInfo.Utc);

            Assert.Equal((1, 1), (r.NewStudentsThisMonth, r.NewStudentsLastMonth));
            Assert.Equal((2026, 2), (r.MonthlyEnrollments[0].Year, r.MonthlyEnrollments[0].Month));
        }

        [Fact]
        public async Task Months_follow_the_viewers_time_zone()
        {
            // 22:30 UTC on 28 February is 01:30 on 1 March in Istanbul (UTC+3)
            var cat = Cat("Genel");
            var course = new Course { Title = "C", Category = cat, MaxCapacity = 10 };
            var student = new Student { FirstName = "A", LastName = "L", Email = "a@test", StudentNumber = "N1",
                CreatedAt = new DateTime(2026, 2, 28, 22, 30, 0, DateTimeKind.Utc) };
            Db.AddRange(course, student);
            Db.SaveChanges();
            Db.Enrollments.Add(new Enrollment { StudentId = student.Id, CourseId = course.Id, EnrollmentDate = student.CreatedAt });
            Db.SaveChanges();
            var istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

            var local = await new ReportService(Db).GetSummaryAsync(Now, istanbul);
            var utc = await new ReportService(Db).GetSummaryAsync(Now, TimeZoneInfo.Utc);

            Assert.Equal((1, 0), (local.NewStudentsThisMonth, local.NewStudentsLastMonth));
            Assert.Equal((1, 0), (local.MonthlyEnrollments[^1].Count, local.MonthlyEnrollments[^2].Count));
            Assert.Equal((0, 1), (utc.NewStudentsThisMonth, utc.NewStudentsLastMonth));
            Assert.Equal((0, 1), (utc.MonthlyEnrollments[^1].Count, utc.MonthlyEnrollments[^2].Count));
        }

        [Fact]
        public void Only_admins_read_the_report()
        {
            var roles = typeof(DashboardController).GetMethod(nameof(DashboardController.GetReport))!
                .GetCustomAttribute<AuthorizeAttribute>()?.Roles;
            Assert.Equal(RoleNames.Admins, roles);
        }
    }
}
