using EdTechApi.Core.Exceptions;
using EdTechApi.Business.Services;
using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // In-memory SQLite for real relational behavior (ExecuteUpdate, transaction, filtered unique index).
    public class WalletServiceTests : SqliteTest
    {
        private readonly WalletService _wallet;
        private readonly User _studentUser;
        private readonly User _teacherUser;
        private readonly Course _course;

        public WalletServiceTests()
        {
            _studentUser = new User { Username = "s", Role = "User", FirstName = "S", Email = "s@test" };
            _teacherUser = new User { Username = "t", Role = UserRoles.Teacher, FirstName = "T", Email = "t@test" };
            Db.Users.AddRange(_studentUser, _teacherUser);
            Db.SaveChanges();

            var teacher = new Teacher { FirstName = "T", LastName = "T", Email = "t@test", TeacherNumber = "T1", Categories = Cats("Genel"), UserId = _teacherUser.Id };
            Db.Teachers.Add(teacher);
            Db.Students.Add(new Student { FirstName = "S", LastName = "S", Email = "s@test", StudentNumber = "S1", UserId = _studentUser.Id });
            Db.SaveChanges();

            _course = new Course { Title = "C", Price = 100m, MaxCapacity = 10, Category = Cat("Genel"), TeacherId = teacher.Id };
            Db.Courses.Add(_course);
            Db.SaveChanges();

            _wallet = new WalletService(Db, new EnrollmentService(Db));
        }

        private decimal BalanceOf(User u) => Db.Users.AsNoTracking().Single(x => x.Id == u.Id).Balance;
        private bool IsEnrolled() => Db.Enrollments.Any(e => e.CourseId == _course.Id);

        [Fact]
        public async Task The_admin_summary_counts_sales_net_of_refunds()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 200m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);

            var sold = await _wallet.GetSummaryAsync();
            // balances: the buyer keeps 100, the teacher got the 70% share
            Assert.Equal((1, 0, 100m, 70m, 30m, 170m), (sold.Sales, sold.Refunds, sold.GrossRevenue, sold.TeacherEarnings,
                sold.PlatformRevenue, sold.TotalBalances));
            Assert.Equal(new CourseSales(_course.Id, "C", 100m, 1), Assert.Single(sold.TopCourses));
            var month = Assert.Single(sold.Monthly);
            Assert.Equal((100m, 1, 0), (month.Revenue, month.Sales, month.Refunds));

            await _wallet.RefundCourseAsync(_studentUser, _course.Id);

            var refunded = await _wallet.GetSummaryAsync();
            Assert.Equal((1, 1, 0m, 0m, 0m), (refunded.Sales, refunded.Refunds, refunded.GrossRevenue, refunded.TeacherEarnings,
                refunded.PlatformRevenue));
            Assert.Empty(refunded.TopCourses);
        }

        [Fact]
        public async Task A_purchase_cannot_be_refunded_twice_even_concurrently()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 200m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            var purchase = Db.WalletTransactions.Single(t => t.Type == "Purchase");
            await _wallet.RefundCourseAsync(_studentUser, _course.Id);

            // a racing request that slipped past the service checks writes the same refund row
            Db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = _studentUser.Id, Amount = 100m, Type = "Refund", CourseId = _course.Id, RelatedTransactionId = purchase.Id
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => Db.SaveChangesAsync());
        }

        [Fact]
        public async Task Deleting_a_buyer_keeps_the_sales_history_and_frees_the_username()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 200m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            var student = Db.Students.Single(s => s.UserId == _studentUser.Id);

            await new StudentService(Db).DeleteStudentsAsync(student.Id);

            Assert.Equal(3, Db.WalletTransactions.Count()); // top-up, purchase, teacher earning
            Assert.False(Db.Users.Any(u => u.Username == "s" || u.Email == "s@test"));
            Assert.Equal(UserRoles.Deleted, Db.Users.Single(u => u.Id == _studentUser.Id).Role);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        [InlineData(10_000.01)]
        [InlineData(1.234)]
        public async Task TopUp_rejects_invalid_amounts(decimal amount)
        {
            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.TopUpAsync(_studentUser.Id, amount));
            Assert.Equal(0m, BalanceOf(_studentUser));
        }

        [Fact]
        public async Task TopUp_with_a_repeated_key_credits_once()
        {
            // a retried request or a re-sent payment webhook carries the same key
            Assert.Equal(100m, await _wallet.TopUpAsync(_studentUser.Id, 100m, "pay_123"));
            Assert.Equal(100m, await _wallet.TopUpAsync(_studentUser.Id, 100m, "pay_123"));
            Assert.Equal(150m, await _wallet.TopUpAsync(_studentUser.Id, 50m, "pay_124"));
            Assert.Equal(2, Db.WalletTransactions.Count(t => t.UserId == _studentUser.Id && t.Type == "TopUp"));
        }

        [Fact]
        public async Task TopUp_adds_balance_and_logs_transaction()
        {
            Assert.Equal(250m, await _wallet.TopUpAsync(_studentUser.Id, 250m));
            Assert.Single(Db.WalletTransactions.Where(t => t.UserId == _studentUser.Id && t.Type == "TopUp"));
        }

        [Fact]
        public async Task Purchase_debits_student_credits_teacher_share_and_enrolls()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 150m);

            var balance = await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);

            Assert.Equal(50m, balance);
            Assert.Equal(70m, BalanceOf(_teacherUser)); // default 70%
            Assert.True(IsEnrolled());
        }

        [Fact]
        public async Task Purchase_uses_teacher_share_setting()
        {
            Db.SystemSettings.Add(new SystemSetting { SettingKey = "TEACHER_SHARE_PERCENT", SettingValue = "50" });
            Db.SaveChanges();
            await _wallet.TopUpAsync(_studentUser.Id, 100m);

            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);

            Assert.Equal(50m, BalanceOf(_teacherUser));
        }

        [Fact]
        public async Task Purchase_with_insufficient_balance_changes_nothing()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 99m);

            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_studentUser, _course.Id));

            Assert.Equal(99m, BalanceOf(_studentUser));
            Assert.Equal(0m, BalanceOf(_teacherUser));
            Assert.False(IsEnrolled());
        }

        [Fact]
        public async Task Purchase_twice_is_rejected()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 300m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);

            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_studentUser, _course.Id));
            Assert.Equal(200m, BalanceOf(_studentUser));
        }

        [Fact]
        public async Task Purchase_rolls_back_when_course_is_full()
        {
            _course.MaxCapacity = 0;
            Db.SaveChanges();
            await _wallet.TopUpAsync(_studentUser.Id, 100m);

            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_studentUser, _course.Id));

            Assert.Equal(100m, BalanceOf(_studentUser));
            Assert.Empty(Db.WalletTransactions.Where(t => t.Type == "Purchase"));
        }

        [Fact]
        public async Task A_course_whose_teacher_was_deleted_cannot_be_bought()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 100m);
            await Db.Teachers.ExecuteUpdateAsync(s => s.SetProperty(t => t.IsDeleted, true));
            Db.ChangeTracker.Clear();

            var refused = await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_studentUser, _course.Id));
            Assert.Contains("eğitmeni artık platformda değil", refused.Message);
            Assert.Equal(100m, BalanceOf(_studentUser));
            Assert.False(IsEnrolled());
        }

        [Fact]
        public async Task Teacher_cannot_buy_own_course()
        {
            await _wallet.TopUpAsync(_teacherUser.Id, 100m);
            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_teacherUser, _course.Id));
        }

        [Fact]
        public async Task Refund_restores_balances_unenrolls_and_allows_rebuy()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 100m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);

            var balance = await _wallet.RefundCourseAsync(_studentUser, _course.Id);

            Assert.Equal(100m, balance);
            Assert.Equal(0m, BalanceOf(_teacherUser));
            Assert.False(IsEnrolled());
            Assert.False(await _wallet.HasActivePurchaseAsync(_studentUser.Id, _course.Id));

            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            Assert.True(IsEnrolled());
            Assert.Equal(0m, BalanceOf(_studentUser));
        }

        [Fact]
        public async Task Refund_after_window_is_rejected()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 100m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            var purchase = Db.WalletTransactions.Single(t => t.Type == "Purchase");
            purchase.CreatedAt = DateTime.UtcNow.AddDays(-8);
            Db.SaveChanges();

            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.RefundCourseAsync(_studentUser, _course.Id));
            Assert.Equal(0m, BalanceOf(_studentUser));
        }

        [Fact]
        public async Task Refund_twice_is_rejected()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 100m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            await _wallet.RefundCourseAsync(_studentUser, _course.Id);

            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.RefundCourseAsync(_studentUser, _course.Id));
            Assert.Equal(100m, BalanceOf(_studentUser));
        }

        // Completes the only lesson of the course: course is completed
        private async Task CompleteCourseAsync()
        {
            var lesson = new Lesson { CourseId = _course.Id, Title = "L1", Order = 1 };
            Db.Lessons.Add(lesson);
            await Db.SaveChangesAsync();
            var student = Db.Students.Single(s => s.UserId == _studentUser.Id);
            await new EnrollmentService(Db).CompleteLessonAsync(student.Id, _course.Id, lesson.Id);
        }

        [Fact]
        public async Task A_completed_course_left_without_a_purchase_stays_owned_and_cannot_be_bought_again()
        {
            // course enrolled and completed while free was later monetized, and student left the course
            var student = Db.Students.Single(s => s.UserId == _studentUser.Id);
            var enrollments = new EnrollmentService(Db);
            await enrollments.EnrollStudentAsync(student.Id, _course.Id);
            await CompleteCourseAsync();
            await enrollments.LeaveCourseAsync(student.Id, _course.Id);
            await _wallet.TopUpAsync(_studentUser.Id, 200m);

            Assert.True(await _wallet.OwnsCourseAsync(_studentUser.Id, _course.Id));
            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_studentUser, _course.Id));
            Assert.Equal(200m, BalanceOf(_studentUser));
        }

        [Fact]
        public async Task Purchase_while_already_enrolled_is_rejected_without_charging()
        {
            var student = Db.Students.Single(s => s.UserId == _studentUser.Id);
            await new EnrollmentService(Db).EnrollStudentAsync(student.Id, _course.Id);
            await _wallet.TopUpAsync(_studentUser.Id, 200m);

            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.PurchaseCourseAsync(_studentUser, _course.Id));
            Assert.Equal(200m, BalanceOf(_studentUser));
            Assert.False(Db.WalletTransactions.Any(t => t.Type == "Purchase"));
        }

        [Fact]
        public async Task A_completed_purchase_is_refundable_in_the_window_and_the_completion_stays()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 200m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            await CompleteCourseAsync();
            Assert.Contains(_course.Id, await _wallet.GetRefundableCourseIdsAsync(_studentUser.Id));

            await _wallet.RefundCourseAsync(_studentUser, _course.Id);

            Assert.Equal(200m, BalanceOf(_studentUser));
            Assert.False(IsEnrolled());
            // money back means no ownership; the finished course still counts for badges
            Assert.False(await _wallet.OwnsCourseAsync(_studentUser.Id, _course.Id));
            var student = Db.Students.Single(s => s.UserId == _studentUser.Id);
            Assert.Equal(new[] { _course.Id }, await new EnrollmentService(Db).GetCompletedCourseIdsAsync(student.Id));
        }

        [Fact]
        public async Task A_rebought_course_cannot_be_refunded_a_second_time()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 200m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            await _wallet.RefundCourseAsync(_studentUser, _course.Id);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);

            Assert.DoesNotContain(_course.Id, await _wallet.GetRefundableCourseIdsAsync(_studentUser.Id));
            Assert.True((await _wallet.GetActivePurchasesAsync(_studentUser.Id)).Single().RefundedBefore);
            await Assert.ThrowsAnyAsync<DomainException>(() => _wallet.RefundCourseAsync(_studentUser, _course.Id));
            Assert.Equal(100m, BalanceOf(_studentUser));
        }

        [Fact]
        public async Task A_completion_is_recorded_once_and_survives_new_lessons_and_rejoining()
        {
            var student = Db.Students.Single(s => s.UserId == _studentUser.Id);
            var enrollments = new EnrollmentService(Db);
            await enrollments.EnrollStudentAsync(student.Id, _course.Id);
            await CompleteCourseAsync();
            await enrollments.LeaveCourseAsync(student.Id, _course.Id);
            await enrollments.EnrollStudentAsync(student.Id, _course.Id);
            var l2 = new Lesson { CourseId = _course.Id, Title = "L2", Order = 2 };
            Db.Lessons.Add(l2);
            await Db.SaveChangesAsync();
            // the new lesson drops progress below 100% but the completion stays
            Assert.Equal(new[] { _course.Id }, await enrollments.GetCompletedCourseIdsAsync(student.Id));
            await enrollments.CompleteLessonAsync(student.Id, _course.Id, l2.Id); // finished again: still one record

            Assert.Single(Db.CourseCompletions);
            Assert.Equal(new[] { _course.Id }, await enrollments.GetCompletedCourseIdsAsync(student.Id));
        }

        [Fact]
        public async Task Teacher_analytics_count_sales_refunds_earnings_and_graduates_per_course()
        {
            await _wallet.TopUpAsync(_studentUser.Id, 200m);
            await _wallet.PurchaseCourseAsync(_studentUser, _course.Id);
            await CompleteCourseAsync();
            var teachers = new TeacherService(Db);

            var row = (await teachers.GetAnalyticsForUserAsync(_teacherUser.Id))!.Single();
            Assert.Equal((1, 1, 1, 0, 70m, 1), (row.Students, row.Sales, row.Graduates, row.Refunds, row.Earned, row.Lessons));

            await _wallet.RefundCourseAsync(_studentUser, _course.Id);
            row = (await teachers.GetAnalyticsForUserAsync(_teacherUser.Id))!.Single();
            // the refund takes the share back and the student out; the finished course still counts
            Assert.Equal((0, 1, 1, 1, 0m, 1), (row.Students, row.EverEnrolled, row.Graduates, row.Refunds, row.Earned, row.Lessons));
            Assert.Null(await teachers.GetAnalyticsForUserAsync(_studentUser.Id));
        }
    }
}
