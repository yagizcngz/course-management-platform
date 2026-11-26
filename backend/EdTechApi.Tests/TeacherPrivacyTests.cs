using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // GET /api/teachers: e-mail and teacher number reach only admins and the teacher themself; for everyone else
    // both come back as empty strings (TeacherNumber is non-nullable, so it used to be set to null)
    public class TeacherPrivacyTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly AppDbContext _db;

        public TeacherPrivacyTests()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
            _db.Database.EnsureCreated();
            var users = new[]
            {
                new User { Username = "hoca", Role = "Teacher", Email = "h@test" },
                new User { Username = "ayse", Role = "User", Email = "a@test" },
                new User { Username = "admin", Role = "Admin", Email = "ad@test" }
            };
            _db.Users.AddRange(users);
            _db.SaveChanges();
            _db.Teachers.Add(new Teacher { FirstName = "Hoca", LastName = "H", Email = "h@test", TeacherNumber = "T1", UserId = users[0].Id });
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
            _connection.Dispose();
        }

        private async Task<Teacher> ListAs(string username, string role)
        {
            var controller = new TeachersController(new TeacherService(_db), _db)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(JwtRegisteredClaimNames.Sub, _db.Users.Single(u => u.Username == username).Id.ToString()),
                            new Claim(ClaimsPrincipalExtensions.UsernameClaim, username),
                            new Claim(ClaimTypes.Role, role)
                        }, "jwt"))
                    }
                }
            };
            var ok = Assert.IsType<OkObjectResult>(await controller.GetAll());
            return Assert.Single(Assert.IsAssignableFrom<IEnumerable<Teacher>>(ok.Value));
        }

        [Fact]
        public async Task Other_users_get_empty_email_and_number()
        {
            var t = await ListAs("ayse", "User");
            Assert.Equal("", t.Email);
            Assert.Equal("", t.TeacherNumber);
        }

        [Theory]
        [InlineData("admin", "Admin")]
        [InlineData("hoca", "Teacher")]
        public async Task Admins_and_the_teacher_see_both(string username, string role)
        {
            var t = await ListAs(username, role);
            Assert.Equal("h@test", t.Email);
            Assert.Equal("T1", t.TeacherNumber);
        }
    }
}
