using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class JwtService
{
    private readonly IConfiguration _config;
    private readonly WmsDbContext _db;

    public JwtService(IConfiguration config, WmsDbContext db)
    {
        _config = config;
        _db = db;
    }

    public string CreateAccessToken(User user)
    {
        var secret = _config["Jwt:SecretKey"] ?? throw new InvalidOperationException("Jwt:SecretKey missing");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var minutes = int.TryParse(_config["Jwt:AccessTokenMinutes"], out var m) ? m : 30;

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim("username", user.Username),
            new Claim("role", user.Role),
            new Claim("is_superuser", user.IsSuperuser ? "true" : "false"),
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: creds
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<string> CreateRefreshTokenAsync(User user)
    {
        var days = int.TryParse(_config["Jwt:RefreshTokenDays"], out var d) ? d : 1;
        var tokenStr = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
            .Replace("+", "-").Replace("/", "_").TrimEnd('=');

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = tokenStr,
            ExpiresAt = DateTime.UtcNow.AddDays(days),
            IsRevoked = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return tokenStr;
    }

    public async Task<(string Access, string Refresh)?> RotateRefreshTokenAsync(string refreshToken)
    {
        var existing = await _db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Token == refreshToken);

        if (existing is null || existing.IsRevoked || existing.ExpiresAt <= DateTime.UtcNow || !existing.User.IsActive)
            return null;

        existing.IsRevoked = true;
        var newAccess = CreateAccessToken(existing.User);
        var newRefresh = await CreateRefreshTokenAsync(existing.User);
        return (newAccess, newRefresh);
    }

    public async Task RevokeRefreshTokenAsync(string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var existing = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.Token == refreshToken);
        if (existing is not null && !existing.IsRevoked)
        {
            existing.IsRevoked = true;
            await _db.SaveChangesAsync();
        }
    }
}
