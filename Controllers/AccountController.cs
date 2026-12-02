using IdentityModel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using PairExpensesAPI.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PairExpensesAPI.Data;
using PairXpensesAPI;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace PairExpensesAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public partial class AccountController : ControllerBase
    {
        private readonly IConfiguration _config;
        private readonly DataContext _context;
        private readonly ILogger<AccountController> _logger;
        private readonly IPasswordHasher<User> _passwordHasher;

       

        public AccountController(IConfiguration config, DataContext context, ILogger<AccountController> logger, IPasswordHasher<User> passwordHasher)
        {
            _config = config;
            _context = context;
            _logger = logger;
            _passwordHasher = passwordHasher;
        }

        public class LoginModel
        {
            public string? Username { get; set; }
            public string? Password { get; set; }
        }

        [HttpPost("Login")]
        [EnableRateLimiting("account-login")]
        public IActionResult Login([FromBody] LoginModel model)
        {
            _logger.LogInformation("Login request");
            if (model == null)
            {
                return BadRequest("Invalid request payload");
            }
            else
            {
                var user = Authenticate(model.Username, model.Password);
                if (user is not null)
                {
                    var token = GenerateJwt(user);
                    _logger.LogInformation("Login success");
                    return Ok(token);
                }
            }


            _logger.LogInformation("Login failed");
            return NotFound("User not found");
        }


        private User? Authenticate(string? username, string? password)
        {
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password)) return null;

            var normalizedUsername = username.ToLower();
            var user = _context.Users.AsNoTracking()
                .FirstOrDefault(user => user.Password != null && user.Username != null && user.Username.ToLower() == normalizedUsername);
            if (user?.Password is not string storedHash || !storedHash.StartsWith(PasswordMigration.HashPrefix, StringComparison.Ordinal))
                return null;

            return _passwordHasher.VerifyHashedPassword(user, storedHash[PasswordMigration.HashPrefix.Length..], password)
                == PasswordVerificationResult.Failed ? null : user;
        }
        private string GenerateJwt(User user)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            // Crear los claims
            var claims = new[]
            {
             new Claim(JwtClaimTypes.Subject, user.Username),
             new Claim(JwtClaimTypes.Name, user.Name),
             new Claim(JwtClaimTypes.Role, user.PairRole),
         };


            // Crear el token

            var token = new JwtSecurityToken(
                _config["Jwt:Issuer"],
                _config["Jwt:Audience"],
                claims,
                expires: DateTime.Now.AddMinutes(20),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

    }
}
