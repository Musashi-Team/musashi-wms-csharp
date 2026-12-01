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
        var q = _db.Warehouses.Include(w => w.Plant).AsQueryable();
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
        var warehouse = await _db.Warehouses.Include(w => w.Plant).FirstOrDefaultAsync(w => w.Id == id);
        return warehouse is null ? NotFound() : Ok(DtoMapper.ToDto(warehouse));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] WarehouseWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Code))
            return BadRequest(new { detail = "Nama dan kode warehouse wajib diisi." });
        if (!req.Plant.HasValue || !await _db.Plants.AnyAsync(p => p.Id == req.Plant.Value))
            return BadRequest(new { plant = new[] { "Plant wajib dipilih." } });
        if (await _db.Warehouses.AnyAsync(w => w.Code == req.Code))
            return BadRequest(new { code = new[] { "Kode warehouse sudah dipakai." } });

        var warehouse = new Warehouse
        {
            Name = req.Name.Trim(),
            Code = req.Code.Trim(),
            PlantId = req.Plant,
            IsActive = req.IsActive ?? true,
            CreatedAt = DateTime.UtcNow
        };
        _db.Warehouses.Add(warehouse);
        await _db.SaveChangesAsync();
        await _db.Entry(warehouse).Reference(w => w.Plant).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(warehouse));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] WarehouseWriteRequest req)
    {
        var warehouse = await _db.Warehouses.Include(w => w.Plant).FirstOrDefaultAsync(w => w.Id == id);
        if (warehouse is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.Code) && req.Code != warehouse.Code)
        {
            if (await _db.Warehouses.AnyAsync(w => w.Code == req.Code && w.Id != id))
                return BadRequest(new { code = new[] { "Kode warehouse sudah dipakai." } });
            warehouse.Code = req.Code.Trim();
        }
        if (req.Name is not null) warehouse.Name = req.Name.Trim();
        if (req.Plant.HasValue || HttpMethods.IsPut(Request.Method))
        {
            if (!req.Plant.HasValue || !await _db.Plants.AnyAsync(p => p.Id == req.Plant.Value))
                return BadRequest(new { plant = new[] { "Plant wajib dipilih." } });
            warehouse.PlantId = req.Plant;
        }
        if (req.IsActive.HasValue) warehouse.IsActive = req.IsActive.Value;

        await _db.SaveChangesAsync();
        await _db.Entry(warehouse).Reference(w => w.Plant).LoadAsync();
        return Ok(DtoMapper.ToDto(warehouse));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var warehouse = await _db.Warehouses.FindAsync(id);
        if (warehouse is null) return NotFound();
        _db.Warehouses.Remove(warehouse);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

[ApiController]
[Route("api/plants")]
[Route("api/zones")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
public class PlantsController : ControllerBase
{
    private readonly WmsDbContext _db;

    public PlantsController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? warehouse, [FromQuery] string? search)
    {
        var q = _db.Plants.AsQueryable();
        if (warehouse.HasValue)
        {
            var plantId = await _db.Warehouses
                .Where(w => w.Id == warehouse.Value)
                .Select(w => w.PlantId)
                .FirstOrDefaultAsync();
            q = q.Where(p => p.Id == plantId);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(p => p.Name.ToLower().Contains(s) || p.Code.ToLower().Contains(s));
        }
        var projected = q.OrderBy(p => p.Name).Select(p => DtoMapper.ToDto(p));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var plant = await _db.Plants.FirstOrDefaultAsync(p => p.Id == id);
        return plant is null ? NotFound() : Ok(DtoMapper.ToDto(plant));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] PlantWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Code))
            return BadRequest(new { detail = "Nama dan kode plant wajib diisi." });
        if (await _db.Plants.AnyAsync(p => p.Code == req.Code))
            return BadRequest(new { code = new[] { "Kode plant sudah dipakai." } });

        var plant = new Plant
        {
            Name = req.Name.Trim(),
            Code = req.Code.Trim(),
            Address = req.Address?.Trim() ?? string.Empty
        };
        _db.Plants.Add(plant);
        await _db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(plant));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] PlantWriteRequest req)
    {
        var plant = await _db.Plants.FirstOrDefaultAsync(p => p.Id == id);
        if (plant is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.Code) && req.Code != plant.Code)
        {
            if (await _db.Plants.AnyAsync(p => p.Code == req.Code && p.Id != id))
                return BadRequest(new { code = new[] { "Kode plant sudah dipakai." } });
            plant.Code = req.Code.Trim();
        }
        if (req.Name is not null) plant.Name = req.Name.Trim();
        if (req.Address is not null) plant.Address = req.Address.Trim();

        await _db.SaveChangesAsync();
        return Ok(DtoMapper.ToDto(plant));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var plant = await _db.Plants.Include(p => p.Warehouses).FirstOrDefaultAsync(p => p.Id == id);
        if (plant is null) return NotFound();
        if (plant.Warehouses.Count > 0)
            return Conflict(new { detail = "Plant tidak dapat dihapus selama masih memiliki warehouse." });

        _db.Plants.Remove(plant);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
