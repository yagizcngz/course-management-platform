using EdTechApi.Core.Constants;
using Microsoft.Extensions.Logging.Abstractions;
using EdTechApi.API.Helpers;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Controllers;
using EdTechApi.Business.BackgroundJobs;
using EdTechApi.Business.Interfaces;
using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace EdTechApi.Tests
{
    // Removal of registration codes, account closure/cleanup, featured badges, forum, friendship, messages, and viewing requirement
    public class CommunityTests : SqliteTest
    {
        private readonly User _ali;
        private readonly User _ayse;
        private readonly Student _aliStudent;

        public CommunityTests()
        {
            _ali = new User { Username = "ali", Email = "ali@test", FirstName = "Ali", Role = "User" };
            _ayse = new User { Username = "ayse", Email = "ayse@test", FirstName = "Ayşe", Role = UserRoles.Teacher };
            Db.Users.AddRange(_ali, _ayse);
            Db.SaveChanges();
            _aliStudent = new Student { FirstName = "Ali", Email = "ali@test", StudentNumber = "S1", UserId = _ali.Id };
            Db.Students.Add(_aliStudent);
            Db.SaveChanges();
        }

        // Principal produced by OnTokenValidated: sub = Id, current username from database
        private ControllerContext As(string username, string role = "User") => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(JwtRegisteredClaimNames.Sub, (Db.Users.FirstOrDefault(u => u.Username == username)?.Id ?? 0).ToString()),
                    new Claim(ClaimsPrincipalExtensions.UsernameClaim, username), new Claim(ClaimTypes.Role, role)
                }, "test"))
            }
        };

        private static ClaimsPrincipal Token(params (string Type, string Value)[] claims) =>
            new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "jwt"));

        [Fact]
        public async Task Token_identity_is_the_user_id_not_a_reusable_username()
        {
            // ali renames; a newcomer takes "ali": ali's token still resolves to ali, never to the newcomer
            Db.Users.Single(u => u.Id == _ali.Id).Username = "ali2";
            var newcomer = new User { Username = "ali", Email = "new@test", FirstName = "N", Role = "User" };
            Db.Users.Add(newcomer);
            Db.SaveChanges();
            var stamp = ClaimsPrincipalExtensions.SecurityStamp(_ali.Password);
            var aliToken = Token((ClaimTypes.NameIdentifier, _ali.Id.ToString()), ("username", "ali"), ("sst", stamp), (ClaimTypes.Role, "User"));
            Assert.True(await aliToken.AttachCurrentUserAsync(Db));
            Assert.Equal(_ali.Id, aliToken.GetUserId());
            Assert.Equal("ali2", aliToken.GetUsername());

            // an old-format token (sub = username) is refused, even when the username looks like an id
            var legacy = Token((ClaimTypes.NameIdentifier, newcomer.Id.ToString()), ("sst", stamp), (ClaimTypes.Role, "User"));
            Assert.False(await legacy.AttachCurrentUserAsync(Db));
            // a role the database no longer grants is refused
            var demoted = Token((ClaimTypes.NameIdentifier, _ali.Id.ToString()), ("username", "ali"), ("sst", stamp), (ClaimTypes.Role, "Admin"));
            Assert.False(await demoted.AttachCurrentUserAsync(Db));
            // a password change ends every token issued before it
            Db.Users.Single(u => u.Id == _ali.Id).Password = BCrypt.Net.BCrypt.HashPassword("new-password");
            Db.SaveChanges();
            var beforeChange = Token((ClaimTypes.NameIdentifier, _ali.Id.ToString()), ("username", "ali"), ("sst", stamp), (ClaimTypes.Role, "User"));
            Assert.False(await beforeChange.AttachCurrentUserAsync(Db));
        }

        private sealed class CapturingEmail : IEmailService
        {
            public readonly List<(string To, string Body)> Sent = new();
            public string? FailFor;
            public Task SendEmailAsync(string toEmail, string subject, string body)
            {
                if (toEmail == FailFor) throw new InvalidOperationException("smtp down");
                Sent.Add((toEmail, body));
                return Task.CompletedTask;
            }
        }

        [Fact]
        public async Task Email_changes_only_with_the_code_sent_to_the_new_address()
        {
            Db.Users.Single(u => u.Id == _ali.Id).Password = BCrypt.Net.BCrypt.HashPassword("secret-pass");
            Db.SaveChanges();
            var mail = new CapturingEmail();
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), mail, NullLogger<ProfileController>.Instance)
                { ControllerContext = As("ali") };

            Assert.IsType<BadRequestObjectResult>(await profile.SendEmailChangeCode(new EmailChangeCodeRequest { NewEmail = "new@test", CurrentPassword = "wrong" }));
            Assert.IsType<BadRequestObjectResult>(await profile.SendEmailChangeCode(new EmailChangeCodeRequest { NewEmail = "ayse@test", CurrentPassword = "secret-pass" }));
            Assert.IsType<OkObjectResult>(await profile.SendEmailChangeCode(new EmailChangeCodeRequest { NewEmail = "new@test", CurrentPassword = "secret-pass" }));
            var code = System.Text.RegularExpressions.Regex.Match(mail.Sent.Single(m => m.To == "new@test").Body, @"\d{6}").Value;

            // the code is bound to the address it was sent to
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "other@test", VerificationCode = code })));
            Assert.Equal("ali@test", Db.Users.Single(u => u.Id == _ali.Id).Email);
            Assert.IsType<OkObjectResult>(await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "new@test", VerificationCode = code })));
            Assert.Equal("new@test", Db.Users.Single(u => u.Id == _ali.Id).Email);
            Assert.Equal("new@test", Db.Students.Single(s => s.UserId == _ali.Id).Email);
            Assert.Contains(mail.Sent, m => m.To == "ali@test"); // the old address is told
            // single use
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "new@test", VerificationCode = code })));
        }

        [Fact]
        public async Task A_failed_notice_to_the_old_address_is_logged_and_the_change_stays()
        {
            Db.Users.Single(u => u.Id == _ali.Id).Password = BCrypt.Net.BCrypt.HashPassword("secret-pass");
            Db.SaveChanges();
            var mail = new CapturingEmail { FailFor = "ali@test" };
            var logger = new ListLogger<ProfileController>();
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), mail, logger)
                { ControllerContext = As("ali") };
            await profile.SendEmailChangeCode(new EmailChangeCodeRequest { NewEmail = "new@test", CurrentPassword = "secret-pass" });
            var code = System.Text.RegularExpressions.Regex.Match(mail.Sent.Single().Body, @"\d{6}").Value;

            Assert.IsType<OkObjectResult>(await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "new@test", VerificationCode = code })));
            Assert.Equal("new@test", Db.Users.Single(u => u.Id == _ali.Id).Email);
            Assert.Contains(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Error?.Message == "smtp down");
        }

        [Fact]
        public async Task Email_change_code_dies_after_five_wrong_tries()
        {
            Db.Users.Single(u => u.Id == _ali.Id).Password = BCrypt.Net.BCrypt.HashPassword("secret-pass");
            Db.SaveChanges();
            var mail = new CapturingEmail();
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), mail, NullLogger<ProfileController>.Instance)
                { ControllerContext = As("ali") };
            await profile.SendEmailChangeCode(new EmailChangeCodeRequest { NewEmail = "new@test", CurrentPassword = "secret-pass" });
            var code = System.Text.RegularExpressions.Regex.Match(mail.Sent.Single().Body, @"\d{6}").Value;
            var wrong = code == "000000" ? "111111" : "000000";
            for (var i = 0; i < VerificationCodeService.MaxAttempts; i++)
                await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "new@test", VerificationCode = wrong }));
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "new@test", VerificationCode = code })));
            Assert.Equal("ali@test", Db.Users.Single(u => u.Id == _ali.Id).Email);
        }

        [Fact]
        public async Task Asking_again_for_an_email_change_code_resends_the_live_one()
        {
            Db.Users.Single(u => u.Id == _ali.Id).Password = BCrypt.Net.BCrypt.HashPassword("secret-pass");
            Db.SaveChanges();
            var mail = new CapturingEmail();
            var cache = new MemoryCache(new MemoryCacheOptions());
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(cache), mail, NullLogger<ProfileController>.Instance)
                { ControllerContext = As("ali") };
            var ask = new EmailChangeCodeRequest { NewEmail = "new@test", CurrentPassword = "secret-pass" };

            await profile.SendEmailChangeCode(ask);
            cache.Remove("otp-sent:new@test"); // past the one-minute cooldown
            await profile.SendEmailChangeCode(ask);

            // still six digits (PLAN A1), and the second mail repeats the first code instead of replacing it
            var codes = mail.Sent.Select(m => System.Text.RegularExpressions.Regex.Match(m.Body, @">(\d{6})<").Groups[1].Value).ToList();
            Assert.Equal(2, codes.Count);
            Assert.Equal(6, codes[0].Length);
            Assert.Equal(codes[0], codes[1]);
            Assert.IsType<OkObjectResult>(await Mapped.Run(profile.ChangeEmail(new ChangeEmailRequest { NewEmail = "new@test", VerificationCode = codes[0] })));
        }

        private sealed class NoEmail : IEmailService
        {
            public Task SendEmailAsync(string toEmail, string subject, string body) => Task.CompletedTask;
        }

        [Fact]
        public async Task Public_signup_never_grants_a_staff_role_but_admins_can_create_one()
        {
            var mail = new CapturingEmail();
            var auth = new AuthController(Db, new MemoryCache(new MemoryCacheOptions()), mail, new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), new AccountService(Db), new EdTechApi.API.Services.TokenService(new ConfigurationBuilder().Build()))
                { ControllerContext = As("root", "Admin") };
            Assert.IsType<OkObjectResult>(await auth.SendVerificationEmail(new SendVerificationEmailRequest { Email = "x@test" }));
            var code = System.Text.RegularExpressions.Regex.Match(mail.Sent.Single().Body, @">([A-Z2-9]{8})<").Groups[1].Value;

            // even an admin's token does not turn the public form into a staff signup
            Assert.IsType<OkObjectResult>(await Mapped.Run(auth.Register(new RegisterRequest
            {
                FirstName = "X", LastName = "Y", Username = "xavier", Email = "x@test", Password = "Pass-2026", VerificationCode = code
            })));
            Assert.Equal("User", Db.Users.Single(u => u.Username == "xavier").Role);

            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(auth.AdminCreate(new AdminCreateUserRequest
            {
                FirstName = "R", LastName = "R", Username = "rooted", Email = "r@test", Password = "Pass-2026", Role = "SuperAdmin"
            })));
            Assert.IsType<OkObjectResult>(await Mapped.Run(auth.AdminCreate(new AdminCreateUserRequest
            {
                FirstName = "N", LastName = "A", Username = "newadmin", Email = "na@test", Password = "Pass-2026", Role = "Admin"
            })));
            // a teacher's branch must be a category
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(auth.AdminCreate(new AdminCreateUserRequest
            {
                FirstName = "N", LastName = "T", Username = "newteacher", Email = "nt@test", Password = "Pass-2026", Role = UserRoles.Teacher, Branch = "Matematik"
            })));
            Cat("Matematik");
            Db.SaveChanges();
            Assert.IsType<OkObjectResult>(await Mapped.Run(auth.AdminCreate(new AdminCreateUserRequest
            {
                FirstName = "N", LastName = "T", Username = "newteacher", Email = "nt@test", Password = "Pass-2026", Role = UserRoles.Teacher, Branch = "Matematik"
            })));
            Assert.Equal("Admin", Db.Users.Single(u => u.Username == "newadmin").Role);
            Assert.Equal("Matematik", BranchOf(Db.Teachers.Single(t => t.User!.Username == "newteacher").Id));
        }

        [Fact]
        public async Task Retiring_an_account_clears_transient_data_and_the_purge_keeps_financial_history()
        {
            var course = new Course { Title = "C", Category = Cat("Genel"), MaxCapacity = 5 };
            Db.Courses.Add(course);
            Db.SaveChanges();
            var lesson = new Lesson { CourseId = course.Id, Title = "L1", Order = 1 };
            Db.Lessons.Add(lesson);
            Db.SaveChanges();
            Db.LessonCompletions.Add(new LessonCompletion { StudentId = _aliStudent.Id, LessonId = lesson.Id });
            Db.Friendships.Add(new Friendship { RequesterId = _ali.Id, AddresseeId = _ayse.Id, Status = "Accepted" });
            Db.TeacherApplications.Add(new TeacherApplication { UserId = _ali.Id, CategoryIds = Ids("Genel"), AboutMe = "x" });
            Db.SaveChanges();

            await new StudentService(Db).DeleteStudentsAsync(_aliStudent.Id);

            var retired = Db.Users.Single(u => u.Id == _ali.Id);
            Assert.Equal(UserRoles.Deleted, retired.Role);
            Assert.NotNull(retired.DeletedAt);
            Assert.Empty(Db.LessonCompletions);
            Assert.Empty(Db.Friendships);
            Assert.Empty(Db.TeacherApplications);

            // within retention nothing is purged; after it, the account without wallet history goes
            Assert.Equal(0, await SoftDeleteCleanupService.PurgeAsync(Db, DateTime.UtcNow.AddDays(-30)));
            Db.Users.Add(new User { Username = "paid", Email = "p@test", Role = UserRoles.Deleted, DeletedAt = DateTime.UtcNow.AddDays(-60) });
            Db.SaveChanges();
            var paid = Db.Users.Single(u => u.Username == "paid");
            Db.WalletTransactions.Add(new WalletTransaction { UserId = paid.Id, Amount = 10, Type = "TopUp" });
            Db.SaveChanges();

            await SoftDeleteCleanupService.PurgeAsync(Db, DateTime.UtcNow.AddMinutes(1));
            Db.ChangeTracker.Clear();
            Assert.False(Db.Users.Any(u => u.Id == _ali.Id));
            Assert.True(Db.Users.Any(u => u.Username == "paid"));
            Assert.False(Db.Students.IgnoreQueryFilters().Any(s => s.Id == _aliStudent.Id));
        }

        [Fact]
        public async Task A_picture_uploaded_to_this_api_over_http_can_be_saved()
        {
            var context = As("ali");
            context.HttpContext.Request.Scheme = "http";
            context.HttpContext.Request.Host = new HostString("localhost:5157");
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), new NoEmail(), NullLogger<ProfileController>.Instance) { ControllerContext = context };

            Assert.IsType<BadRequestObjectResult>(await profile.UpdateMe(new UpdateProfileRequest { ProfilePictureUrl = "http://evil.test/uploads/x.png" }));
            Assert.IsType<BadRequestObjectResult>(await profile.UpdateMe(new UpdateProfileRequest { ProfilePictureUrl = "http://localhost:5157/uploads/../x.png" }));
            Assert.IsNotType<BadRequestObjectResult>(await profile.UpdateMe(new UpdateProfileRequest { ProfilePictureUrl = "http://localhost:5157/uploads/profile-pictures/a.png" }));
            Assert.Equal("http://localhost:5157/uploads/profile-pictures/a.png", Db.Users.AsNoTracking().Single(u => u.Id == _ali.Id).ProfilePictureUrl);
        }

        [Fact]
        public async Task At_most_five_badges_can_be_featured()
        {
            var profile = new ProfileController(null!, null!, Db, new ProfileStatsService(Db, new EnrollmentService(Db)), new VerificationCodeService(new MemoryCache(new MemoryCacheOptions())), new NoEmail(), NullLogger<ProfileController>.Instance) { ControllerContext = As("ali") };
            Assert.IsType<BadRequestObjectResult>(await profile.UpdateFeaturedBadges(new FeaturedBadgesRequest
            {
                BadgeIds = new() { "a", "b", "c", "d", "e", "f" }
            }));
            Assert.IsType<OkObjectResult>(await profile.UpdateFeaturedBadges(new FeaturedBadgesRequest
            {
                BadgeIds = new() { "graduate", "specialist-Yazılım", "graduate" }
            }));
            Assert.Equal("graduate,specialist-Yazılım", Db.Users.Single(u => u.Id == _ali.Id).FeaturedBadges);
        }

        [Fact]
        public async Task Forum_threads_replies_and_likes_work_for_members()
        {
            var forum = new ForumController(Db) { ControllerContext = As("ali") };
            Assert.IsType<NotFoundResult>(await forum.CreateThread("nope", new NewThreadRequest { Title = "Hello", Body = "World" }));
            Assert.IsType<OkObjectResult>(await forum.CreateThread("math", new NewThreadRequest { Title = "Limits", Body = "How do I start?" }));
            var thread = Db.ForumThreads.Single();

            var other = new ForumController(Db) { ControllerContext = As("ayse", "Teacher") };
            Assert.IsType<OkObjectResult>(await other.Reply(thread.Id, new NewPostRequest { Body = "With sequences." }));
            var reply = Db.ForumPosts.OrderBy(p => p.Id).Last();
            await forum.Like(reply.Id);
            Assert.Equal(1, Db.ForumPostLikes.Count());
            await forum.Like(reply.Id);
            Assert.Equal(0, Db.ForumPostLikes.Count());

            // only the author (or an admin) deletes; deleting the opening post removes the thread
            Assert.IsType<ObjectResult>(await other.DeletePost(Db.ForumPosts.OrderBy(p => p.Id).First().Id));
            Assert.IsType<OkObjectResult>(await forum.DeletePost(Db.ForumPosts.OrderBy(p => p.Id).First().Id));
            Assert.Empty(Db.ForumThreads);
        }

        [Fact]
        public async Task Only_friends_can_message_each_other()
        {
            var aliMessages = new MessagesController(Db) { ControllerContext = As("ali") };
            var send = await aliMessages.Send(_ayse.Id, new NewPostRequest { Body = "Merhaba" });
            Assert.Equal(403, Assert.IsType<ObjectResult>(send).StatusCode);

            await new FriendsController(Db) { ControllerContext = As("ali") }.Send(_ayse.Id);
            // the addressee sending back accepts the pending request
            await new FriendsController(Db) { ControllerContext = As("ayse", "Teacher") }.Send(_ali.Id);
            Assert.Equal("Accepted", Db.Friendships.Single().Status);

            Assert.IsType<OkObjectResult>(await aliMessages.Send(_ayse.Id, new NewPostRequest { Body = "Merhaba" }));
            var ayseMessages = new MessagesController(Db) { ControllerContext = As("ayse", "Teacher") };
            Assert.IsType<OkObjectResult>(await ayseMessages.Conversations());
            await ayseMessages.History(_ali.Id);
            Assert.NotNull(Db.DirectMessages.AsNoTracking().Single().ReadAt);
        }

        [Fact]
        public async Task Unread_count_skips_messages_from_closed_accounts()
        {
            Db.DirectMessages.Add(new DirectMessage { SenderId = _ali.Id, RecipientId = _ayse.Id, Body = "x" });
            Db.SaveChanges();
            var ayseMessages = new MessagesController(Db) { ControllerContext = As("ayse", "Teacher") };
            async Task<int> Unread()
            {
                var value = ((OkObjectResult)await ayseMessages.UnreadCount()).Value!;
                return (int)value.GetType().GetProperty("count")!.GetValue(value)!;
            }

            Assert.Equal(1, await Unread());
            _ali.Role = UserRoles.Deleted;
            Db.SaveChanges();
            Assert.Equal(0, await Unread());
        }

        [Fact]
        public async Task Admins_have_no_wallet_to_top_up()
        {
            Db.Users.Add(new User { Username = "boss", Email = "b@test", Role = "Admin" });
            Db.SaveChanges();
            var wallet = new WalletService(Db, new EnrollmentService(Db));
            var config = new ConfigurationBuilder().Build();
            var asAdmin = new WalletController(wallet, Db, config, new TestEnv("Development")) { ControllerContext = As("boss", "Admin") };
            var asStudent = new WalletController(wallet, Db, config, new TestEnv("Development")) { ControllerContext = As("ali") };

            Assert.Equal(403, Assert.IsType<ObjectResult>(await asAdmin.TopUp(new(50))).StatusCode);
            Assert.IsType<OkObjectResult>(await asStudent.TopUp(new(50)));
        }

        [Fact]
        public async Task A_video_lesson_needs_most_of_the_video_watched()
        {
            var course = new Course { Title = "C", Category = Cat("Genel"), MaxCapacity = 5 };
            Db.Courses.Add(course);
            Db.SaveChanges();
            Db.Enrollments.Add(new Enrollment { StudentId = _aliStudent.Id, CourseId = course.Id });
            var video = new Lesson { CourseId = course.Id, Title = "Video", VideoUrl = "https://example.test/v.mp4", Order = 1 };
            var text = new Lesson { CourseId = course.Id, Title = "Text", Order = 2 };
            Db.Lessons.AddRange(video, text);
            Db.SaveChanges();

            var lessons = new LessonsController(Db, new ConfigurationBuilder().Build(), null!, new EnrollmentService(Db)) { ControllerContext = As("ali") };
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(lessons.Complete(course.Id, video.Id, null)));
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(lessons.Complete(course.Id, video.Id, new CompleteLessonRequest { WatchedSeconds = 50, DurationSeconds = 100 })));
            Assert.IsType<OkObjectResult>(await Mapped.Run(lessons.Complete(course.Id, video.Id, new CompleteLessonRequest { WatchedSeconds = 86, DurationSeconds = 100 })));
            Assert.IsType<OkObjectResult>(await Mapped.Run(lessons.Complete(course.Id, text.Id, null)));
            // the player's measurement fills the unknown length once and does not overwrite it later
            await lessons.Complete(course.Id, video.Id, new CompleteLessonRequest { WatchedSeconds = 300, DurationSeconds = 300 });
            Assert.Equal(100, NewContext().Lessons.Single(l => l.Id == video.Id).DurationSeconds);
        }

        [Fact]
        public async Task The_dev_override_completes_a_video_lesson_only_in_development()
        {
            var course = new Course { Title = "C", Category = Cat("Genel"), MaxCapacity = 5 };
            Db.Courses.Add(course);
            Db.SaveChanges();
            Db.Enrollments.Add(new Enrollment { StudentId = _aliStudent.Id, CourseId = course.Id });
            var video = new Lesson { CourseId = course.Id, Title = "Video", VideoUrl = "https://example.test/v.mp4", Order = 1 };
            Db.Lessons.Add(video);
            Db.SaveChanges();

            var forced = new CompleteLessonRequest { DevOverride = true };
            LessonsController In(string environment) =>
                new(Db, new ConfigurationBuilder().Build(), new TestEnv(environment), new EnrollmentService(Db)) { ControllerContext = As("ali") };
            Assert.IsType<BadRequestObjectResult>(await Mapped.Run(In(Environments.Production).Complete(course.Id, video.Id, forced)));
            Assert.IsType<OkObjectResult>(await Mapped.Run(In(Environments.Development).Complete(course.Id, video.Id, forced)));
        }

        [Theory]
        [InlineData("Development", null, true)]
        [InlineData("Staging", null, false)]
        [InlineData("Staging", "true", true)]
        [InlineData("Production", "true", false)] // no setting turns fake money on in production
        public void Simulated_top_up_is_never_on_in_production(string environment, string? setting, bool expected)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Wallet:SimulatedTopUp"] = setting }).Build();
            Assert.Equal(expected, WalletController.SimulatedTopUpEnabled(config, new TestEnv(environment)));
        }

        [Theory]
        [InlineData("ali_2", true)]
        [InlineData("Ayşe.K", true)]
        [InlineData("ayse@test", false)] // someone's email as a username would clash at login
        [InlineData("a b", false)]
        [InlineData("ab", false)]
        [InlineData(" ali", false)]
        public void Usernames_are_short_plain_words(string username, bool ok) =>
            Assert.Equal(ok, AccountService.UsernameError(username) == null);

        [Theory]
        [InlineData(null, true)]
        [InlineData("/uploads/profile-pictures/a.png", true)]
        [InlineData("https://cdn.example.com/a.png", true)]
        [InlineData("data:image/png;base64,AAAA", true)]
        [InlineData("javascript:alert(1)", false)]
        [InlineData("http://tracker.example/pixel", false)]
        [InlineData("/uploads/../appsettings.json", false)]
        [InlineData("//evil.example/a.png", false)]
        public void Saved_media_urls_are_https_or_our_own_uploads(string? url, bool ok) =>
            Assert.Equal(ok, EdTechApi.Core.Constants.SafeUrl.IsAllowed(url, "/uploads/"));

        [Fact]
        public void An_embedded_image_has_a_size_cap()
        {
            var max = EdTechApi.Core.Constants.SafeUrl.MaxDataImageLength;
            Assert.True(EdTechApi.Core.Constants.SafeUrl.IsAllowed("data:image/png;base64," + new string('A', max - 22)));
            Assert.False(EdTechApi.Core.Constants.SafeUrl.IsAllowed("data:image/png;base64," + new string('A', max)));
        }

        private sealed class TestEnv(string name) : IWebHostEnvironment
        {
            public string EnvironmentName { get; set; } = name;
            public string ApplicationName { get; set; } = "test";
            public string WebRootPath { get; set; } = "";
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = "";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
