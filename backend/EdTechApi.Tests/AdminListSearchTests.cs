using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace EdTechApi.Tests
{
    // The growing admin lists always page (no parameters = page 1 of 20) and search on the server, since a
    // browser-side search would only see the page it holds.
    public class AdminListSearchTests : SqliteTest
    {
        private static T AsAdmin<T>(T controller) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "jwt"))
                }
            };
            return controller;
        }

        private static (List<T> Rows, string Total) Read<T>(ControllerBase controller, IActionResult result) =>
            (Assert.IsAssignableFrom<IEnumerable<T>>(Assert.IsType<OkObjectResult>(result).Value).ToList(),
             controller.Response.Headers[PagedResult.TotalCountHeader].ToString());

        private void AddStudents(int count)
        {
            for (var i = 1; i <= count; i++)
                Db.Students.Add(new Student { FirstName = $"Ad{i}", LastName = "Soyad", Email = $"s{i}@test", StudentNumber = $"N{i:000}" });
            Db.SaveChanges();
        }

        [Fact]
        public async Task Students_without_page_parameters_get_the_first_page()
        {
            AddStudents(25);
            var controller = AsAdmin(new StudentsController(new StudentService(Db), Db));

            var (rows, total) = Read<StudentDto>(controller, await controller.GetAll(null, null, null));

            Assert.Equal((PageRequest.DefaultPageSize, "25"), (rows.Count, total));
        }

        [Theory]
        [InlineData("Ad7 Soyad", 1)] // full name
        [InlineData("N01", 10)] // number N010..N019
        [InlineData("s25@test", 1)] // e-mail
        [InlineData("  ", 25)] // blank: no filter
        public async Task Students_search_name_number_and_email(string q, int expected)
        {
            AddStudents(25);
            var controller = AsAdmin(new StudentsController(new StudentService(Db), Db));

            var (_, total) = Read<StudentDto>(controller, await controller.GetAll(q, 1, 5));

            Assert.Equal(expected.ToString(), total);
        }

        [Fact]
        public async Task Support_requests_filter_by_tab_and_text()
        {
            var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Db.SupportRequests.AddRange(
                new SupportRequest { Name = "Ali", Email = "a@test", Message = "şifre", CreatedAt = t0 },
                new SupportRequest { Name = "Veli", Email = "v@test", Message = "ödeme", CreatedAt = t0.AddDays(1) },
                new SupportRequest { Name = "Can", Email = "c@test", Message = "şifre yok", CreatedAt = t0.AddDays(2),
                    IsResolved = true, RepliedAt = t0.AddDays(3) },
                new SupportRequest { Name = "Ece", Email = "e@test", Message = "kurs", CreatedAt = t0.AddDays(4),
                    IsResolved = true, RepliedAt = t0.AddDays(5) });
            Db.SaveChanges();
            var controller = AsAdmin(new SupportRequestsController(Db, null!, NullLogger<SupportRequestsController>.Instance));
            string Name(object r) => (string)r.GetType().GetProperty("Name")!.GetValue(r)!;

            var (open, _) = Read<object>(controller, await controller.GetAllRequests(null, false, null, null));
            var (answered, _) = Read<object>(controller, await controller.GetAllRequests(null, true, null, null));
            var (found, _) = Read<object>(controller, await controller.GetAllRequests("şifre", null, null, null));

            Assert.Equal(["Veli", "Ali"], open.Select(Name));
            Assert.Equal(["Ece", "Can"], answered.Select(Name)); // latest reply first
            Assert.Equal(["Can", "Ali"], found.Select(Name));
        }

        [Fact]
        public async Task Teacher_applications_search_name_username_and_email()
        {
            var users = new[]
            {
                new User { Username = "ayse_k", Role = "User", FirstName = "Ayşe", LastName = "Kaya", Email = "ayse@test" },
                new User { Username = "bora", Role = "User", FirstName = "Bora", LastName = "Tan", Email = "bt@test" }
            };
            Db.Users.AddRange(users);
            Db.SaveChanges();
            foreach (var u in users) Db.TeacherApplications.Add(new TeacherApplication { UserId = u.Id, AboutMe = "x" });
            Db.SaveChanges();
            var service = new TeacherApplicationService(Db);

            Assert.Equal(1, (await service.GetAllAsync(new PageRequest(1, 20), "Ayşe Kaya")).Total);
            Assert.Equal(1, (await service.GetAllAsync(new PageRequest(1, 20), "bora")).Total);
            Assert.Equal(1, (await service.GetAllAsync(new PageRequest(1, 20), "bt@")).Total);
            Assert.Equal(2, (await service.GetAllAsync(new PageRequest(1, 20))).Total);
        }
    }
}
