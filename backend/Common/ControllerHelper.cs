using System.Security.Claims;

namespace MusashiWms.Api.Common;

public static class ControllerHelper
{
    public static int GetUserId(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return int.TryParse(raw, out var id) ? id : 0;
    }

    public static string GetUserRole(ClaimsPrincipal user) =>
        user.FindFirst("role")?.Value
        ?? user.FindFirst(ClaimTypes.Role)?.Value
        ?? string.Empty;

    public static bool IsSuperuser(ClaimsPrincipal user) =>
        user.FindFirst("is_superuser")?.Value == "true";

    public static async Task<string> SaveMediaFileAsync(IFormFile file, string subFolder, IWebHostEnvironment env)
    {
        var mediaRoot = Path.Combine(env.ContentRootPath, "media", subFolder);
        Directory.CreateDirectory(mediaRoot);
        var ext = Path.GetExtension(file.FileName);
        var safeName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(mediaRoot, safeName);
        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);
        return $"{subFolder}/{safeName}";
    }

    public static void DeleteMediaFile(string? relativePath, IWebHostEnvironment env)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;
        var fullPath = Path.Combine(env.ContentRootPath, "media", relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }
}
