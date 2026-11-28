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
    // List endpoints page with ?page=&pageSize=: the body stays an array, X-Total-Count carries the full count,
    // and without the parameters the whole list comes back as before.
    public class PagingTests : SqliteTest
    {
        [Theory]
        [InlineData(null, null, null, null)]
        [InlineData(2, null, 2, PageRequest.DefaultPageSize)]
        [InlineData(0, 500, 1, PageRequest.MaxPageSize)]
        [InlineData(null, 0, 1, 1)]
        public void Page_parameters_are_optional_and_clamped(int? page, int? size, int? expectedPage, int? expectedSize)
        {
            var p = PageRequest.From(page, size);
            Assert.Equal(expectedPage, p?.Page);
            Assert.Equal(expectedSize, p?.PageSize);
        }

        private static T WithContext<T>(T controller) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
            return controller;
        }

        private static (List<T> Rows, string Total) Read<T>(ControllerBase controller, IActionResult result) =>
            (Assert.IsAssignableFrom<IEnumerable<T>>(Assert.IsType<OkObjectResult>(result).Value).ToList(),
             controller.Response.Headers[PagedResult.TotalCountHeader].ToString());

        [Fact]
        public async Task Course_pages_split_the_list_without_overlap()
        {
            var cat = Cat("Genel");
            for (var i = 1; i <= 5; i++) Db.Courses.Add(new Course { Title = $"C{i}", Category = cat, MaxCapacity = 10 });
            Db.SaveChanges();
            var controller = WithContext(new CoursesController(new CourseService(Db), Db));

            var (first, total) = Read<CourseDto>(controller, await controller.GetAll(null, null, null, 1, 2));
            var (second, _) = Read<CourseDto>(controller, await controller.GetAll(null, null, null, 2, 2));
            var (last, _) = Read<CourseDto>(controller, await controller.GetAll(null, null, null, 3, 2));
            var (all, allTotal) = Read<CourseDto>(controller, await controller.GetAll(null, null, null, null, null));

            Assert.Equal("5", total);
            Assert.Equal((2, 2, 1), (first.Count, second.Count, last.Count));
            Assert.Equal(all.Select(c => c.Id), first.Concat(second).Concat(last).Select(c => c.Id));
            Assert.Equal((5, "5"), (all.Count, allTotal));
        }

        [Fact]
        public async Task Support_requests_page_newest_first()
        {
            var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            for (var i = 1; i <= 3; i++)
                Db.SupportRequests.Add(new SupportRequest { Name = $"R{i}", Email = "r@test", Message = "m", CreatedAt = t0.AddDays(i) });
            Db.SupportRequests.Add(new SupportRequest { Name = "gone", Email = "r@test", Message = "m", CreatedAt = t0.AddDays(9), IsDeletedByAdmin = true });
            Db.SaveChanges();
            var controller = WithContext(new SupportRequestsController(Db, null!, NullLogger<SupportRequestsController>.Instance));

            var (rows, total) = Read<object>(controller, await controller.GetAllRequests(null, null, 1, 2));

            Assert.Equal("3", total);
            Assert.Equal(["R3", "R2"], rows.Select(r => (string)r.GetType().GetProperty("Name")!.GetValue(r)!));
        }

        [Fact]
        public async Task Students_and_applications_report_their_totals()
        {
            for (var i = 1; i <= 3; i++)
                Db.Students.Add(new Student { FirstName = $"S{i}", LastName = "L", Email = $"s{i}@test", StudentNumber = $"N{i}" });
            Db.SaveChanges();

            var page = await new StudentService(Db).GetAllStudentsAsync(new PageRequest(2, 2));
            var apps = await new TeacherApplicationService(Db).GetAllAsync(new PageRequest(1, 5));
            var teachers = await new TeacherService(Db).GetAllTeachersAsync(new PageRequest(1, 5));

            Assert.Equal((3, "S3"), (page.Total, Assert.Single(page.Items).FirstName));
            Assert.Equal((0, 0), (apps.Total, teachers.Total));
        }
    }
}
