using EdTechApi.Core.Exceptions;
using EdTechApi.Core.Constants;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Teacher branch changes only with admin approval; in-memory SQLite.
    public class BranchChangeRequestTests : SqliteTest
    {
        private readonly TeacherService _teachers;
        private readonly Teacher _teacher;

        public BranchChangeRequestTests()
        {
            Db.Categories.AddRange(new Category { Name = "Genel" }, new Category { Name = "Yazılım" }, new Category { Name = "Müzik" });
            var user = new User { Username = "t", Role = UserRoles.Teacher, FirstName = "T", Email = "t@test" };
            Db.Users.Add(user);
            Db.SaveChanges();
            _teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Branch = "Genel", UserId = user.Id };
            Db.Teachers.Add(_teacher);
            Db.SaveChanges();
            Db.Courses.Add(new Course { Title = "C", MaxCapacity = 10, Category = "Genel", TeacherId = _teacher.Id });
            Db.SaveChanges();

            _teachers = new TeacherService(Db);
        }

        [Fact]
        public async Task A_branch_change_waits_for_an_admin()
        {
            var request = await _teachers.RequestBranchChangeAsync(_teacher.Id, "genel, yazılım");
            Assert.Equal(("Genel, Yazılım", "Pending"), (request.RequestedBranch, request.Status));
            Assert.Equal("Genel", Db.Teachers.AsNoTracking().Single().Branch);

            // a second request replaces the pending one
            var second = await _teachers.RequestBranchChangeAsync(_teacher.Id, "Genel, Müzik");
            Assert.Equal(["Cancelled", "Pending"], Db.BranchChangeRequests.OrderBy(r => r.Id).Select(r => r.Status).ToArray());

            await _teachers.ReviewBranchRequestAsync(second.Id, approve: true);
            Assert.Equal("Genel, Müzik", Db.Teachers.AsNoTracking().Single().Branch);
            await Assert.ThrowsAsync<ConflictException>(() => _teachers.ReviewBranchRequestAsync(second.Id, approve: false));
        }

        [Fact]
        public async Task A_branch_with_courses_cannot_be_dropped_and_unknown_branches_are_refused()
        {
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, "Yazılım"));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, "Genel, Astroloji"));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, " "));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, "genel"));

            var request = await _teachers.RequestBranchChangeAsync(_teacher.Id, "Genel, Müzik");
            await _teachers.ReviewBranchRequestAsync(request.Id, approve: false);
            Assert.Equal("Genel", Db.Teachers.AsNoTracking().Single().Branch);
            Assert.Equal("Rejected", (await _teachers.GetLatestBranchRequestAsync(_teacher.Id))!.Status);
        }
    }
}
