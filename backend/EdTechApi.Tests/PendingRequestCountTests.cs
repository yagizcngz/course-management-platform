using EdTechApi.Core.Constants;
using System.Reflection;
using EdTechApi.API.Controllers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // The admin's pending-request badge counts the pending rows the Requests page shows; in-memory SQLite.
    public class PendingRequestCountTests : SqliteTest
    {
        [Fact]
        public async Task Counts_only_what_still_waits_for_an_admin()
        {
            var user = new User { Username = "t", Role = UserRoles.Teacher, FirstName = "T", Email = "t@test" };
            Db.Users.Add(user);
            Db.SaveChanges();
            var teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = user.Id };
            Db.Teachers.Add(teacher);
            Db.SaveChanges();
            var live = new Course { Title = "A", MaxCapacity = 10, Category = Cat("Genel"), TeacherId = teacher.Id };
            var gone = new Course { Title = "B", MaxCapacity = 10, Category = Cat("Genel"), TeacherId = teacher.Id, IsDeleted = true };
            Db.Courses.AddRange(live, gone);
            Db.SaveChanges();

            Db.TeachingRequests.AddRange(
                new TeachingRequest { CourseId = live.Id, TeacherId = teacher.Id },
                new TeachingRequest { CourseId = live.Id, TeacherId = teacher.Id, Status = "Accepted" },
                new TeachingRequest { CourseId = live.Id, TeacherId = teacher.Id, IsDeletedByAdmin = true },
                // the Requests page hides requests for deleted courses, so the badge does too
                new TeachingRequest { CourseId = gone.Id, TeacherId = teacher.Id });
            Db.TeacherApplications.AddRange(
                new TeacherApplication { UserId = user.Id, CategoryIds = Ids("Genel") },
                new TeacherApplication { UserId = user.Id, CategoryIds = Ids("Genel"), Status = "Rejected" });
            Db.BranchChangeRequests.Add(new BranchChangeRequest { TeacherId = teacher.Id, RequestedCategoryIds = Ids("Genel, Müzik") });
            Db.SupportRequests.AddRange(
                new SupportRequest { Name = "G", Email = "g@test", Message = "?" },
                new SupportRequest { Name = "G", Email = "g@test", Message = "?", IsResolved = true },
                new SupportRequest { Name = "G", Email = "g@test", Message = "?", IsDeletedByAdmin = true });
            Db.SaveChanges();

            var result = Assert.IsType<OkObjectResult>(await new DashboardController(Db, new ReportService(Db)).GetPendingRequests());
            var counts = result.Value!.GetType().GetProperties().ToDictionary(p => p.Name, p => (int)p.GetValue(result.Value)!);
            Assert.Equal(
                new Dictionary<string, int> { ["teaching"] = 1, ["applications"] = 1, ["branches"] = 1, ["support"] = 1, ["total"] = 4 },
                counts);
        }

        [Fact]
        public void Only_admins_read_the_counts()
        {
            var m = typeof(DashboardController).GetMethod(nameof(DashboardController.GetPendingRequests))!;
            Assert.Null(m.GetCustomAttribute<AllowAnonymousAttribute>());
            Assert.Equal(EdTechApi.API.Helpers.RoleNames.Admins, m.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }
    }
}
