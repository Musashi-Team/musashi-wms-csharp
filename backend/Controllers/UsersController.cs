using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/users")]
[RolePermission(Roles.SuperAdmin)]
public class UsersController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly IPasswordHasher<User> _hasher;

    public UsersController(WmsDbContext db, IPasswordHasher<User> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? role,
        [FromQuery(Name = "is_active")] bool? isActive,
        [FromQuery] int? warehouse,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.Users.Include(u => u.Warehouse).AsQueryable();

        if (!string.IsNullOrWhiteSpace(role)) q = q.Where(u => u.Role == role);
        if (isActive.HasValue) q = q.Where(u => u.IsActive == isActive.Value);
        if (warehouse.HasValue) q = q.Where(u => u.WarehouseId == warehouse.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(u => u.Username.ToLower().Contains(s)
                || u.FirstName.ToLower().Contains(s)
                || u.LastName.ToLower().Contains(s)
                || u.Email.ToLower().Contains(s));
        }

        q = ordering switch
        {
            "username" => q.OrderBy(u => u.Username),
            "-username" => q.OrderByDescending(u => u.Username),
            "first_name" => q.OrderBy(u => u.FirstName),
            "-first_name" => q.OrderByDescending(u => u.FirstName),
            "date_joined" => q.OrderBy(u => u.DateJoined),
            "-date_joined" => q.OrderByDescending(u => u.DateJoined),
            _ => q.OrderBy(u => u.FirstName).ThenBy(u => u.Username)
        };

        var projected = q.Select(u => DtoMapper.ToDto(u));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var user = await _db.Users.Include(u => u.Warehouse).FirstOrDefaultAsync(u => u.Id == id);
        return user is null ? NotFound() : Ok(DtoMapper.ToDto(user));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UserWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username))
            return BadRequest(new { username = new[] { "Username wajib diisi." } });
        if (!string.IsNullOrWhiteSpace(req.Role) && !Roles.AllRoles.Contains(req.Role))
            return BadRequest(new { role = new[] { "Role tidak tersedia." } });
        if (string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { password = "Password wajib diisi." });
        if (req.Password.Length < 8)
            return BadRequest(new { password = new[] { "Password minimal 8 karakter." } });
        if (await _db.Users.AnyAsync(u => u.Username == req.Username))
            return BadRequest(new { username = new[] { "Username sudah digunakan." } });

        var user = new User
        {
            Username = req.Username.Trim(),
            Email = req.Email ?? string.Empty,
            FirstName = req.FirstName ?? string.Empty,
            LastName = req.LastName ?? string.Empty,
            Role = req.Role ?? Roles.WarehouseStaff,
            Phone = req.Phone ?? string.Empty,
            WarehouseId = req.Warehouse,
            IsActive = req.IsActive ?? true,
            DateJoined = DateTime.UtcNow
        };
        user.PasswordHash = _hasher.HashPassword(user, req.Password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        await _db.Entry(user).Reference(u => u.Warehouse).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(user));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UserWriteRequest req)
    {
        var user = await _db.Users.Include(u => u.Warehouse).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.Role) && !Roles.AllRoles.Contains(req.Role))
            return BadRequest(new { role = new[] { "Role tidak tersedia." } });

        if (!string.IsNullOrWhiteSpace(req.Username) && req.Username != user.Username)
        {
            if (await _db.Users.AnyAsync(u => u.Username == req.Username && u.Id != id))
                return BadRequest(new { username = new[] { "Username sudah digunakan." } });
            user.Username = req.Username.Trim();
        }
        if (req.Email is not null) user.Email = req.Email;
        if (req.FirstName is not null) user.FirstName = req.FirstName;
        if (req.LastName is not null) user.LastName = req.LastName;
        if (req.Role is not null) user.Role = req.Role;
        if (req.Phone is not null) user.Phone = req.Phone;
        if (req.Warehouse.HasValue || HttpMethods.IsPut(Request.Method)) user.WarehouseId = req.Warehouse;
        if (req.IsActive.HasValue) user.IsActive = req.IsActive.Value;
        if (!string.IsNullOrEmpty(req.Password))
        {
            if (req.Password.Length < 8)
                return BadRequest(new { password = new[] { "Password minimal 8 karakter." } });
            user.PasswordHash = _hasher.HashPassword(user, req.Password);
        }

        await _db.SaveChangesAsync();
        await _db.Entry(user).Reference(u => u.Warehouse).LoadAsync();
        return Ok(DtoMapper.ToDto(user));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (id == ControllerHelper.GetUserId(User))
            return BadRequest(new { detail = "Anda tidak dapat menghapus akun sendiri." });

        var user = await _db.Users.FindAsync(id);
        if (user is null) return NotFound();
        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
