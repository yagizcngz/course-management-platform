using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using EdTechApi.Business.Services;
using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EdTechApi.Tests
{
    // A double click sends two requests; the second one's insert hits the unique index. The interceptor lets the
    // "other" request save its row after this one checked for it but before this one saves.
    public class ParallelRequestTests : SqliteTest
    {
        private readonly OtherRequestFirst _race;
        private readonly int _userId, _studentId, _courseId, _lessonId;

        private sealed class OtherRequestFirst : SaveChangesInterceptor
        {
            public Func<Task>? Next;
            public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
                InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                var run = Next;
                Next = null;
                if (run != null) await run();
                return result;
            }
        }

        public ParallelRequestTests() : this(new OtherRequestFirst()) { }

        private ParallelRequestTests(OtherRequestFirst race) : base(race)
        {
            _race = race;
            var user = new User { Username = "s", Role = "User", FirstName = "S", Email = "s@test" };
            Db.Users.Add(user);
            Db.SaveChanges();
            var student = new Student { FirstName = "S", LastName = "S", Email = "s@test", StudentNumber = "S1", UserId = user.Id };
            var course = new Course { Title = "C", Price = 0m, MaxCapacity = 10, Category = Cat("Genel") };
            Db.AddRange(student, course);
            Db.SaveChanges();
            var lessons = new[]
            {
                new Lesson { CourseId = course.Id, Title = "L1", Order = 1, DurationSeconds = 60 },
                new Lesson { CourseId = course.Id, Title = "L2", Order = 2, DurationSeconds = 60 }
            };
            Db.Lessons.AddRange(lessons);
            Db.Enrollments.Add(new Enrollment { StudentId = student.Id, CourseId = course.Id });
            Db.SaveChanges();
            (_userId, _studentId, _courseId, _lessonId) = (user.Id, student.Id, course.Id, lessons[0].Id);
        }

        private Task OtherRequestSaves(object row) => Task.Run(async () =>
        {
            await using var other = NewContext();
            other.Add(row);
            await other.SaveChangesAsync();
        });

        [Fact]
        public async Task Completing_a_lesson_twice_at_once_counts_it_once()
        {
            _race.Next = () => OtherRequestSaves(new LessonCompletion { StudentId = _studentId, LessonId = _lessonId });

            var progress = await new EnrollmentService(Db).CompleteLessonAsync(_studentId, _courseId, _lessonId);

            Assert.Equal(1, progress.Done);
            Assert.Equal(1, await Db.LessonCompletions.CountAsync());
        }

        [Fact]
        public async Task Rating_twice_at_once_keeps_one_row_with_the_latest_stars()
        {
            _race.Next = () => OtherRequestSaves(new CourseRating { StudentId = _studentId, CourseId = _courseId, Stars = 2 });

            var summary = await new CourseService(Db).RateAsync(_studentId, _courseId, 5);

            Assert.Equal(5, summary.Mine);
            Assert.Equal(1, await Db.CourseRatings.CountAsync());
        }

        [Fact]
        public async Task Friend_requests_sent_both_ways_at_once_become_one_friendship()
        {
            var other = new User { Username = "o", Role = "User", FirstName = "O", Email = "o@test" };
            Db.Users.Add(other);
            Db.SaveChanges();
            // the other user's request to us is saved between our duplicate check and our insert
            _race.Next = () => OtherRequestSaves(new Friendship { RequesterId = other.Id, AddresseeId = _userId });
            var me = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(JwtRegisteredClaimNames.Sub, _userId.ToString()) }, "test"));

            await new FriendsController(Db) { ControllerContext = new() { HttpContext = new DefaultHttpContext { User = me } } }.Send(other.Id);

            Assert.Equal("Accepted", Assert.Single(Db.Friendships.AsNoTracking()).Status);
        }

        [Fact]
        public async Task Buying_a_course_twice_at_once_is_a_conflict_and_charges_nothing()
        {
            var course = new Course { Title = "Paid", Price = 40m, MaxCapacity = 10, Category = Cat("Genel") };
            Db.Courses.Add(course);
            Db.Users.Single(u => u.Id == _userId).Balance = 100m;
            Db.SaveChanges();
            // the purchase runs in a transaction on the shared connection, so the winner's row goes in through it
            _race.Next = () => Db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO Enrollments (StudentId, CourseId, Grade, EnrollmentDate, Status, IsDeleted) VALUES ({_studentId}, {course.Id}, 0, {DateTime.UtcNow}, {EnrollmentStatus.InProgress}, 0)");

            await Assert.ThrowsAsync<ConflictException>(() => Wallet().PurchaseCourseAsync(Db.Users.Single(u => u.Id == _userId), course.Id));
            Assert.Equal(100m, Balance());
        }

        private WalletService Wallet() => new(Db, new EnrollmentService(Db));
        private decimal Balance() => Db.Users.AsNoTracking().Single(u => u.Id == _userId).Balance;

        // The duplicate-key path of a top-up can't be raced here: its transaction would swallow the other request's
        // writes on the shared SQLite connection. WalletServiceTests covers the sequential repeat.
        [Fact]
        public async Task Any_other_save_error_is_not_reported_as_a_top_up()
        {
            _race.Next = () => throw new DbUpdateException("disk full");

            await Assert.ThrowsAsync<DbUpdateException>(() => Wallet().TopUpAsync(_userId, 50, "key-2"));
            Assert.Equal(0, Balance());
        }
    }
}
