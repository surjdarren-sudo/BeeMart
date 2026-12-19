using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Asp.Versioning;
using BeeMart.Api.Dtos;
using BeeMart.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace BeeMart.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _config;
    private readonly IPasswordHasher<MsUser> _hasher;

    public AuthController(AppDbContext context, IConfiguration config, IPasswordHasher<MsUser> hasher)
    {
        _context = context;
        _config = config;
        _hasher = hasher;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginDto req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) ||
            string.IsNullOrWhiteSpace(req.Password) ||
            string.IsNullOrWhiteSpace(req.Role))
        {
            return BadRequest(new { message = "Username dan Password wajib diisi." });
        }

        var username = req.Username.Trim();

        var user = await _context.MsUsers.FirstOrDefaultAsync(u =>
            u.Stsrc && u.Username == username && u.Role == req.Role);

        if (user == null ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password)
                == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new { message = "Invalid login" });
        }

        var expires = DateTime.UtcNow.AddMinutes(120);
        return Ok(new LoginResponseDto
        {
            Token = GenerateJwtToken(user, expires),
            ExpiresAt = expires,
            IdUser = user.IdUser,
            Username = user.Username,
            FullName = user.FullName,
            Role = user.Role
        });
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterDto req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) ||
            string.IsNullOrWhiteSpace(req.FullName) ||
            string.IsNullOrWhiteSpace(req.Password) ||
            string.IsNullOrWhiteSpace(req.RePassword))
        {
            return BadRequest(new { message = "Username, Full Name, Password & Re-Password harus diisi" });
        }

        if (req.Password != req.RePassword)
        {
            return BadRequest(new { message = "Password dan Re-Password tidak cocok." });
        }

        if (req.Role != Roles.Admin && req.Role != Roles.Cashier)
        {
            return BadRequest(new { message = "Role tidak valid." });
        }

        var username = req.Username.Trim();

        bool exists = await _context.MsUsers.AnyAsync(u => u.Username == username);
        if (exists)
        {
            return BadRequest(new { message = "username has already exists" });
        }

        
        var rng = new Random();
        string newId;
        do
        {
            newId = rng.Next(10000, 100000).ToString();
        } while (await _context.MsUsers.AnyAsync(u => u.IdUser == newId));

        var user = new MsUser
        {
            IdUser = newId,
            Username = username,
            FullName = req.FullName.Trim(),
            Role = req.Role,
            Stsrc = true,
            Datein = DateTime.Now,
            Userin = newId
        };
        user.PasswordHash = _hasher.HashPassword(user, req.Password);

        _context.MsUsers.Add(user);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Registrasi berhasil. Silakan login." });
    }

    private string GenerateJwtToken(MsUser user, DateTime expiresUtc)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim("IdUser", user.IdUser),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim("FullName", user.FullName),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: expiresUtc,
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}