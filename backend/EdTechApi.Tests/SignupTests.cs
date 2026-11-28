using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace EdTechApi.Tests
{
    public class SignupTests : SqliteTest
    {
        private readonly MemoryCache _cache = new(new MemoryCacheOptions());

        public SignupTests()
        {
            Db.Categories.Add(new Category { Name = "Matematik" });
            Db.Users.Add(new User { Username = "taken", Email = "taken@test.example", Password = "x" });
            Db.SaveChanges();
        }

        public override void Dispose()
        {
            _cache.Dispose();
            base.Dispose();
        }

        private sealed class Outbox : IEmailService
        {
            public string LastBody = "";
            public Task SendEmailAsync(string toEmail, string subject, string body)
            {
                LastBody = body;
                return Task.CompletedTask;
            }
        }

        private readonly Outbox _outbox = new();
        private string _code = "";

        // the real flow: ask for a code, read it from the mail
        private async Task SendCode()
        {
            Assert.IsType<OkObjectResult>(await Auth().SendVerificationEmail(new SendVerificationEmailRequest { Email = "new@test.example" }));
            _code = System.Text.RegularExpressions.Regex.Match(_outbox.LastBody, @">([A-Z2-9]{8})<").Groups[1].Value;
            Assert.Equal(VerificationCodeService.LetterCodeLength, _code.Length);
        }

        private AuthController Auth() => new(Db, _cache, _outbox, new VerificationCodeService(_cache), new AccountService(Db), new EdTechApi.API.Services.TokenService(new ConfigurationBuilder().Build()))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        private RegisterRequest Request(string username, bool teacher = false) => new()
        {
            FirstName = "Yeni", LastName = "Kişi", Username = username, Password = "Pass-2026",
            Email = "new@test.example", VerificationCode = _code,
            ApplyAsTeacher = teacher, Branch = teacher ? "Matematik" : null,
            AboutMe = teacher ? "On yıldır lise matematiği öğretiyorum, olimpiyat takımı çalıştırıyorum." : null
        };

        [Fact]
        public void Password_hash_never_serialises()
        {
            var json = System.Text.Json.JsonSerializer.Serialize(new Teacher { User = new User { Username = "t", Password = "$2a$hash" } });
            Assert.DoesNotContain("$2a$hash", json);
        }

        [Fact]
        public async Task Failed_signup_keeps_the_email_code_until_one_succeeds()
        {
            await SendCode();

            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(Auth().Register(Request("taken"))));
            // the same code still works after a validation error, and only once
            Assert.IsType<OkObjectResult>(await Mapped.Run(Auth().Register(Request("fresh"))));
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(Auth().Register(Request("again"))));
        }

        [Fact]
        public async Task Short_password_is_rejected_before_an_account_exists()
        {
            await SendCode();
            var request = Request("shorty");
            request.Password = "1234567";

            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(Auth().Register(request)));
            Assert.False(Db.Users.Any(u => u.Username == "shorty"));
        }

        [Fact]
        public async Task Approved_applicant_becomes_a_teacher_and_can_still_delete_the_account()
        {
            await SendCode();
            Assert.IsType<OkObjectResult>(await Mapped.Run(Auth().Register(Request("applicant", teacher: true))));
            var user = Db.Users.Single(u => u.Username == "applicant");
            Assert.Equal("User", user.Role); // no invite code: a learner until approved
            var app = Db.TeacherApplications.Single();

            var admin = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Admin") }, "test"));
            var applications = new TeacherApplicationsController(Db)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = admin } }
            };
            Assert.IsType<OkObjectResult>(await applications.Approve(app.Id));
            Assert.IsType<BadRequestObjectResult>(await applications.Approve(app.Id));

            Assert.Equal("Teacher", Db.Users.Single(u => u.Id == user.Id).Role);
            var teacher = Db.Teachers.Single(t => t.UserId == user.Id);
            Assert.Equal("Matematik", teacher.Branch);
            Assert.False(Db.Students.IgnoreQueryFilters().Any(s => s.UserId == user.Id));

            await new TeacherService(Db).DeleteTeacherAsync(teacher.Id);
            Assert.False(Db.Users.Any(u => u.Username == "applicant"));
        }
    }
}
