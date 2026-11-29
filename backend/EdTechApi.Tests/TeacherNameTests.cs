using EdTechApi.Core.DTOs;
using EdTechApi.Core.Constants;
using Microsoft.Extensions.Logging.Abstractions;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace EdTechApi.Tests
{
    // A course has no copy of its teacher's name: the course response reads it from the teacher, so both rename
    // paths show at once, and the catalogue search finds a course by its teacher's name.
    public class TeacherNameTests : SqliteTest
    {
        private readonly Teacher _teacher;
        private readonly User _user;
        private readonly Course _taught, _orphan;

        public TeacherNameTests()
        {
            _user = new User { Username = "hoca", Role = UserRoles.Teacher, FirstName = "Eski", LastName = "Ad", Email = "h@test" };
            Db.Users.Add(_user);
            Db.Categories.Add(new Category { Name = "Genel" });
            Db.SaveChanges();
            _teacher = new Teacher { FirstName = "Eski", LastName = "Ad", Email = "h@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = _user.Id };
            Db.Teachers.Add(_teacher);
            Db.SaveChanges();
            _taught = new Course { Title = "A", Category = Cat("Genel"), MaxCapacity = 5, TeacherId = _teacher.Id };
            _orphan = new Course { Title = "C", Category = Cat("Genel"), MaxCapacity = 5 };
            Db.Courses.AddRange(_taught, _orphan);
            Db.SaveChanges();
        }

        private async Task<string?[]> Names()
        {
            var courses = new CourseService(NewContext());
            return new[] { (await courses.GetCourseByIdAsync(_taught.Id))!.TeacherName, (await courses.GetCourseByIdAsync(_orphan.Id))!.TeacherName };
        }

        [Fact]
        public async Task Admin_rename_shows_on_the_teachers_courses()
        {
            await new TeacherService(Db).UpdateTeacherAsync(_teacher.Id,
                new TeacherRequest { FirstName = "Yeni", LastName = "Ad", Email = "h@test", CategoryIds = Ids("Genel") });

            Assert.Equal(new[] { "Yeni Ad", null }, await Names());
        }

        [Fact]
        public async Task Teacher_renaming_themselves_shows_on_their_courses()
        {
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), null!, NullLogger<ProfileController>.Instance)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(JwtRegisteredClaimNames.Sub, _user.Id.ToString()),
                            new Claim(ClaimsPrincipalExtensions.UsernameClaim, "hoca"), new Claim(ClaimTypes.Role, "Teacher")
                        }, "test"))
                    }
                }
            };

            Assert.IsType<OkObjectResult>(await profile.UpdateMe(new UpdateProfileRequest { FirstName = "Yeni", LastName = "Ad" }));

            Assert.Equal(new[] { "Yeni Ad", null }, await Names());
        }

        [Fact]
        public async Task Search_finds_a_course_by_its_teachers_name()
        {
            var hits = (await new CourseService(NewContext()).GetAllCoursesAsync(search: "Eski Ad")).Items;

            Assert.Equal(new[] { "A" }, hits.Select(c => c.Title));
        }
    }
}
