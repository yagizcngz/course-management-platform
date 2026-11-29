using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EdTechApi.API.Helpers;
using EdTechApi.API.Services;
using EdTechApi.Business.Services;
using EdTechApi.Core.DTOs;
using Microsoft.Extensions.Configuration;

namespace EdTechApi.Tests
{
    // The login token names the account by Id, carries the role and the password stamp, and passes the per-request check.
    public class TokenServiceTests : SqliteTest
    {
        [Fact]
        public async Task A_token_for_a_new_teacher_identifies_the_account_and_passes_the_request_check()
        {
            Cat("Müzik");
            Db.SaveChanges();
            var user = await new AccountService(Db).CreateAsync(
                new NewAccount(" Ece ", "Er", "ece", "ece@test.example", "Pass-2026", "Teacher", Ids("Müzik")));
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = new string('k', 32), ["Jwt:Issuer"] = "edtech", ["Jwt:Audience"] = "edtech-web"
            }).Build();

            var token = new JwtSecurityTokenHandler().ReadJwtToken(new TokenService(config).Issue(user));

            Assert.Equal(user.Id.ToString(), token.Subject);
            Assert.Equal(("Teacher", "Ece Er", "edtech"),
                (token.Claims.Single(c => c.Type == ClaimTypes.Role || c.Type == "role").Value,
                 token.Claims.Single(c => c.Type == ClaimTypes.Name || c.Type == "unique_name").Value, token.Issuer));
            Assert.Equal("Müzik", BranchOf(Db.Teachers.Single(t => t.UserId == user.Id).Id));

            // what Program.cs OnTokenValidated does with the validated token
            var principal = new ClaimsPrincipal(new ClaimsIdentity(token.Claims.Select(c => c.Type == "role" ? new Claim(ClaimTypes.Role, c.Value) : c), "jwt"));
            Assert.True(await principal.AttachCurrentUserAsync(Db));
            Assert.Equal("ece", principal.GetUsername());
        }
    }
}
