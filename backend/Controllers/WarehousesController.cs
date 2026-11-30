using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/warehouses")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
public class WarehousesController : ControllerBase
{
    private readonly WmsDbContext _db;

    public WarehousesController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery(Name = "is_active")] bool? isActive, [FromQuery] string? search)
    {
        var q = _db.Warehouses.Include(w => w.Zones).AsQueryable();
        if (isActive.HasValue) q = q.Where(w => w.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(w => w.Name.ToLower().Contains(s) || w.Code.ToLower().Contains(s));
        }
        var projected = q.OrderBy(w => w.Name).Select(w => DtoMapper.ToDto(w));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var w = await _db.Warehouses.Include(x => x.Zones).FirstOrDefaultAsync(x => x.Id == id);
        return w is null ? NotFound() : Ok(DtoMapper.ToDto(w));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] WarehouseWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Code))
            return BadRequest(new { detail = "Nama dan kode warehouse wajib diisi." });
        if (await _db.Warehouses.AnyAsync(w => w.Code == req.Code))
            return BadRequest(new { code = new[] { "Kode warehouse sudah dipakai." } });

        var wh = new Warehouse
        {
            Name = req.Name.Trim(),
            Code = req.Code.Trim(),
            Address = req.Address ?? string.Empty,
            IsActive = req.IsActive ?? true,
            CreatedAt = DateTime.UtcNow
        };
        _db.Warehouses.Add(wh);
        await _db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(wh));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] WarehouseWriteRequest req)
    {
        var wh = await _db.Warehouses.Include(w => w.Zones).FirstOrDefaultAsync(w => w.Id == id);
        if (wh is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.Code) && req.Code != wh.Code)
        {
            if (await _db.Warehouses.AnyAsync(w => w.Code == req.Code && w.Id != id))
                return BadRequest(new { code = new[] { "Kode warehouse sudah dipakai." } });
            wh.Code = req.Code.Trim();
        }
        if (req.Name is not null) wh.Name = req.Name.Trim();
        if (req.Address is not null) wh.Address = req.Address;
        if (req.IsActive.HasValue) wh.IsActive = req.IsActive.Value;

        await _db.SaveChangesAsync();
        return Ok(DtoMapper.ToDto(wh));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var wh = await _db.Warehouses.FindAsync(id);
        if (wh is null) return NotFound();
        _db.Warehouses.Remove(wh);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

[ApiController]
[Route("api/zones")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
public class ZonesController : ControllerBase
{
    private readonly WmsDbContext _db;

    public ZonesController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? warehouse, [FromQuery] string? search)
    {
        var q = _db.WarehouseZones.Include(z => z.Warehouse).AsQueryable();
        if (warehouse.HasValue) q = q.Where(z => z.WarehouseId == warehouse.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(z => z.Name.ToLower().Contains(s) || z.Code.ToLower().Contains(s));
        }
        var projected = q.OrderBy(z => z.WarehouseId).ThenBy(z => z.Name).Select(z => DtoMapper.ToDto(z));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var z = await _db.WarehouseZones.Include(x => x.Warehouse).FirstOrDefaultAsync(x => x.Id == id);
        return z is null ? NotFound() : Ok(DtoMapper.ToDto(z));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ZoneWriteRequest req)
    {
        if (!req.Warehouse.HasValue || string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Code))
            return BadRequest(new { detail = "Warehouse, name, dan code wajib diisi." });
        if (await _db.WarehouseZones.AnyAsync(z => z.WarehouseId == req.Warehouse.Value && z.Code == req.Code))
            return BadRequest(new { code = "Kode zona sudah dipakai di warehouse ini." });

        var zone = new WarehouseZone
        {
            WarehouseId = req.Warehouse.Value,
            Name = req.Name.Trim(),
            Code = req.Code.Trim(),
            Description = req.Description ?? string.Empty
        };
        _db.WarehouseZones.Add(zone);
        await _db.SaveChangesAsync();
        await _db.Entry(zone).Reference(z => z.Warehouse).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(zone));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ZoneWriteRequest req)
    {
        var zone = await _db.WarehouseZones.Include(z => z.Warehouse).FirstOrDefaultAsync(z => z.Id == id);
        if (zone is null) return NotFound();

        var whId = req.Warehouse ?? zone.WarehouseId;
        var code = req.Code ?? zone.Code;
        if (await _db.WarehouseZones.AnyAsync(z => z.WarehouseId == whId && z.Code == code && z.Id != id))
            return BadRequest(new { code = "Kode zona sudah dipakai di warehouse ini." });

        zone.WarehouseId = whId;
        zone.Code = code;
        if (req.Name is not null) zone.Name = req.Name.Trim();
        if (req.Description is not null) zone.Description = req.Description;

        await _db.SaveChangesAsync();
        await _db.Entry(zone).Reference(z => z.Warehouse).LoadAsync();
        return Ok(DtoMapper.ToDto(zone));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var zone = await _db.WarehouseZones.FindAsync(id);
        if (zone is null) return NotFound();
        _db.WarehouseZones.Remove(zone);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
