using System.Linq.Expressions;
using System.Security.Claims;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Helpers
{
    // Shared parts of forum, friendships, and messaging
    public static class CommunityHelpers
    {
        // account existence and role are checked in OnTokenValidated (Program.cs)
        public static Task<int?> CurrentUserIdAsync(this AppDbContext db, ClaimsPrincipal principal) =>
            Task.FromResult(principal.GetUserId());

        // Compact profile card: author in forum, peer in messages
        public record UserCard(int Id, string Username, string FirstName, string LastName, string Role, string? ProfilePictureUrl);

        public static readonly Expression<Func<User, UserCard>> ToCard =
            u => new UserCard(u.Id, u.Username, u.FirstName, u.LastName, u.Role, u.ProfilePictureUrl);
    }
}
