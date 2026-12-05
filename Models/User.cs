using System.ComponentModel.DataAnnotations;

namespace BoostingHaven.Models
{
    public class User
    {
        [Key]
        [MaxLength(450)]
        public string UserId { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [MaxLength(100)]
        public string DisplayName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [MaxLength(256)]
        public string? GoogleSubjectId { get; set; }

        [MaxLength(256)]
        public string? DiscordUserId { get; set; }

        [MaxLength(100)]
        public string? DiscordTag { get; set; }

        public string Role { get; set; } = "Customer"; // "Customer" or "Admin"

        [MaxLength(50)]
        public string Category { get; set; } = "Customer"; // "Admin", "Player", "Customer"

        [MaxLength(50)]
        public string Status { get; set; } = "Active";

        [MaxLength(50)]
        public string? Phone { get; set; }

        [MaxLength(1000)]
        public string? AvatarUrl { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public string? PasswordHash { get; set; }

        // Navigation properties
        public ICollection<Order> Orders { get; set; } = new List<Order>();
        public ICollection<ExternalAccount> ExternalAccounts { get; set; } = new List<ExternalAccount>();
    }
}
