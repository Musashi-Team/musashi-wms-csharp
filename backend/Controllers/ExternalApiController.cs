using Microsoft.AspNetCore.Mvc;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Services;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/external-data")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class ExternalApiController(
    ExternalApiDataStore dataStore,
    ExternalJsonDataService externalDataService,
    WmsDbContext db,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("status")]
    public IActionResult Status() => Ok(new
    {
        enabled = configuration.GetValue<bool>("ExternalDatabaseApi:Enabled", true),
        loaded = dataStore.Loaded,
        error = dataStore.Error,
        collections = dataStore.Collections.Select(collection => new
        {
            name = collection.Name,
            count = collection.Rows.Count
        })
    });

    [HttpGet("collections")]
    public IActionResult Collections() => Ok(new
    {
        loaded = dataStore.Loaded,
        error = dataStore.Error,
        collections = dataStore.Collections
    });

    [HttpPost("reload")]
    public async Task<IActionResult> Reload()
    {
        if (!configuration.GetValue<bool>("ExternalDatabaseApi:Enabled", true))
            return Conflict(new { detail = "External Database API tidak aktif." });

        await externalDataService.LoadExternalDataAsync(db);
        return Ok(new
        {
            loaded = dataStore.Loaded,
            error = dataStore.Error,
            collections = dataStore.Collections.Select(collection => new
            {
                name = collection.Name,
                count = collection.Rows.Count
            })
        });
    }
}
