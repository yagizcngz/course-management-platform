using EdTechApi.API.Controllers;
using EdTechApi.Business.Services;
using EdTechApi.Business.ValidationRules;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Admin add/edit of students goes through request DTOs: only editable fields change, the number stays fixed.
    public class StudentServiceTests : SqliteTest
    {
        private readonly StudentService _students;
        private readonly Student _ayse;

        public StudentServiceTests()
        {
            _ayse = new Student { FirstName = "Ayşe", LastName = "Yılmaz", Email = "ayse@test", StudentNumber = "202600001" };
            Db.Students.Add(_ayse);
            Db.SaveChanges();
            _students = new StudentService(Db);
        }

        private static CreateStudentRequest Request(string number) =>
            new() { FirstName = " Can ", LastName = " Demir ", Email = " can@test ", StudentNumber = number };

        private StudentsController Controller()
        {
            var http = new DefaultHttpContext();
            http.Request.Scheme = "http";
            http.Request.Host = new HostString("localhost:5157");
            return new StudentsController(_students, Db) { ControllerContext = new ControllerContext { HttpContext = http } };
        }

        [Fact]
        public async Task Adding_saves_trimmed_fields_and_refuses_a_taken_number()
        {
            var added = await _students.AddStudentAsync(Request("202600002"));

            var row = NewContext().Students.Single(s => s.Id == added.Id);
            Assert.Equal(("Can", "Demir", "can@test", "202600002"), (row.FirstName, row.LastName, row.Email, row.StudentNumber));
            await Assert.ThrowsAsync<ConflictException>(() => _students.AddStudentAsync(Request("202600001")));
        }

        [Fact]
        public async Task Updating_changes_the_editable_fields_only()
        {
            var ok = await _students.UpdateStudentAsync(_ayse.Id, new UpdateStudentRequest
            {
                FirstName = "Ayşe Nur", LastName = "Kaya", Email = "nur@test", AboutMe = "Merhaba", ProfilePictureUrl = "/uploads/a.png"
            });

            Assert.True(ok);
            var row = NewContext().Students.Single();
            Assert.Equal(("Ayşe Nur", "Kaya", "nur@test", "Merhaba", "/uploads/a.png", "202600001"),
                (row.FirstName, row.LastName, row.Email, row.AboutMe, row.ProfilePictureUrl, row.StudentNumber));
            Assert.False(await _students.UpdateStudentAsync(9999, new UpdateStudentRequest { FirstName = "x", LastName = "y", Email = "x@test" }));
        }

        [Theory]
        [InlineData("javascript:alert(1)")]
        [InlineData("http://evil.test/x.png")]
        public async Task An_unsafe_picture_url_is_refused(string url)
        {
            var result = await Controller().UpdateStudent(_ayse.Id, new UpdateStudentRequest
            {
                FirstName = "A", LastName = "B", Email = "ayse@test", ProfilePictureUrl = url
            });

            Assert.Equal(SafeUrl.Error, Assert.IsType<BadRequestObjectResult>(result).Value);
            Assert.Null(NewContext().Students.Single().ProfilePictureUrl);
        }

        [Fact]
        public async Task A_picture_uploaded_to_this_api_is_accepted()
        {
            var url = "http://localhost:5157/uploads/profile-pictures/a.png";
            Assert.IsType<NoContentResult>(await Controller().UpdateStudent(_ayse.Id, new UpdateStudentRequest
            {
                FirstName = "A", LastName = "B", Email = "ayse@test", ProfilePictureUrl = url
            }));
            Assert.Equal(url, NewContext().Students.Single().ProfilePictureUrl);
        }

        [Fact]
        public void The_validators_check_names_email_and_number()
        {
            var create = new CreateStudentRequestValidator();
            Assert.True(create.Validate(Request("202600003")).IsValid);
            var bad = create.Validate(new CreateStudentRequest { FirstName = "", LastName = "x", Email = "not-an-address", StudentNumber = "12" });
            Assert.Equal(["FirstName", "Email", "StudentNumber"], bad.Errors.Select(e => e.PropertyName).ToArray());
        }

        [Fact]
        public async Task Deleting_a_student_closes_the_account_and_unlinks_its_teacher_profile()
        {
            var user = new User { Username = "ayse", Role = UserRoles.Teacher, Email = "ayse@test" };
            Db.Users.Add(user);
            Db.SaveChanges();
            _ayse.UserId = user.Id;
            Db.Teachers.Add(new Teacher { FirstName = "Ayşe", LastName = "Yılmaz", Email = "ayse@test", TeacherNumber = "T1", UserId = user.Id });
            Db.SaveChanges();

            await _students.DeleteStudentsAsync(_ayse.Id);

            using var db = NewContext();
            Assert.Equal(UserRoles.Deleted, db.Users.Single().Role);
            Assert.Null(db.Students.IgnoreQueryFilters().Single().UserId);
            Assert.Null(db.Teachers.Single().UserId);
        }
    }
}
