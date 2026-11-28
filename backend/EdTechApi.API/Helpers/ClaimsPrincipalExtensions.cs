using EdTechApi.Core.Constants;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.Business.Services;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.API.Helpers
{
    // For [Authorize(Roles = ...)]: any spelling of admin is treated the same as IsAdmin()
    public static class RoleNames
    {
        public const string Admins = UserRoles.Admin + "," + UserRoles.SuperAdmin + ",superadmin";
        public const string AdminsAndTeachers = Admins + "," + UserRoles.Teacher;
    }

    public static class ClaimsPrincipalExtensions
    {
        // Token identity is the immutable user Id (sub). Username can change and a released name can
        // transfer to another account; therefore, the name in the token is never read for identity.
        public const string UsernameClaim = "edtech:db_username"; // OnTokenValidated adds it from the database
        public const string DisplayUsernameClaim = "username";    // only for display in the UI
        public const string SecurityStampClaim = "sst";

        // Stamp derived from password hash: when password changes, old tokens become invalid (a stolen token
        // cannot be used after password is changed). The hash itself does not go into the token.
        public static string SecurityStamp(string passwordHash) =>
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(passwordHash)))[..16];

        public static int? GetUserId(this ClaimsPrincipal user) =>
            int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value,
                out var id) ? id : null;

        // Current username corresponding to Id (from database on each request)
        public static string? GetUsername(this ClaimsPrincipal user) => user.FindFirst(UsernameClaim)?.Value;

        // After token is validated (Program.cs OnTokenValidated): account is found by Id, its role matches token and
        // is not closed, password must not have changed since token was issued; current username is added to principal. Old token format sub was username:
        // Token without "username" claim is rejected, otherwise old token of user "42" would be treated as account 42.
        public static async Task<bool> AttachCurrentUserAsync(this ClaimsPrincipal principal, AppDbContext db)
        {
            var userId = principal.GetUserId();
            var role = principal.FindFirst(ClaimTypes.Role)?.Value;
            var stamp = principal.FindFirst(SecurityStampClaim)?.Value;
            if (userId == null || role == null || stamp == null || principal.FindFirst(DisplayUsernameClaim) == null) return false;
            var user = await db.Users
                .Where(u => u.Id == userId && u.Role == role && u.Role != UserRoles.Deleted)
                .Select(u => new { u.Username, u.Password }).FirstOrDefaultAsync();
            if (user == null || SecurityStamp(user.Password) != stamp || principal.Identity is not ClaimsIdentity identity) return false;
            identity.AddClaim(new Claim(UsernameClaim, user.Username));
            return true;
        }

        public static bool IsAdmin(this ClaimsPrincipal user) =>
            user.FindAll(ClaimTypes.Role).Any(c => UserRoles.IsAdmin(c.Value));
    }
}
