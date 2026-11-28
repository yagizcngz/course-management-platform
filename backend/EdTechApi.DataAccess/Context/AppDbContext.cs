using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.DataAccess.Context
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Student> Students { get; set; }
        public DbSet<Course> Courses { get; set; }
        public DbSet<Enrollment> Enrollments { get; set; }
        
        // Users table
        public DbSet<User> Users { get; set; } 

        // Teachers table
        public DbSet<Teacher> Teachers { get; set; }

        public DbSet<SystemSetting> SystemSettings { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Announcement> Announcements { get; set; }
        public DbSet<TeachingRequest> TeachingRequests { get; set; }
        public DbSet<SupportRequest> SupportRequests { get; set; }
        public DbSet<WalletTransaction> WalletTransactions { get; set; }
        public DbSet<Lesson> Lessons { get; set; }
        public DbSet<TeacherApplication> TeacherApplications { get; set; }
        public DbSet<LessonCompletion> LessonCompletions { get; set; }
        public DbSet<CourseCompletion> CourseCompletions { get; set; }
        public DbSet<CourseRating> CourseRatings { get; set; }
        public DbSet<BranchChangeRequest> BranchChangeRequests { get; set; }
        public DbSet<ForumThread> ForumThreads { get; set; }
        public DbSet<ForumPost> ForumPosts { get; set; }
        public DbSet<ForumPostLike> ForumPostLikes { get; set; }
        public DbSet<Friendship> Friendships { get; set; }
        public DbSet<DirectMessage> DirectMessages { get; set; }

        // All dates are written in UTC (DateTime.UtcNow) but SQL Server datetime2 does not store kind info; read value
        // becomes Unspecified, and when serialized to JSON without "Z" the browser assumes local time (a 3-hour shift in Turkey). Marked as UTC when reading.
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }

        private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
            v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // 1. Student numbers are never reused: the unique index covers soft-deleted students too, and
            //    StudentService checks against them (IgnoreQueryFilters) so a taken number is a 409, not a 500.
            modelBuilder.Entity<Student>()
                .HasIndex(s => s.StudentNumber)
                .IsUnique();

            // 2. Soft-delete global query filters: rows with IsDeleted=true
            //    are automatically hidden in normal queries (GetAll, FindAsync, etc.).
            //    IgnoreQueryFilters() is used in services to view "Silinenleri".
            modelBuilder.Entity<Student>().HasQueryFilter(s => !s.IsDeleted);
            modelBuilder.Entity<Course>().HasQueryFilter(c => !c.IsDeleted);
            modelBuilder.Entity<Enrollment>().HasQueryFilter(e => !e.IsDeleted);
            modelBuilder.Entity<Teacher>().HasQueryFilter(t => !t.IsDeleted);
            modelBuilder.Entity<Lesson>().HasQueryFilter(l => !l.IsDeleted);

            modelBuilder.Entity<SystemSetting>().HasIndex(s => s.SettingKey).IsUnique();
            // instructor is added with empty number first, number is written after ID: null values are not indexed
            modelBuilder.Entity<Teacher>().HasIndex(t => t.TeacherNumber).IsUnique().HasFilter("[TeacherNumber] <> ''");
            modelBuilder.Entity<Course>().Property(c => c.Price).HasPrecision(18, 2);
            // CourseValidator allows 200; Description (20000) and ImageUrl (data: images) stay nvarchar(max)
            modelBuilder.Entity<Course>().Property(c => c.Title).HasMaxLength(200);
            // CategoryRequestValidator.MaxNameLength; names are sorted and compared in many queries
            modelBuilder.Entity<Category>().Property(c => c.Name).HasMaxLength(100);
            modelBuilder.Entity<Enrollment>().Property(e => e.Status).HasMaxLength(16);
            modelBuilder.Entity<Enrollment>().Property(e => e.Grade).HasPrecision(18, 2);

            modelBuilder.Entity<User>().Property(u => u.Balance).HasPrecision(18, 2);
            // 3-30 characters when chosen; a closed account gets "deleted-{id}-{guid}" (about 50)
            modelBuilder.Entity<User>().Property(u => u.Username).HasMaxLength(64);
            modelBuilder.Entity<User>().Property(u => u.Email).HasMaxLength(EmailRule.MaxLength);
            modelBuilder.Entity<Student>().Property(s => s.Email).HasMaxLength(EmailRule.MaxLength);
            modelBuilder.Entity<Teacher>().Property(t => t.Email).HasMaxLength(EmailRule.MaxLength);
            modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
            modelBuilder.Entity<User>().HasIndex(u => u.Role);
            modelBuilder.Entity<User>().Property(u => u.FeaturedBadges).HasMaxLength(400);
            modelBuilder.Entity<WalletTransaction>().Property(t => t.Amount).HasPrecision(18, 2);
            modelBuilder.Entity<WalletTransaction>().HasIndex(t => new { t.UserId, t.CreatedAt });
            // course sales and refunds (reports, teacher analytics) are looked up by course
            modelBuilder.Entity<WalletTransaction>().HasIndex(t => t.CourseId);
            modelBuilder.Entity<WalletTransaction>().Property(t => t.Reference).HasMaxLength(100);
            modelBuilder.Entity<WalletTransaction>()
                .HasIndex(t => new { t.UserId, t.Reference })
                .IsUnique()
                .HasFilter("[Reference] IS NOT NULL");
            // a purchase has at most one refund, one teacher share, and one share reversal: of two concurrent refund
            // requests, the second is rejected in the database (balance does not increase twice)
            modelBuilder.Entity<WalletTransaction>()
                .HasIndex(t => new { t.RelatedTransactionId, t.Type })
                .IsUnique()
                .HasFilter("[RelatedTransactionId] IS NOT NULL");

            // Only one active enrollment per student for the same course (excluding soft-deleted ones)
            modelBuilder.Entity<Enrollment>()
                .HasIndex(e => new { e.StudentId, e.CourseId })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");

            // A lesson is completed once per student
            modelBuilder.Entity<LessonCompletion>().HasIndex(c => new { c.StudentId, c.LessonId }).IsUnique();
            modelBuilder.Entity<LessonCompletion>().HasOne<Student>().WithMany().HasForeignKey(c => c.StudentId);

            // Completed course is counted once per student; no FK to Course, record remains even if course is hard-deleted
            modelBuilder.Entity<CourseCompletion>().HasIndex(c => new { c.StudentId, c.CourseId }).IsUnique();
            modelBuilder.Entity<CourseCompletion>().HasOne<Student>().WithMany().HasForeignKey(c => c.StudentId);

            // 3. Course - Teacher relationship (Course.TeacherId nullable FK):
            //    If a teacher is deleted (via hard-delete), TeacherId of associated courses
            //    is automatically set to null; course record is unaffected.
            modelBuilder.Entity<CourseRating>().HasIndex(r => new { r.StudentId, r.CourseId }).IsUnique();
            modelBuilder.Entity<CourseRating>().HasIndex(r => r.CourseId);
            modelBuilder.Entity<CourseRating>().HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<CourseRating>().HasOne<Course>().WithMany().HasForeignKey(r => r.CourseId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<CourseRating>().ToTable(t => t.HasCheckConstraint("CK_CourseRatings_Stars", "[Stars] BETWEEN 1 AND 5"));

            modelBuilder.Entity<BranchChangeRequest>().Property(r => r.RequestedCategoryIds).HasMaxLength(400);
            modelBuilder.Entity<BranchChangeRequest>().Property(r => r.CurrentCategoryIds).HasMaxLength(400);
            modelBuilder.Entity<TeacherApplication>().Property(a => a.CategoryIds).HasMaxLength(400);
            modelBuilder.Entity<BranchChangeRequest>().Property(r => r.Status).HasMaxLength(16);
            modelBuilder.Entity<BranchChangeRequest>().HasIndex(r => new { r.Status, r.CreatedAt });
            modelBuilder.Entity<BranchChangeRequest>().HasOne(r => r.Teacher).WithMany().HasForeignKey(r => r.TeacherId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Course>()
                .HasOne(c => c.Teacher)
                .WithMany(t => t.Courses)
                .HasForeignKey(c => c.TeacherId)
                .OnDelete(DeleteBehavior.SetNull);

            // A category in use by a course (deleted ones included) cannot be removed; CategoryService says why first.
            modelBuilder.Entity<Course>()
                .HasOne(c => c.Category)
                .WithMany()
                .HasForeignKey(c => c.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Teacher branches: removing a teacher or a category removes only the link rows.
            modelBuilder.Entity<Teacher>()
                .HasMany(t => t.Categories)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>("TeacherCategories",
                    r => r.HasOne<Category>().WithMany().HasForeignKey("CategoryId"),
                    l => l.HasOne<Teacher>().WithMany().HasForeignKey("TeacherId"));

            // Community: none of the FKs pointing to user cascade delete (SQL Server rejects multiple cascade paths);
            // permanent cleanup (SoftDeleteCleanupService) purges these rows itself
            modelBuilder.Entity<ForumThread>().Property(t => t.Title).HasMaxLength(160);
            modelBuilder.Entity<ForumThread>().Property(t => t.Topic).HasMaxLength(32);
            modelBuilder.Entity<ForumThread>().HasIndex(t => new { t.Topic, t.LastActivityAt });
            modelBuilder.Entity<ForumThread>().HasOne(t => t.Author).WithMany().HasForeignKey(t => t.AuthorId).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<ForumPost>().Property(p => p.Body).HasMaxLength(4000);
            modelBuilder.Entity<ForumPost>().HasOne(p => p.Thread).WithMany(t => t.Posts).HasForeignKey(p => p.ThreadId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ForumPost>().HasOne(p => p.Author).WithMany().HasForeignKey(p => p.AuthorId).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<ForumPostLike>().HasKey(l => new { l.PostId, l.UserId });
            modelBuilder.Entity<ForumPostLike>().HasOne<ForumPost>().WithMany(p => p.Likes).HasForeignKey(l => l.PostId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ForumPostLike>().HasOne<User>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Friendship>().HasIndex(f => new { f.RequesterId, f.AddresseeId }).IsUnique();
            modelBuilder.Entity<Friendship>().HasIndex(f => f.AddresseeId);
            modelBuilder.Entity<Friendship>().Property(f => f.Status).HasMaxLength(16);
            modelBuilder.Entity<Friendship>().HasOne(f => f.Requester).WithMany().HasForeignKey(f => f.RequesterId).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<Friendship>().HasOne(f => f.Addressee).WithMany().HasForeignKey(f => f.AddresseeId).OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<DirectMessage>().Property(m => m.Body).HasMaxLength(2000);
            modelBuilder.Entity<DirectMessage>().HasIndex(m => new { m.SenderId, m.RecipientId, m.CreatedAt });
            modelBuilder.Entity<DirectMessage>().HasIndex(m => new { m.RecipientId, m.ReadAt });
            modelBuilder.Entity<DirectMessage>().HasOne<User>().WithMany().HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<DirectMessage>().HasOne<User>().WithMany().HasForeignKey(m => m.RecipientId).OnDelete(DeleteBehavior.NoAction);

            // NOTE: Previously there was an "admin" seed
            // user here, but because BCrypt generates a different salt/hash on each call
            // (non-deterministic), it broke EF Core's migration diffing and
            // caused the "PendingModelChangesWarning" error. Values in HasData
            // must be static. In any case, the "superadmin" account via /api/auth/register
            // is created normally and stored properly hashed in the database,
            // so there is no need for the seed here — removed.

            base.OnModelCreating(modelBuilder);
        }
    }
}