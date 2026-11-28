using EdTechApi.Business.Services;
using EdTechApi.Core.Exceptions;
using EdTechApi.Core.DTOs;
using EdTechApi.API.Controllers;
using EdTechApi.API.Helpers;
using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EdTechApi.Tests
{
    // Courses, branches and applications reference a category by id: a rename shows everywhere, a delete must not orphan them.
    public class CategoryTests : SqliteTest
    {
        private readonly Category _math, _empty;

        public CategoryTests()
        {
            _math = new Category { Name = "Matematik" };
            _empty = new Category { Name = "Boş" };
            var user = new User { Username = "u", Role = "User", Email = "u@test" };
            Db.AddRange(_math, _empty, new Category { Name = "Fizik" }, user);
            Db.SaveChanges();
            Db.Teachers.AddRange(
                new Teacher { FirstName = "A", LastName = "A", Email = "a@test", TeacherNumber = "T1", Categories = Cats("Matematik, Fizik") },
                new Teacher { FirstName = "B", LastName = "B", Email = "b@test", TeacherNumber = "T2", Categories = Cats("Matematik Tarihi") });
            Db.Courses.AddRange(
                new Course { Title = "Live", Category = Cat("Matematik"), MaxCapacity = 5 },
                new Course { Title = "Deleted", Category = Cat("Matematik"), MaxCapacity = 5, IsDeleted = true });
            Db.TeacherApplications.Add(new TeacherApplication { UserId = user.Id, CategoryIds = Ids("Matematik"), AboutMe = "x" });
            Db.SaveChanges();
        }

        private CategoriesController Categories() => new(new CategoryService(Db), Db);

        [Fact]
        public async Task Renaming_shows_on_courses_branches_and_applications()
        {
            Assert.IsType<OkObjectResult>(await Categories().UpdateCategory(_math.Id, new CategoryRequest { Name = "Sayısal" }));

            var db = NewContext();
            Assert.Equal("Sayısal", Assert.Single((await new CourseService(db).GetAllCoursesAsync()).Items).Category);
            Assert.Equal(new[] { "Fizik, Sayısal", "Matematik Tarihi" },
                (await new TeacherService(db).GetAllTeachersAsync()).Items.Select(t => t.Branch).OrderBy(b => b).ToArray());
            Assert.Equal("Sayısal", Assert.Single((await new TeacherApplicationService(db).GetAllAsync(new PageRequest(1, 20))).Items).Branch);
        }

        [Fact]
        public async Task A_category_in_use_cannot_be_deleted()
        {
            var refused = await Assert.ThrowsAsync<DomainException>(() => Categories().DeleteCategory(_math.Id));
            // the deleted course counts: it keeps the category until the cleanup removes it
            Assert.Contains("2 kurs, 1 eğitmen", refused.Message);
            Assert.True(Db.Categories.Any(c => c.Id == _math.Id));

            Assert.IsType<OkObjectResult>(await Categories().DeleteCategory(_empty.Id));
        }

        [Fact]
        public async Task A_restart_does_not_bring_back_a_renamed_default()
        {
            var config = new ConfigurationBuilder().Build();
            Assert.IsType<OkObjectResult>(await Categories().UpdateCategory(_math.Id, new CategoryRequest { Name = "Sayısal" }));

            DataSeeder.Run(Db, config, isDevelopment: false);

            Assert.False(Db.Categories.Any(c => c.Name == "Matematik"));
        }

        [Fact]
        public void A_new_default_from_a_later_version_is_added_once()
        {
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
            db.Database.EnsureCreated();
            var config = new ConfigurationBuilder().Build();

            DataSeeder.Run(db, config, isDevelopment: false);
            Assert.Equal(BranchOptions.All.Length, db.Categories.Count());

            // pretend "Spor" arrived in a later version: it was never offered and does not exist yet
            db.Categories.Remove(db.Categories.Single(c => c.Name == "Spor"));
            var marker = db.SystemSettings.Single(s => s.SettingKey == CatalogSeed.OfferedDefaultsKey);
            marker.SettingValue = string.Join('\n', BranchOptions.All.Where(n => n != "Spor"));
            db.SaveChanges();

            DataSeeder.Run(db, config, isDevelopment: false);
            Assert.True(db.Categories.Any(c => c.Name == "Spor"));

            // the admin deletes it: it stays deleted
            db.Categories.Remove(db.Categories.Single(c => c.Name == "Spor"));
            db.SaveChanges();
            DataSeeder.Run(db, config, isDevelopment: false);
            Assert.False(db.Categories.Any(c => c.Name == "Spor"));
            Assert.Equal(BranchOptions.All.Length - 1, db.Categories.Count());
        }

        [Fact]
        public async Task Names_are_trimmed_and_compared_trimmed()
        {
            await Assert.ThrowsAsync<DomainException>(() => Categories().CreateCategory(new CategoryRequest { Name = " fizik " }));
            await Assert.ThrowsAsync<DomainException>(() => Categories().UpdateCategory(_empty.Id, new CategoryRequest { Name = " Fizik " }));

            var created = Assert.IsType<CreatedAtActionResult>(await Categories().CreateCategory(new CategoryRequest { Name = "  Kimya  " }));
            Assert.Equal("Kimya", ((CategoryDto)created.Value!).Name);
        }
    }
}
