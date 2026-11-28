using EdTechApi.Core.Constants;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Instructor dashboard student list and average progress; in-memory SQLite.
    public class InstructorAnalyticsTests : SqliteTest
    {
        private readonly TeacherService _teachers;
        private readonly User _teacherUser;
        private readonly Student _student;
        private readonly Course _course;

        public InstructorAnalyticsTests()
        {
            var studentUser = new User { Username = "s", Role = "User", FirstName = "S", Email = "s@test" };
            _teacherUser = new User { Username = "t", Role = UserRoles.Teacher, FirstName = "T", Email = "t@test" };
            Db.Users.AddRange(studentUser, _teacherUser);
            Db.SaveChanges();

            var teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = _teacherUser.Id };
            _student = new Student { FirstName = "Ada", LastName = "S", Email = "s@test", StudentNumber = "S1", UserId = studentUser.Id };
            Db.Teachers.Add(teacher);
            Db.Students.Add(_student);
            Db.SaveChanges();

            _course = new Course { Title = "C", MaxCapacity = 10, Category = Cat("Genel"), TeacherId = teacher.Id };
            Db.Courses.Add(_course);
            Db.SaveChanges();
            Db.Lessons.AddRange(
                new Lesson { CourseId = _course.Id, Title = "L1", Order = 1, DurationSeconds = 600 },
                new Lesson { CourseId = _course.Id, Title = "L2", Order = 2, DurationSeconds = 300 });
            Db.SaveChanges();

            _teachers = new TeacherService(Db);
        }

        [Fact]
        public async Task Courses_i_teach_lists_only_the_teachers_own_courses()
        {
            Db.Courses.Add(new Course { Title = "Someone else's", MaxCapacity = 10, Category = Cat("Genel") });
            Db.SaveChanges();

            var courses = await _teachers.GetCoursesForUserAsync(_teacherUser.Id);

            Assert.Equal([_course.Id], courses!.Select(c => c.Id));
            Assert.Null(await _teachers.GetCoursesForUserAsync(_student.UserId!.Value)); // no teacher profile
        }

        [Fact]
        public async Task The_instructor_panel_lists_each_student_with_progress()
        {
            Db.Enrollments.Add(new Enrollment { StudentId = _student.Id, CourseId = _course.Id });
            var first = Db.Lessons.OrderBy(l => l.Order).First();
            Db.LessonCompletions.Add(new LessonCompletion { StudentId = _student.Id, LessonId = first.Id });
            Db.SaveChanges();

            var row = (await _teachers.GetCourseStudentsForUserAsync(_teacherUser.Id, _course.Id))!.Single();
            Assert.Equal((1, 2, 50, true), (row.CompletedLessons, row.TotalLessons, row.Percent, row.Active));
            Assert.Null(row.CompletedAt);
            var course = (await _teachers.GetAnalyticsForUserAsync(_teacherUser.Id))!.Single();
            Assert.Equal((50, 900), (course.AverageProgress, course.DurationSeconds));

            // finished and left: still listed as a graduate at 100%
            Db.CourseCompletions.Add(new CourseCompletion { StudentId = _student.Id, CourseId = _course.Id, Title = "C", Category = "Genel" });
            Db.Enrollments.Single().IsDeleted = true;
            Db.SaveChanges();
            row = (await _teachers.GetCourseStudentsForUserAsync(_teacherUser.Id, _course.Id))!.Single();
            Assert.Equal((100, false), (row.Percent, row.Active));
            Assert.NotNull(row.CompletedAt);

            Assert.Null(await _teachers.GetCourseStudentsForUserAsync(_teacherUser.Id + 99, _course.Id));
        }
    }
}
