using System.ComponentModel.DataAnnotations;

namespace WebApp.Models
{
    public class PasswordHistory
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string PasswordHash { get; set; } = string.Empty;

        public DateTime ChangedDate { get; set; } = DateTime.Now;

        // Navigation property
        public virtual ApplicationUser? User { get; set; }
    }

}
