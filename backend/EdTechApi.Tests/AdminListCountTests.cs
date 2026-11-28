using EdTechApi.Business.Services;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;

namespace EdTechApi.Tests
{
    // The admin student and teacher lists carry the counts behind their active/inactive column, so the
    // pages no longer download every enrollment or course; deleted rows do not count.
    public class AdminListCountTests : SqliteTest
    {
        [Fact]
        public async Task Students_carry_their_current_enrollment_count()
        {
            var cat = Cat("Genel");
            var c1 = new Course { Title = "A", Category = cat, MaxCapacity = 10 };
            var c2 = new Course { Title = "B", Category = cat, MaxCapacity = 10 };
            var busy = new Student { FirstName = "B", LastName = "B", Email = "b@test", StudentNumber = "1" };
            var idle = new Student { FirstName = "I", LastName = "I", Email = "i@test", StudentNumber = "2" };
            Db.AddRange(c1, c2, busy, idle);
            Db.SaveChanges();
            Db.Enrollments.AddRange(
                new Enrollment { StudentId = busy.Id, CourseId = c1.Id },
                new Enrollment { StudentId = busy.Id, CourseId = c2.Id },
                new Enrollment { StudentId = idle.Id, CourseId = c1.Id, IsDeleted = true });
            Db.SaveChanges();

            var rows = (await new StudentService(Db).GetAllStudentsAsync(new PageRequest(1, 20))).Items.ToDictionary(s => s.Id, s => s.EnrollmentCount);

            Assert.Equal(2, rows[busy.Id]);
            Assert.Equal(0, rows[idle.Id]);
        }

        [Fact]
        public async Task Teachers_carry_their_course_count()
        {
            var cat = Cat("Genel");
            var busy = new Teacher { FirstName = "B", LastName = "B", Email = "b@test", TeacherNumber = "T1", Categories = [cat] };
            var idle = new Teacher { FirstName = "I", LastName = "I", Email = "i@test", TeacherNumber = "T2", Categories = [cat] };
            Db.AddRange(busy, idle);
            Db.SaveChanges();
            Db.Courses.AddRange(
                new Course { Title = "A", Category = cat, MaxCapacity = 10, TeacherId = busy.Id },
                new Course { Title = "B", Category = cat, MaxCapacity = 10, TeacherId = idle.Id, IsDeleted = true });
            Db.SaveChanges();

            var rows = (await new TeacherService(Db).GetAllTeachersAsync()).Items.ToDictionary(t => t.Id, t => t.CourseCount);

            Assert.Equal(1, rows[busy.Id]);
            Assert.Equal(0, rows[idle.Id]);
        }
    }
}
