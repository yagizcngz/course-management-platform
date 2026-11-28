using EdTechApi.Core.DTOs;
using EdTechApi.Core.Constants;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // GET /api/teachers: e-mail and teacher number reach only admins and the teacher themself; for everyone else
    // both come back as empty strings (TeacherNumber is non-nullable, so it used to be set to null)
    public class TeacherPrivacyTests : SqliteTest
    {
        public TeacherPrivacyTests()
        {
            var users = new[]
            {
                new User { Username = "hoca", Role = UserRoles.Teacher, Email = "h@test" },
                new User { Username = "ayse", Role = "User", Email = "a@test" },
                new User { Username = "admin", Role = "Admin", Email = "ad@test" }
            };
            Db.Users.AddRange(users);
            Db.SaveChanges();
            Db.Teachers.Add(new Teacher { FirstName = "Hoca", LastName = "H", Email = "h@test", TeacherNumber = "T1", UserId = users[0].Id });
            Db.SaveChanges();
        }

        private async Task<TeacherDto> ListAs(string username, string role)
        {
            var controller = new TeachersController(new TeacherService(Db), Db)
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
            var ok = Assert.IsType<OkObjectResult>(await controller.GetAll(null, null));
            return Assert.Single(Assert.IsAssignableFrom<IEnumerable<TeacherDto>>(ok.Value));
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
