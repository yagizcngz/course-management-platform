using EdTechApi.Core.Exceptions;
using EdTechApi.Core.Constants;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Course rating: only enrolled or completed students give 1-5 stars; in-memory SQLite.
    public class CourseRatingTests : SqliteTest
    {
        private readonly CourseService _courses;
        private readonly Student _student;
        private readonly Course _course;

        public CourseRatingTests()
        {
            var studentUser = new User { Username = "s", Role = "User", FirstName = "S", Email = "s@test" };
            var teacherUser = new User { Username = "t", Role = UserRoles.Teacher, FirstName = "T", Email = "t@test" };
            Db.Users.AddRange(studentUser, teacherUser);
            Db.SaveChanges();

            var teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = teacherUser.Id };
            _student = new Student { FirstName = "Ada", LastName = "S", Email = "s@test", StudentNumber = "S1", UserId = studentUser.Id };
            Db.Teachers.Add(teacher);
            Db.Students.Add(_student);
            Db.SaveChanges();

            _course = new Course { Title = "C", Price = 0m, MaxCapacity = 10, Category = Cat("Genel"), TeacherId = teacher.Id };
            Db.Courses.Add(_course);
            Db.SaveChanges();
            Db.Lessons.AddRange(
                new Lesson { CourseId = _course.Id, Title = "L1", Order = 1, DurationSeconds = 600 },
                new Lesson { CourseId = _course.Id, Title = "L2", Order = 2, DurationSeconds = 300 });
            Db.SaveChanges();

            _courses = new CourseService(Db);
        }

        [Fact]
        public async Task Only_an_owner_rates_and_a_new_rating_replaces_the_old_one()
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => _courses.RateAsync(_student.Id, _course.Id, 5));
            Assert.False((await _courses.GetRatingAsync(_course.Id, _student.Id)).CanRate);

            Db.Enrollments.Add(new Enrollment { StudentId = _student.Id, CourseId = _course.Id });
            Db.SaveChanges();
            await Assert.ThrowsAsync<DomainException>(() => _courses.RateAsync(_student.Id, _course.Id, 6));
            await _courses.RateAsync(_student.Id, _course.Id, 4);
            var summary = await _courses.RateAsync(_student.Id, _course.Id, 2);
            Assert.Equal((2.0, 1, (int?)2, true), (summary.Average, summary.Count, summary.Mine, summary.CanRate));

            var stats = (await _courses.GetCourseStatsAsync()).Single(s => s.CourseId == _course.Id);
            Assert.Equal((2.0, 1, 2, 900, 1), (stats.RatingAverage, stats.RatingCount, stats.Lessons, stats.DurationSeconds, stats.Students));

            summary = await _courses.RemoveRatingAsync(_student.Id, _course.Id);
            Assert.Equal((0.0, 0, (int?)null), (summary.Average, summary.Count, summary.Mine));
        }

        [Fact]
        public async Task A_finished_course_can_be_rated_after_leaving_it()
        {
            Db.CourseCompletions.Add(new CourseCompletion { StudentId = _student.Id, CourseId = _course.Id, Title = "C", Category = "Genel" });
            Db.SaveChanges();
            var summary = await _courses.RateAsync(_student.Id, _course.Id, 5);
            Assert.Equal((5.0, 1), (summary.Average, summary.Count));
        }
    }
}
