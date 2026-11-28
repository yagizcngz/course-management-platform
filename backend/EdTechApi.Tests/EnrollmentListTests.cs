using EdTechApi.Core.Constants;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // GET /api/enrollments: admins see every row; others see full rows only for themselves and the courses they
    // teach, and the rest only as anonymous rows so course cards can still count students.
    public class EnrollmentListTests : SqliteTest
    {
        private readonly int _ayseStudentId, _taughtCourseId, _otherCourseId;

        public EnrollmentListTests()
        {
            var users = new[]
            {
                new User { Username = "ayse", Role = "User", Email = "a@test" },
                new User { Username = "mehmet", Role = "User", Email = "m@test" },
                new User { Username = "hoca", Role = UserRoles.Teacher, Email = "h@test" },
                new User { Username = "admin", Role = "Admin", Email = "ad@test" }
            };
            Db.Users.AddRange(users);
            Db.SaveChanges();
            var ayse = new Student { FirstName = "Ayşe", LastName = "A", Email = "a@test", StudentNumber = "S1", UserId = users[0].Id };
            var mehmet = new Student { FirstName = "Mehmet", LastName = "M", Email = "m@test", StudentNumber = "S2", UserId = users[1].Id };
            var teacher = new Teacher { FirstName = "Hoca", LastName = "H", Email = "h@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = users[2].Id };
            Db.AddRange(ayse, mehmet, teacher);
            Db.SaveChanges();
            var taught = new Course { Title = "Taught", Category = Cat("Genel"), MaxCapacity = 10, TeacherId = teacher.Id };
            var other = new Course { Title = "Other", Category = Cat("Genel"), MaxCapacity = 10 };
            Db.AddRange(taught, other);
            Db.SaveChanges();
            Db.Enrollments.AddRange(
                new Enrollment { StudentId = ayse.Id, CourseId = other.Id },
                new Enrollment { StudentId = mehmet.Id, CourseId = other.Id },
                new Enrollment { StudentId = mehmet.Id, CourseId = taught.Id });
            Db.SaveChanges();
            (_ayseStudentId, _taughtCourseId, _otherCourseId) = (ayse.Id, taught.Id, other.Id);
        }

        private async Task<List<EnrollmentDto>> ListAs(string username, string role, int? courseId = null, int? page = null, int? pageSize = null,
            string? q = null)
        {
            var controller = new EnrollmentsController(new EnrollmentService(Db), null!, Db)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(JwtRegisteredClaimNames.Sub, Db.Users.Single(u => u.Username == username).Id.ToString()),
                            new Claim(ClaimsPrincipalExtensions.UsernameClaim, username),
                            new Claim(ClaimTypes.Role, role)
                        }, "jwt"))
                    }
                }
            };
            var ok = Assert.IsType<OkObjectResult>(await controller.GetAllEnrollments(courseId, q, page, pageSize));
            return ((IEnumerable<EnrollmentDto>)ok.Value!).ToList();
        }

        [Fact]
        public async Task Search_reads_names_only_where_the_caller_may_see_them()
        {
            // Ayşe is enrolled only in a course the teacher does not give: her name must not find her row
            Assert.Empty(await ListAs("hoca", UserRoles.Teacher, q: "Ayşe"));
            Assert.Equal([_taughtCourseId], (await ListAs("hoca", UserRoles.Teacher, q: "Mehmet")).Select(e => e.CourseId));
            Assert.Equal(2, (await ListAs("admin", "Admin", q: "Mehmet")).Count);
            Assert.Equal([_ayseStudentId], (await ListAs("admin", "Admin", q: "S1")).Select(e => e.StudentId));
            // a course title is public, its rows stay anonymous
            Assert.All(await ListAs("hoca", UserRoles.Teacher, q: "Other"), e => Assert.False(Identified(e)));
        }

        [Fact]
        public async Task No_page_parameters_means_the_first_page()
        {
            var student = Db.Students.First();
            for (var i = 0; i < 25; i++)
                Db.Courses.Add(new Course { Title = $"Extra{i}", Category = Cat("Genel"), MaxCapacity = 10 });
            Db.SaveChanges();
            foreach (var c in Db.Courses.Where(c => c.Title.StartsWith("Extra")).ToList())
                Db.Enrollments.Add(new Enrollment { StudentId = student.Id, CourseId = c.Id });
            Db.SaveChanges();

            Assert.Equal(PageRequest.DefaultPageSize, (await ListAs("admin", "Admin")).Count);
        }

        private static bool Identified(EnrollmentDto e) => e.StudentId != 0 || e.StudentFullName != "" || e.StudentNumber != "";

        [Fact]
        public async Task Admin_sees_every_student()
        {
            Assert.All(await ListAs("admin", "Admin"), e => Assert.True(Identified(e)));
        }

        [Fact]
        public async Task A_student_sees_only_their_own_rows_and_counts_for_the_rest()
        {
            var rows = await ListAs("ayse", "User");

            Assert.Equal(3, rows.Count);
            var mine = Assert.Single(rows, Identified);
            Assert.Equal(_ayseStudentId, mine.StudentId);
            Assert.Equal(2, rows.Count(e => e.CourseId == _otherCourseId));
        }

        [Fact]
        public async Task A_teacher_sees_students_of_their_own_course_only()
        {
            var rows = await ListAs("hoca", "Teacher");

            Assert.Equal(3, rows.Count);
            Assert.All(rows.Where(e => e.CourseId == _taughtCourseId), e => Assert.True(Identified(e)));
            Assert.All(rows.Where(e => e.CourseId == _otherCourseId), e => Assert.False(Identified(e)));
        }

        [Fact]
        public async Task The_second_page_holds_the_remaining_row()
        {
            var first = await ListAs("admin", "Admin", page: 1, pageSize: 2);
            var second = await ListAs("admin", "Admin", page: 2, pageSize: 2);

            Assert.Equal((2, 1), (first.Count, second.Count));
            Assert.DoesNotContain(second[0].Id, first.Select(e => e.Id));
        }

        [Fact]
        public async Task A_course_filter_returns_only_that_courses_rows()
        {
            var rows = await ListAs("hoca", "Teacher", _taughtCourseId);

            var row = Assert.Single(rows);
            Assert.True(Identified(row));
            Assert.Equal(2, (await ListAs("hoca", "Teacher", _otherCourseId)).Count);
        }
    }
}
