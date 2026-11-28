using System.Text.Json;
using EdTechApi.Business.Services;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;

namespace EdTechApi.Tests
{
    // The badge code in the UI (lib/badges.ts) reads these keys; the typed records must keep the old JSON names.
    public class ProfileStatsTests : SqliteTest
    {
        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        private static string[] Keys(object? value) =>
            JsonSerializer.SerializeToElement(value, Web).EnumerateObject().Select(p => p.Name).ToArray();

        [Fact]
        public async Task Badge_data_keeps_its_camelCase_keys()
        {
            var user = new User { Username = "ali", Email = "ali@test", Password = "x" };
            Db.Users.Add(user);
            Db.SaveChanges();
            var student = new Student { FirstName = "Ali", LastName = "Kaya", Email = "ali@test", UserId = user.Id };
            var teacher = new Teacher { FirstName = "Ali", LastName = "Kaya", Email = "ali@test", TeacherNumber = "T1", UserId = user.Id };
            Db.AddRange(student, teacher);
            Db.SaveChanges();
            var stats = new ProfileStatsService(Db, new EnrollmentService(Db));

            Assert.Equal(["completedLessons", "lessonDays", "watchedSeconds", "ratingsGiven", "courses"],
                Keys(await stats.LearningAsync(student.Id)));
            Assert.Equal(["courseId", "category", "title", "imageUrl", "percent", "startedAt", "completedAt", "level"],
                Keys(new LearningCourse(1, "Müzik", "Gitar", null, 0, null, null)));
            Assert.Equal(["joinedAt", "courses", "students", "lessons", "fields", "sales", "graduates", "ratingsReceived",
                "topRatedCourses", "contentSeconds"], Keys(await stats.TeachingAsync(teacher)));
            Assert.Equal(["threads", "joined", "friends", "likes"], Keys(await stats.SocialAsync(user.Id)));
            Assert.Null(await stats.LearningAsync(null));
            Assert.Null(await stats.TeachingAsync(null));
        }
    }
}
