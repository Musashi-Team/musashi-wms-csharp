using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

[Table("users")]
public class User
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(150)]
    public string FirstName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string LastName { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Role { get; set; } = "warehouse_staff";

    [MaxLength(30)]
    public string Phone { get; set; } = string.Empty;

    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }

    public int? PlantId { get; set; }
    public Plant? Plant { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsSuperuser { get; set; } = false;
    public bool IsStaff { get; set; } = false;
    public DateTime DateJoined { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public string DisplayName
    {
        get
        {
            var full = $"{FirstName} {LastName}".Trim();
            return string.IsNullOrEmpty(full) ? Username : full;
        }
    }

    public static string GetRoleDisplay(string role) => role switch
    {
        "super_admin" => "Super Admin",
        "warehouse_admin" => "Warehouse Admin",
        "warehouse_staff" => "Staff Warehouse",
        _ => role
    };
}

[Table("notifications")]
public class Notification
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }

    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }

    [Required, MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    [Required, MaxLength(10)]
    public string Level { get; set; } = "info";

    public bool IsRead { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(40)]
    public string? RelatedEntityType { get; set; }
    public int? RelatedEntityId { get; set; }
    [MaxLength(300)]
    public string? TargetUrl { get; set; }
    [MaxLength(100)]
    public string? DedupKey { get; set; }
    public bool IsDeleted { get; set; } = false;
    public bool IsDismissed { get; set; } = false;
}

[Table("refresh_tokens")]
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    [Required, MaxLength(128)]
    public string Token { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public bool IsRevoked { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
