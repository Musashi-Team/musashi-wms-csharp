using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MusashiWms.Api.Common;

public static class Roles
{
    public const string SuperAdmin = "super_admin";
    public const string WarehouseAdmin = "warehouse_admin";
    public const string WarehouseStaff = "warehouse_staff";

    public static readonly string[] Admins = [SuperAdmin, WarehouseAdmin];
    public static readonly string[] InventoryRoles = [SuperAdmin, WarehouseAdmin, WarehouseStaff];
    public static readonly string[] AllRoles = [SuperAdmin, WarehouseAdmin, WarehouseStaff];
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RolePermissionAttribute : Attribute, IAuthorizationFilter
{
    public string[] AllowedRoles { get; }

    public RolePermissionAttribute(params string[] allowedRoles)
    {
        AllowedRoles = allowedRoles;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedObjectResult(new { detail = "Authentication credentials were not provided." });
            return;
        }

        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
            return;

        if (user.FindFirst("is_superuser")?.Value == "true")
            return;

        var role = user.FindFirst("role")?.Value
            ?? user.FindFirst(ClaimTypes.Role)?.Value
            ?? string.Empty;
        if (AllowedRoles.Length == 0 || !AllowedRoles.Contains(role))
        {
            context.Result = new ObjectResult(new { detail = "Role Anda tidak memiliki hak akses untuk tindakan ini." })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
        }
    }
}
