using EdTechApi.Core.Exceptions;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Services;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    public class CatalogSeedTests : SqliteTest
    {
        [Fact]
        public void Seed_is_idempotent_and_keeps_edits()
        {
            Db.Categories.Add(new Category { Name = "Yazılım", Description = "Yazılım ve Programlama Eğitimleri" });
            Db.Categories.Add(new Category { Name = "Spor", Description = "Elle yazılmış açıklama" });
            Db.Teachers.Add(new Teacher { FirstName = "Eski", LastName = "Hoca", Email = "eski@test", TeacherNumber = "1", Categories = Cats("Spor") });
            Db.SaveChanges();

            for (var i = 0; i < 2; i++)
            {
                CatalogSeed.SeedCategories(Db);
                CatalogSeed.SeedCatalog(Db);
            }

            Assert.Equal(BranchOptions.Defaults.Length, Db.Categories.Count());
            Assert.Equal("Elle yazılmış açıklama", Db.Categories.Single(c => c.Name == "Spor").Description);
            Assert.NotEqual("Yazılım ve Programlama Eğitimleri", Db.Categories.Single(c => c.Name == "Yazılım").Description);

            var courses = Db.Courses.Include(c => c.Category).ToList();
            Assert.True(courses.Count >= 18);
            Assert.Equal(courses.Count, courses.Select(c => c.Title).Distinct().Count());
            Assert.Contains(courses, c => c.Category.Name == "Coğrafya");
            Assert.All(courses, c => Assert.True(Db.Lessons.Count(l => l.CourseId == c.Id) >= 3));

            var teachers = Db.Teachers.Include(t => t.Categories).ToList();
            Assert.All(teachers, t => Assert.False(string.IsNullOrWhiteSpace(t.AboutMe)));
            // teacher of each course has a branch in that course's category
            Assert.All(courses, c => Assert.Contains(c.Category, teachers.Single(t => t.Id == c.TeacherId).Categories));

            Assert.True(Db.Enrollments.Any());
            Assert.True(courses.Count(c => c.Category.Name == "Matematik") >= 6);
            Assert.All(courses, c => Assert.Contains(c.Level, new[] { "Beginner", "Intermediate", "Advanced" }));
            // at least four courses in each category; Turkish-language courses are in the catalogue too
            Assert.All(courses.GroupBy(c => c.Category.Name), g => Assert.True(g.Count() >= 4, g.Key));
            Assert.True(courses.Count(c => c.Category.Name == "Türk Dili ve Edebiyatı") >= 5);
            // subcategories from the course's own category; new categories also populated
            Assert.All(courses.Where(c => c.SubCategory != null),
                c => Assert.Contains(c.SubCategory!, BranchOptions.SubCategoriesOf(c.Category.Name)));
            Assert.True(courses.Count(c => c.SubCategory != null) >= courses.Count - 1);
            // at least one course in every subcategory in the taxonomy
            Assert.All(BranchOptions.SubCategories.SelectMany(kv => kv.Value),
                sub => Assert.True(courses.Any(c => c.SubCategory == sub), sub));
            Assert.True(courses.Count(c => c.Category.Name == "Hukuk & Kamu Yönetimi") >= 4);
            Assert.True(courses.Count(c => c.Category.Name == "Mühendislik & Robotik") >= 4);
        }

        [Fact]
        public void Seed_rebalances_enrollments_and_backs_paid_ones_with_wallet_history()
        {
            CatalogSeed.SeedCategories(Db);
            CatalogSeed.SeedCatalog(Db);
            // enroll a student in 20 courses as left by the old seed
            var student = Db.Students.Single(s => s.Email == "ali.vural@ogrenci.example");
            foreach (var c in Db.Courses.ToList().Where(c => !Db.Enrollments.Any(e => e.StudentId == student.Id && e.CourseId == c.Id)).Take(20))
                Db.Enrollments.Add(new Enrollment { StudentId = student.Id, CourseId = c.Id });
            Db.SaveChanges();

            CatalogSeed.SeedCatalog(Db);
            var txCount = Db.WalletTransactions.Count();
            CatalogSeed.SeedCatalog(Db);
            Assert.Equal(txCount, Db.WalletTransactions.Count());

            var seedStudents = Db.Students.Where(s => s.Email.EndsWith("@ogrenci.example")).ToList();
            Assert.All(seedStudents, s =>
                Assert.InRange(Db.Enrollments.Count(e => e.StudentId == s.Id), 2, 5));
            Assert.All(seedStudents, s => Assert.NotNull(s.UserId));

            var tx = Db.WalletTransactions.ToList();
            Assert.Contains(tx, t => t.Type == "Purchase");
            Assert.Contains(tx, t => t.Type == "Earning");
            Assert.Contains(tx, t => t.Type == "Refund");
            Assert.Contains(tx, t => t.Type == "EarningReversal");
            // every active paid enrollment has a purchase; balance is sum of transactions and non-negative
            foreach (var e in Db.Enrollments.Include(e => e.Course).Include(e => e.Student).Where(e => e.Course.Price > 0).ToList())
                Assert.Contains(tx, t => t.Type == "Purchase" && t.CourseId == e.CourseId && t.UserId == e.Student.UserId);
            foreach (var u in Db.Users.ToList())
            {
                Assert.Equal(tx.Where(t => t.UserId == u.Id).Sum(t => t.Amount), u.Balance);
                Assert.True(u.Balance >= 0, u.Username);
            }
            Assert.All(Db.Teachers.Where(t => t.Email.EndsWith("@edtech.example")).ToList(),
                t => Assert.True(t.CreatedAt < DateTime.UtcNow.AddDays(-250)));
        }

        [Fact]
        public async Task Completing_every_lesson_marks_the_enrollment_completed()
        {
            CatalogSeed.SeedCategories(Db);
            CatalogSeed.SeedCatalog(Db);
            // seed progress: completed and in-progress enrollments coexist
            Assert.Contains(Db.Enrollments, e => e.Status == "Completed");
            Assert.Contains(Db.Enrollments, e => e.Status == "InProgress");

            var service = new EnrollmentService(Db);
            var student = new Student { FirstName = "Yeni", LastName = "Öğrenci", Email = "yeni@test", StudentNumber = "x1" };
            Db.Students.Add(student);
            var course = Db.Courses.First();
            Db.Enrollments.Add(new Enrollment { Student = student, CourseId = course.Id });
            Db.SaveChanges();
            var lessons = Db.Lessons.Where(l => l.CourseId == course.Id).Select(l => l.Id).ToList();

            CourseProgress p = null!;
            foreach (var id in lessons.Append(lessons[0])) p = await service.CompleteLessonAsync(student.Id, course.Id, id);
            Assert.Equal(100, p.Percent);
            Assert.Equal(lessons.Count, Db.LessonCompletions.Count(c => c.StudentId == student.Id));
            Assert.Equal("Completed", Db.Enrollments.Single(e => e.StudentId == student.Id).Status);
            var mine = (await service.GetStudentEnrollmentsAsync(student.Id)).Single();
            Assert.Equal(100, mine.ProgressPercent);
            Assert.NotNull(mine.CompletedAt);

            // when a new lesson is added, course drops below 100 percent again
            Db.Lessons.Add(new Lesson { CourseId = course.Id, Title = "Ek ders" });
            Db.SaveChanges();
            Assert.True((await service.GetProgressAsync(student.Id, new[] { course.Id }))[course.Id].Percent < 100);
            await Assert.ThrowsAsync<ForbiddenException>(() => service.CompleteLessonAsync(student.Id, course.Id + 999, lessons[0]));
        }

        [Fact]
        public void Sanitizer_gives_profile_less_accounts_a_numbered_profile_once()
        {
            Db.Users.AddRange(new User { Username = "legacy_s", Role = "User", FirstName = "L", Email = "ls@test" },
                new User { Username = "legacy_t", Role = UserRoles.Teacher, FirstName = "T", Email = "lt@test" });
            Db.SaveChanges();

            Assert.Equal(4, DataSanitizer.Run(Db)); // two profiles, two numbers
            Assert.Equal(0, DataSanitizer.Run(Db));
            Assert.NotEmpty(Db.Students.Single(s => s.User!.Username == "legacy_s").StudentNumber);
            Assert.NotEmpty(Db.Teachers.Single(t => t.User!.Username == "legacy_t").TeacherNumber);
        }

        [Fact]
        public void Sanitizer_dates_courses_older_than_the_created_column()
        {
            var joined = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
            var student = new Student { FirstName = "S", LastName = "S", Email = "s@test", StudentNumber = "1" };
            var legacy = new Course { Title = "Eski", Category = Cat("Genel"), MaxCapacity = 5, CreatedAt = DateTime.MinValue };
            var unsold = new Course { Title = "Satılmamış", Category = Cat("Genel"), MaxCapacity = 5, CreatedAt = DateTime.MinValue };
            Db.AddRange(student, legacy, unsold);
            Db.SaveChanges();
            Db.Enrollments.Add(new Enrollment { StudentId = student.Id, CourseId = legacy.Id, EnrollmentDate = joined, IsDeleted = true });
            Db.SaveChanges();

            DataSanitizer.Run(Db);

            var db = NewContext();
            Assert.Equal(joined, db.Courses.Single(c => c.Id == legacy.Id).CreatedAt);
            Assert.True(db.Courses.Single(c => c.Id == unsold.Id).CreatedAt > DateTime.UtcNow.AddMinutes(-1));
        }

        [Fact]
        public void Demo_accounts_start_with_progress_and_courses()
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:DemoUsers"] = "true", ["Seed:DemoPassword"] = "demo-pass-123"
            }).Build();
            DataSeeder.Run(Db, config, isDevelopment: true);
            DataSeeder.Run(Db, config, isDevelopment: true);

            var student = Db.Students.Single(s => s.User!.Username == "demo_student");
            var enrollments = Db.Enrollments.Where(e => e.StudentId == student.Id).ToList();
            Assert.InRange(enrollments.Count, 2, 5);
            Assert.Contains(enrollments, e => e.Status == "Completed");
            Assert.Contains(enrollments, e => e.Status == "InProgress");
            // the startup sanitizer records seeded completions once, so badges and teacher graduate counts see them
            var finished = enrollments.Where(e => e.Status == "Completed").Select(e => e.CourseId).ToList();
            Assert.Equal(finished.Order(), Db.CourseCompletions.Where(c => c.StudentId == student.Id).Select(c => c.CourseId).ToList().Order());
            var user = Db.Users.Single(u => u.Username == "demo_student");
            Assert.Equal(Db.WalletTransactions.Where(t => t.UserId == user.Id).ToList().Sum(t => t.Amount), user.Balance);
            Assert.True(Db.Courses.Count(c => c.Teacher!.User!.Username == "demo_teacher") >= 1);

            // community: seeded once despite two runs, the demo student has friends, a pending request and unread messages
            Assert.Equal(Db.ForumThreads.Select(t => t.Title).Distinct().Count(), Db.ForumThreads.Count());
            Assert.True(Db.ForumThreads.Count() >= 6);
            Assert.Contains(Db.Friendships, f => f.Status == "Accepted" && (f.RequesterId == user.Id || f.AddresseeId == user.Id));
            Assert.Contains(Db.Friendships, f => f.Status == "Pending" && f.AddresseeId == user.Id);
            Assert.Contains(Db.DirectMessages, m => m.RecipientId == user.Id && m.ReadAt == null);
        }

        [Fact]
        public void Seed_keeps_valid_subcategory_and_fixes_invalid_one()
        {
            CatalogSeed.SeedCategories(Db);
            CatalogSeed.SeedCatalog(Db);
            var calc = Db.Courses.Single(c => c.Title == "Kalkülüs ve Analiz");
            var geo = Db.Courses.Single(c => c.Title == "Matematik Geometri");
            calc.SubCategory = "TYT-AYT Matematik"; // admin's valid selection
            geo.SubCategory = "Makine Öğrenmesi";   // belongs to another category, invalid
            Db.SaveChanges();

            CatalogSeed.SeedCatalog(Db);

            Assert.Equal("TYT-AYT Matematik", Db.Courses.Single(c => c.Id == calc.Id).SubCategory);
            Assert.Equal("Geometri & Trigonometri", Db.Courses.Single(c => c.Id == geo.Id).SubCategory);
        }

        [Fact]
        public void Subcategory_normalisation_is_scoped_to_category()
        {
            Assert.Equal("Analiz & Kalkülüs", BranchOptions.NormalizeSubCategory("matematik", " analiz & kalkülüs "));
            Assert.Equal("Olasılık & İstatistik", BranchOptions.NormalizeSubCategory("Matematik", "olasılık & istatistik"));
            Assert.Null(BranchOptions.NormalizeSubCategory("Matematik", "Makine Öğrenmesi"));
            Assert.Null(BranchOptions.NormalizeSubCategory("Matematik", ""));
            Assert.Null(BranchOptions.NormalizeSubCategory("Yok", "Analiz & Kalkülüs"));
            Assert.All(BranchOptions.All, name => Assert.NotEmpty(BranchOptions.SubCategoriesOf(name)));
        }

        [Fact]
        public void Seed_restores_soft_deleted_and_miscategorised_courses()
        {
            CatalogSeed.SeedCategories(Db);
            Db.Teachers.Add(new Teacher { FirstName = "Fen", LastName = "Hoca", Email = "fen@test", TeacherNumber = "9", Categories = Cats("Fen Bilimleri") });
            Db.SaveChanges();
            var fen = Db.Teachers.Single(t => t.Email == "fen@test");
            Db.Courses.Add(new Course { Title = "Matematik", Category = Cat("Fen Bilimleri"), Description = "merhaba", TeacherId = fen.Id, MaxCapacity = 20, IsDeleted = true, DeletedAt = DateTime.UtcNow });
            Db.SaveChanges();

            CatalogSeed.SeedCatalog(Db);

            var math = Db.Courses.Include(c => c.Teacher).Include(c => c.Category).Single(c => c.Title == "Matematik");
            Assert.Equal("Matematik", math.Category.Name);
            Assert.NotEqual("merhaba", math.Description);
            Assert.Contains("Matematik", BranchOf(math.Teacher!.Id));
            Assert.True(Db.Lessons.Count(l => l.CourseId == math.Id) >= 4);
        }

        [Fact]
        public void Backfill_fills_every_empty_profile_and_keeps_edits()
        {
            CatalogSeed.SeedCategories(Db);
            CatalogSeed.SeedCatalog(Db);
            var admin = new User { Username = "Admin", Role = "Admin", FirstName = "Admin", AboutMe = "admin" };
            var teacherUser = new User { Username = "t1", Role = UserRoles.Teacher, FirstName = "Yeni", LastName = "Hoca", Email = "yeni@test", AboutMe = "Kendi yazdığım biyografi." };
            Db.Users.AddRange(admin, teacherUser);
            Db.SaveChanges();
            Db.Teachers.Add(new Teacher { FirstName = "Yeni", LastName = "Hoca", Email = "yeni@test", TeacherNumber = "t1", UserId = teacherUser.Id });
            Db.Students.Add(new Student { FirstName = "Boş", LastName = "Öğrenci", Email = "bos@test", StudentNumber = "s1" });
            Db.Teachers.Add(new Teacher { FirstName = "Silinmiş", LastName = "Hoca", Email = "sil@test", TeacherNumber = "t2", IsDeleted = true });
            Db.SaveChanges();

            CatalogSeed.BackfillProfiles(Db);
            CatalogSeed.BackfillProfiles(Db);

            Assert.All(Db.Teachers.IgnoreQueryFilters().ToList(), t =>
            {
                Assert.False(string.IsNullOrWhiteSpace(t.ProfilePictureUrl));
                Assert.False(string.IsNullOrWhiteSpace(t.AboutMe));
                Assert.False(string.IsNullOrWhiteSpace(BranchOf(t.Id)));
            });
            Assert.All(Db.Students.ToList(), s =>
                Assert.False(string.IsNullOrWhiteSpace(s.ProfilePictureUrl) || string.IsNullOrWhiteSpace(s.AboutMe)));
            Assert.All(Db.Users.ToList(), u =>
                Assert.False(string.IsNullOrWhiteSpace(u.ProfilePictureUrl) || string.IsNullOrWhiteSpace(u.AboutMe)));
            Assert.Equal("Kendi yazdığım biyografi.", Db.Users.Single(u => u.Username == "t1").AboutMe);
            Assert.NotEqual("admin", Db.Users.Single(u => u.Username == "Admin").AboutMe);
            Assert.Equal(Db.Teachers.Single(t => t.UserId == teacherUser.Id).ProfilePictureUrl,
                Db.Users.Single(u => u.Username == "t1").ProfilePictureUrl);
        }
    }
}
