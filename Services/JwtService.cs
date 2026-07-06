using Microsoft.IdentityModel.Tokens;
using SecureFileEncryption.API.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SecureFileEncryption.API.Services
{
    public class JwtService
    {
        private readonly IConfiguration _configuration;

        public JwtService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string GenerateToken(User user, int? sessionId = null)
        {
            var roleName = user.Role?.RoleName ?? string.Empty;
            var departmentName = user.Department?.DepartmentName ?? string.Empty;

            var claims = new List<Claim>
            {
                
                new Claim(ClaimTypes.NameIdentifier,
                    user.Id.ToString()),

                new Claim(ClaimTypes.Email,
                    user.Email),

                new Claim(ClaimTypes.Name,
                    user.FullName),

                new Claim(ClaimTypes.Role,
                    roleName),

                new Claim("UserId",
                    user.Id.ToString()),

                new Claim("Role",
                    roleName),

                new Claim("Department",
                    departmentName)
            };

            if (sessionId != null)
            {
                claims.Add(new Claim("SessionId", sessionId.Value.ToString()));
            }


            var key = new SymmetricSecurityKey(
                   Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
                
            
            var credentials = 
                new SigningCredentials(key,
                    SecurityAlgorithms.HmacSha256);

            var token = 
                new JwtSecurityToken(
                    issuer: _configuration["Jwt:Issuer"],
                    audience: _configuration["Jwt:Audience"],
                    claims: claims,
                    expires: DateTime.UtcNow.AddDays(1),
                    signingCredentials: credentials);
                
            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }
    }

}
