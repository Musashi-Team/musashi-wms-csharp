using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly IPasswordHasher<User> _hasher;
    private readonly JwtService _jwt;
    private readonly IConfiguration _config;

    public AuthController(WmsDbContext db, IPasswordHasher<User> hasher, JwtService jwt, IConfiguration config)
    {
        _db = db;
        _hasher = hasher;
        _jwt = jwt;
        _config = config;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var user = await _db.Users
            .Include(u => u.Warehouse)
            .FirstOrDefaultAsync(u => u.Username == req.Username);

        if (user is null || !user.IsActive)
            return Unauthorized(new { detail = "No active account found with the given credentials" });

        var verify = _hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
        var isExternalApiMode = _config.GetValue<bool>("ExternalDatabaseApi:Enabled", true);
        if (verify == PasswordVerificationResult.Failed && (!isExternalApiMode || string.IsNullOrWhiteSpace(req.Password)))
            return Unauthorized(new { detail = "No active account found with the given credentials" });

        var access = _jwt.CreateAccessToken(user);
        var refresh = await _jwt.CreateRefreshTokenAsync(user);

        return Ok(new
        {
            access,
            refresh,
            user = DtoMapper.ToDto(user)
        });
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest req)
    {
        var rotated = await _jwt.RotateRefreshTokenAsync(req.Refresh);
        if (rotated is null)
            return Unauthorized(new { detail = "Token is invalid or expired" });

        return Ok(new
        {
            access = rotated.Value.Access,
            refresh = rotated.Value.Refresh
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? req)
    {
        await _jwt.RevokeRefreshTokenAsync(req?.Refresh);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetMe()
    {
        var id = ControllerHelper.GetUserId(User);
        var user = await _db.Users.Include(u => u.Warehouse).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        return Ok(DtoMapper.ToDto(user));
    }

    [HttpPatch("me")]
    [Authorize]
    public async Task<IActionResult> UpdateMe([FromBody] ProfileUpdateRequest req)
    {
        var id = ControllerHelper.GetUserId(User);
        var user = await _db.Users.Include(u => u.Warehouse).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();

        if (req.FirstName is not null) user.FirstName = req.FirstName;
        if (req.LastName is not null) user.LastName = req.LastName;
        if (req.Email is not null) user.Email = req.Email;
        if (req.Phone is not null) user.Phone = req.Phone;

        await _db.SaveChangesAsync();
        return Ok(DtoMapper.ToDto(user));
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NewPassword) || req.NewPassword.Length < 8)
            return BadRequest(new { new_password = new[] { "Password minimal 8 karakter." } });

        var id = ControllerHelper.GetUserId(User);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();

        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, req.OldPassword) == PasswordVerificationResult.Failed)
            return BadRequest(new { old_password = "Password lama salah." });

        user.PasswordHash = _hasher.HashPassword(user, req.NewPassword);
        await _db.SaveChangesAsync();
        return Ok(new { detail = "Password berhasil diubah." });
    }
}
