using EdTechApi.API.Controllers;
using EdTechApi.Business.Services;
using EdTechApi.Business.ValidationRules;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EdTechApi.Tests
{
    // Admin add/edit of teachers: request DTOs, branches from the category list, a generated number.
    public class TeacherServiceTests : SqliteTest
    {
        private readonly TeacherService _teachers;
        private readonly Teacher _hoca;

        public TeacherServiceTests()
        {
            Db.Categories.AddRange(new Category { Name = "Yazılım" }, new Category { Name = "Müzik" });
            _hoca = new Teacher { FirstName = "Ali", LastName = "Kaya", Email = "ali@test", TeacherNumber = "260000001", Branch = "Yazılım, Müzik" };
            Db.Teachers.Add(_hoca);
            Db.SaveChanges();
            Db.Courses.Add(new Course { Title = "Gitar", Category = "Müzik", MaxCapacity = 5, TeacherId = _hoca.Id });
            Db.SaveChanges();
            _teachers = new TeacherService(Db);
        }

        private static TeacherRequest Request(string branch, string? picture = null) =>
            new() { FirstName = " Ece ", LastName = " Er ", Email = "ece@test", Branch = branch, ProfilePictureUrl = picture };

        private TeachersController Controller() =>
            new(_teachers, Db) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };

        [Fact]
        public async Task Adding_canonicalises_branches_and_numbers_the_teacher()
        {
            var added = await _teachers.AddTeacherAsync(Request("yazılım"));

            var row = NewContext().Teachers.Single(t => t.Id == added.Id);
            Assert.Equal(("Ece", "Er", "Yazılım", MemberNumber.For(row.Id)), (row.FirstName, row.LastName, row.Branch, row.TeacherNumber));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.AddTeacherAsync(Request("Astroloji")));
        }

        [Fact]
        public async Task Updating_cannot_drop_a_branch_the_teacher_still_teaches()
        {
            await Assert.ThrowsAsync<DomainException>(() => _teachers.UpdateTeacherAsync(_hoca.Id, Request("Yazılım")));

            Assert.True(await _teachers.UpdateTeacherAsync(_hoca.Id, Request("müzik")));
            Assert.Equal(("Ece", "Müzik"), NewContext().Teachers.Select(t => new { t.FirstName, t.Branch }).AsEnumerable()
                .Select(t => (t.FirstName, t.Branch!)).Single());
            Assert.False(await _teachers.UpdateTeacherAsync(9999, Request("Müzik")));
        }

        [Fact]
        public async Task An_unsafe_picture_url_is_refused()
        {
            var update = await Controller().UpdateTeacher(_hoca.Id, Request("Müzik", "javascript:alert(1)"));
            var create = await Controller().CreateTeacher(Request("Müzik", "http://evil.test/x.png"));

            Assert.Equal(SafeUrl.Error, Assert.IsType<BadRequestObjectResult>(update).Value);
            Assert.IsType<BadRequestObjectResult>(create);
            Assert.Null(NewContext().Teachers.Single().ProfilePictureUrl);
        }

        [Fact]
        public void The_validator_checks_names_email_and_branch()
        {
            var bad = new TeacherRequestValidator().Validate(new TeacherRequest { FirstName = "A", LastName = "", Email = "x", Branch = "" });
            Assert.Equal(["LastName", "Email", "Branch"], bad.Errors.Select(e => e.PropertyName).ToArray());
        }
    }
}
