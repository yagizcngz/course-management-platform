using EdTechApi.Business.Services;
using EdTechApi.Business.ValidationRules;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Course create/edit goes through CourseRequest: the category comes from the list in its canonical casing, the
    // teacher must teach it, and only form fields change. Delete is soft; the list filters by search and category.
    public class CourseServiceTests : SqliteTest
    {
        private readonly CourseService _courses;
        private readonly Teacher _ali, _ece;

        public CourseServiceTests()
        {
            Db.Categories.AddRange(new Category { Name = "Yazılım" }, new Category { Name = "Müzik" });
            _ali = new Teacher { FirstName = "Ali", LastName = "Kaya", Email = "ali@test", TeacherNumber = "T1", Categories = Cats("Yazılım") };
            _ece = new Teacher { FirstName = "Ece", LastName = "Er", Email = "ece@test", TeacherNumber = "T2", Categories = Cats("Müzik, Yazılım") };
            Db.Teachers.AddRange(_ali, _ece);
            Db.SaveChanges();
            _courses = new CourseService(Db);
        }

        private CourseRequest Request(string category = "Yazılım", int? teacherId = null) => new()
        {
            Title = "C# Temelleri",
            Description = "Sıfırdan",
            CategoryId = Db.Categories.SingleOrDefault(c => c.Name == category)?.Id ?? 9999,
            SubCategory = "Mobil Uygulama Geliştirme",
            Level = "",
            Topic = "  .NET  ",
            Price = 100,
            MaxCapacity = 20,
            TeacherId = teacherId ?? _ali.Id
        };

        [Fact]
        public async Task Creating_normalises_the_form_and_names_the_teacher()
        {
            var course = await _courses.AddCourseAsync(Request());

            var row = await new CourseService(NewContext()).GetCourseByIdAsync(course.Id);
            Assert.Equal(("Yazılım", "Mobil Uygulama Geliştirme", null, ".NET", "Ali Kaya"),
                (row!.Category, row.SubCategory, row.Level, row.Topic, row.TeacherName));
        }

        [Fact]
        public async Task An_unknown_category_or_a_teacher_outside_it_is_refused()
        {
            await Assert.ThrowsAsync<DomainException>(() => _courses.AddCourseAsync(Request("Astroloji")));
            await Assert.ThrowsAsync<DomainException>(() => _courses.AddCourseAsync(Request("Müzik", _ali.Id)));
            await Assert.ThrowsAsync<DomainException>(() => _courses.AddCourseAsync(Request(teacherId: 9999)));
            Assert.Empty(NewContext().Courses);
        }

        [Fact]
        public async Task Updating_changes_the_form_fields_and_follows_the_new_teacher()
        {
            var course = await _courses.AddCourseAsync(Request());
            var edit = Request("Müzik", _ece.Id);
            edit.Title = "Gitar";
            edit.Price = 0;

            Assert.True(await _courses.UpdateCourseAsync(course.Id, edit));

            var row = (await new CourseService(NewContext()).GetAllCoursesAsync()).Items.Single();
            Assert.Equal(("Gitar", "Müzik", null, 0m, "Ece Er"), (row.Title, row.Category, row.SubCategory, row.Price, row.TeacherName));
            Assert.False(await _courses.UpdateCourseAsync(9999, edit));
        }

        [Fact]
        public async Task Deleting_hides_the_course_but_keeps_the_row()
        {
            var course = await _courses.AddCourseAsync(Request());

            await _courses.DeleteCourseAsync(course.Id);

            Assert.Empty((await _courses.GetAllCoursesAsync()).Items);
            var deleted = Assert.Single(await _courses.GetDeletedCoursesAsync());
            Assert.NotNull(deleted.DeletedAt);
            Assert.True(NewContext().Courses.IgnoreQueryFilters().Single().IsDeleted);
        }

        [Fact]
        public async Task The_list_filters_by_search_and_category()
        {
            await _courses.AddCourseAsync(Request());
            var music = Request("Müzik", _ece.Id);
            music.Title = "Gitar";
            await _courses.AddCourseAsync(music);

            Assert.Equal(2, (await _courses.GetAllCoursesAsync()).Items.Count);
            Assert.Equal("Gitar", Assert.Single((await _courses.GetAllCoursesAsync(search: "Gitar")).Items).Title);
            Assert.Equal("C# Temelleri", Assert.Single((await _courses.GetAllCoursesAsync(category: "yazılım")).Items).Title);
        }

        [Fact]
        public async Task Reads_return_the_course_without_its_teacher_or_enrollment_graph()
        {
            var id = (await _courses.AddCourseAsync(Request())).Id;

            var json = System.Text.Json.JsonSerializer.SerializeToElement(await _courses.GetCourseByIdAsync(id),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

            var keys = json.EnumerateObject().Select(p => p.Name).ToArray();
            Assert.Contains("teacherId", keys);
            Assert.Equal("Ali Kaya", json.GetProperty("teacherName").GetString());
            Assert.DoesNotContain("instructor", keys);
            Assert.DoesNotContain("teacher", keys);
            Assert.DoesNotContain("enrollments", keys);
            Assert.DoesNotContain("isDeleted", keys);
            Assert.Null(await _courses.GetCourseByIdAsync(9999));
        }

        [Fact]
        public void The_validator_checks_the_form_fields()
        {
            var bad = new CourseValidator().Validate(new CourseRequest
            {
                Title = "", CategoryId = 0, Level = "Expert", Topic = new string('x', 61), MaxCapacity = 0, Price = -1,
                ImageUrl = "javascript:alert(1)"
            });
            Assert.Equal(["Title", "ImageUrl", "MaxCapacity", "Price", "CategoryId", "Level", "Topic"],
                bad.Errors.Select(e => e.PropertyName).ToArray());
        }

        // the count came straight from the query string: -1 returned every course, 1000 as many as asked
        [Theory]
        [InlineData(-1, 0)]
        [InlineData(1000, CourseService.MaxShortListCount)]
        public async Task Popular_and_recommended_lists_stay_short(int count, int expected)
        {
            for (var i = 0; i < CourseService.MaxShortListCount + 2; i++)
                Db.Courses.Add(new Course { Title = $"C{i}", MaxCapacity = 10, Category = Cat("Yazılım") });
            Db.SaveChanges();

            Assert.Equal(expected, (await _courses.GetPopularCoursesAsync(count)).Count());
            Assert.Equal(expected, (await _courses.GetRecommendedCoursesAsync(studentId: 0, count)).Count());
        }
    }
}
