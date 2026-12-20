using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using income_verifier.DTOs.AppUser;
using income_verifier.Examples.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using income_verifier.Models;
using income_verifier.Repositories.Interfaces;
using Swashbuckle.AspNetCore.Filters;

namespace income_verifier.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(
    IConfiguration config,
    IUserRepository users,
    IPasswordHasher<User> passwordHasher
) : ControllerBase
{
    
    [HttpPost("login")]
    [SwaggerRequestExample(typeof(LoginRequestDto), typeof(LoginRequestDtoExample))]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto dto)
    {
        var user = await users.GetByUsernameAsync(dto.Username);
        if (user == null)
            return Unauthorized();

        var verificationResult = passwordHasher.VerifyHashedPassword(user, user.Password, dto.Password);
        if (verificationResult == PasswordVerificationResult.Failed)
            return Unauthorized();

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.IsAdmin ? "Admin" : "User")
        };

        var jwtKey = config["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwtIssuer = config["Jwt:Issuer"] ?? "income-verifier-app";
        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtIssuer,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: creds
        );

        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token)
        });
    }

    [HttpPost("register")]
    [SwaggerRequestExample(typeof(RegisterRequestDto), typeof(RegisterRequestDtoExample))]
    public async Task<IActionResult> Register([FromBody] RegisterRequestDto dto)
    {
        var exists = await users.GetByUsernameAsync(dto.Username);
        if (exists != null)
            return Conflict("Username already exists");

        var user = new User
        {
            Username = dto.Username,
            IsAdmin = dto.IsAdmin
        };
        user.Password = passwordHasher.HashPassword(user, dto.Password);

        await users.AddAsync(user);
        return Ok("Registered successfully!");
    }
}
