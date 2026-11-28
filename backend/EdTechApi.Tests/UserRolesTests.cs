using System.Security.Claims;
using EdTechApi.API.Helpers;
using EdTechApi.Core.Constants;

namespace EdTechApi.Tests
{
    // Stored roles differ in case in older rows; every check must treat them the same.
    public class UserRolesTests
    {
        [Theory]
        [InlineData("Admin", true, false)]
        [InlineData("superadmin", true, false)]
        [InlineData("User", false, true)]
        [InlineData("student", false, true)]
        [InlineData("teacher", false, true)]
        [InlineData("Deleted", false, false)]
        public void Role_checks_ignore_case(string role, bool admin, bool participant)
        {
            Assert.Equal((admin, participant), (UserRoles.IsAdmin(role), UserRoles.IsParticipant(role)));
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));
            Assert.Equal(admin, principal.IsAdmin());
        }
    }
}
