using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using EdTechApi.API.Helpers;
using EdTechApi.Core.Entities;
using Microsoft.IdentityModel.Tokens;

namespace EdTechApi.API.Services
{
    // Signs the login JWT with Jwt:Key; Program.cs validates it with the same issuer, audience and key
    public class TokenService
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(180);

        private readonly IConfiguration _configuration;

        public TokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string Issue(User user)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                // identity is the immutable Id; username is carried only for display in the UI
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimsPrincipalExtensions.DisplayUsernameClaim, user.Username),
                new Claim(ClaimsPrincipalExtensions.SecurityStampClaim, ClaimsPrincipalExtensions.SecurityStamp(user.Password)),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}".Trim()),
                new Claim(ClaimTypes.Email, user.Email ?? ""),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.Add(Lifetime),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
