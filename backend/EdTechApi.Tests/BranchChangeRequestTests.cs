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
            _teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = user.Id };
            Db.Teachers.Add(_teacher);
            Db.SaveChanges();
            Db.Courses.Add(new Course { Title = "C", MaxCapacity = 10, Category = Cat("Genel"), TeacherId = _teacher.Id });
            Db.SaveChanges();

            _teachers = new TeacherService(Db);
        }

        [Fact]
        public async Task A_branch_change_waits_for_an_admin()
        {
            var request = await _teachers.RequestBranchChangeAsync(_teacher.Id, Ids("Genel, Yazılım"));
            Assert.Equal(("Genel, Yazılım", "Pending"), (request.RequestedBranch, request.Status));
            Assert.Equal("Genel", BranchOf(_teacher.Id));

            // a second request replaces the pending one
            var second = await _teachers.RequestBranchChangeAsync(_teacher.Id, Ids("Genel, Müzik"));
            Assert.Equal(["Cancelled", "Pending"], Db.BranchChangeRequests.OrderBy(r => r.Id).Select(r => r.Status).ToArray());

            await _teachers.ReviewBranchRequestAsync(second.Id, approve: true);
            Assert.Equal("Genel, Müzik", BranchOf(_teacher.Id));
            await Assert.ThrowsAsync<ConflictException>(() => _teachers.ReviewBranchRequestAsync(second.Id, approve: false));
        }

        [Fact]
        public async Task A_branch_with_courses_cannot_be_dropped_and_unknown_branches_are_refused()
        {
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, Ids("Yazılım")));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, [.. Ids("Genel"), 9999]));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, []));
            await Assert.ThrowsAsync<DomainException>(() => _teachers.RequestBranchChangeAsync(_teacher.Id, Ids("Genel")));

            var request = await _teachers.RequestBranchChangeAsync(_teacher.Id, Ids("Genel, Müzik"));
            await _teachers.ReviewBranchRequestAsync(request.Id, approve: false);
            Assert.Equal("Genel", BranchOf(_teacher.Id));
            Assert.Equal("Rejected", (await _teachers.GetLatestBranchRequestAsync(_teacher.Id))!.Status);
        }

        [Fact]
        public async Task A_request_holds_category_ids_so_renames_show_and_deleted_categories_are_refused()
        {
            var request = await _teachers.RequestBranchChangeAsync(_teacher.Id, Ids("Genel, Müzik"));
            var music = Db.Categories.Single(c => c.Name == "Müzik");
            await new CategoryService(Db).UpdateAsync(music.Id, new EdTechApi.Core.DTOs.CategoryRequest { Name = "Sanat" });
            var view = (await _teachers.GetLatestBranchRequestAsync(_teacher.Id))!;
            Assert.Equal(("Genel", "Genel, Sanat"), (view.CurrentBranch, view.RequestedBranch));

            // nothing uses the category yet (the request is pending), so the admin may delete it; approval then refuses
            await new CategoryService(Db).DeleteAsync(music.Id);
            await Assert.ThrowsAsync<DomainException>(() => _teachers.ReviewBranchRequestAsync(request.Id, approve: true));
            Assert.Equal("Genel", BranchOf(_teacher.Id));
        }
    }
}
