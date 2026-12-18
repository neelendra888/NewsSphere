using System.ComponentModel.DataAnnotations;



namespace News_Recommendation_system.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required, StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public ICollection<UserInterest> Interests { get; set; } = new List<UserInterest>();
        public ICollection<UserInteraction> Interactions { get; set; } = new List<UserInteraction>();
    }
}
