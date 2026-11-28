using EdTechApi.Core.DTOs;
using EdTechApi.Core.Exceptions;
using EdTechApi.Core.Constants;
using EdTechApi.API.Controllers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EdTechApi.Tests
{
    // Bulk student deletion deletes all or none: if one cannot be saved, previous ones do not remain deleted. In-memory SQLite.
    public class StudentBulkDeleteTests : SqliteTest
    {
        private readonly FailOnStudent _fail;
        private readonly int _a, _b;

        // if there is a student with FailId among changes to save, database error is simulated
        private sealed class FailOnStudent : SaveChangesInterceptor
        {
            public int? FailId;
            public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                if (eventData.Context!.ChangeTracker.Entries<Student>().Any(e => e.State == EntityState.Modified && e.Entity.Id == FailId))
                    throw new DbUpdateException("simulated failure");
                return ValueTask.FromResult(result);
            }
        }

        public StudentBulkDeleteTests() : this(new FailOnStudent()) { }

        private StudentBulkDeleteTests(FailOnStudent fail) : base(fail)
        {
            _fail = fail;
            var users = new[]
            {
                new User { Username = "a", Role = "User", FirstName = "A", Email = "a@test" },
                new User { Username = "b", Role = "User", FirstName = "B", Email = "b@test" },
            };
            Db.Users.AddRange(users);
            Db.SaveChanges();
            var a = new Student { FirstName = "A", LastName = "A", Email = "a@test", StudentNumber = "S1", UserId = users[0].Id };
            var b = new Student { FirstName = "B", LastName = "B", Email = "b@test", StudentNumber = "S2", UserId = users[1].Id };
            Db.Students.AddRange(a, b);
            Db.SaveChanges();
            (_a, _b) = (a.Id, b.Id);
        }

        private StudentsController Controller() => new(new StudentService(Db), Db)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() }
        };

        private AppDbContext Fresh() => NewContext();

        [Fact]
        public async Task A_failure_on_one_student_leaves_all_of_them_in_place()
        {
            _fail.FailId = _b;

            await Assert.ThrowsAsync<DbUpdateException>(() => Controller().DeleteMultipleStudents([_a, _b]));

            using var db = Fresh();
            Assert.Equal(0, db.Students.IgnoreQueryFilters().Count(s => s.IsDeleted));
            Assert.Equal(0, db.Users.Count(u => u.Role == UserRoles.Deleted));
        }

        [Fact]
        public async Task Bulk_delete_removes_every_selected_student_and_closes_their_accounts()
        {
            await Controller().DeleteMultipleStudents([_a, _b]);

            using var db = Fresh();
            Assert.Equal(2, db.Students.IgnoreQueryFilters().Count(s => s.IsDeleted));
            Assert.Equal(2, db.Users.Count(u => u.Role == UserRoles.Deleted));
        }

        [Fact]
        public async Task A_number_held_by_a_deleted_student_is_a_conflict_not_a_500()
        {
            await Controller().DeleteMultipleStudents([_a]);

            // ExceptionMiddleware answers ConflictException with 409 (ErrorContractTests)
            await Assert.ThrowsAsync<ConflictException>(() =>
                Controller().CreateStudent(new CreateStudentRequest { FirstName = "C", LastName = "C", Email = "c@test", StudentNumber = "S1" }));
        }
    }
}
