using EdTechApi.Core.Constants;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    // Row of deleted login account remains: wallet transactions (sales, teacher shares, refunds) are linked to it and
    // if row were deleted, revenue history in reports would also be lost. Username and email are cleared, login is disabled.
    // Non-financial transient data (lesson progress, pending applications, friendships, likes) is deleted immediately;
    // forum posts and sent private messages remain as they belong to the other party's history.
    // Persistence belongs to caller's SaveChanges: changes are written in the same transaction.
    public static class AccountRetirement
    {
        // Closes the login account behind a deleted student or teacher profile. Every profile on that account is
        // unlinked first (one account can hold both, e.g. a student who became a teacher), so none points at a closed account.
        public static async Task RetireAccountOfAsync(AppDbContext db, int? userId)
        {
            var user = userId == null ? null : await db.Users.FindAsync(userId.Value);
            if (user == null) return;
            foreach (var s in await db.Students.IgnoreQueryFilters().Where(s => s.UserId == user.Id).ToListAsync()) s.UserId = null;
            foreach (var t in await db.Teachers.IgnoreQueryFilters().Where(t => t.UserId == user.Id).ToListAsync()) t.UserId = null;
            await RetireAsync(db, user);
        }

        public static async Task RetireAsync(AppDbContext db, User user)
        {
            // queries read database state: caller clearing UserId in memory does not change the result
            var studentIds = await db.Students.IgnoreQueryFilters().Where(s => s.UserId == user.Id).Select(s => s.Id).ToListAsync();
            var teacherIds = await db.Teachers.IgnoreQueryFilters().Where(t => t.UserId == user.Id).Select(t => t.Id).ToListAsync();

            db.LessonCompletions.RemoveRange(await db.LessonCompletions.Where(c => studentIds.Contains(c.StudentId)).ToListAsync());
            db.CourseCompletions.RemoveRange(await db.CourseCompletions.Where(c => studentIds.Contains(c.StudentId)).ToListAsync());
            db.CourseRatings.RemoveRange(await db.CourseRatings.Where(r => studentIds.Contains(r.StudentId)).ToListAsync());
            db.BranchChangeRequests.RemoveRange(await db.BranchChangeRequests.Where(r => teacherIds.Contains(r.TeacherId) && r.Status == RequestStatus.Pending).ToListAsync());
            db.TeacherApplications.RemoveRange(await db.TeacherApplications.Where(a => a.UserId == user.Id && a.Status == RequestStatus.Pending).ToListAsync());
            db.TeachingRequests.RemoveRange(await db.TeachingRequests.Where(r => teacherIds.Contains(r.TeacherId) && r.Status == RequestStatus.Pending).ToListAsync());
            db.Friendships.RemoveRange(await db.Friendships.Where(f => f.RequesterId == user.Id || f.AddresseeId == user.Id).ToListAsync());
            db.ForumPostLikes.RemoveRange(await db.ForumPostLikes.Where(l => l.UserId == user.Id).ToListAsync());

            user.Username = $"deleted-{user.Id}-{Guid.NewGuid():N}";
            user.Email = $"{user.Username}@deleted.invalid";
            user.Password = string.Empty;
            user.Role = UserRoles.Deleted;
            user.AboutMe = null;
            user.ProfilePictureUrl = null;
            user.IsProfilePublic = false;
            user.FeaturedBadges = null;
            user.DeletedAt = DateTime.UtcNow;
        }
    }
}
