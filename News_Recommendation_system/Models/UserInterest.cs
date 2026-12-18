using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace News_Recommendation_system.Models
{
    public class UserInterest
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;

        /// <summary>
        /// Category name (e.g., technology, sports, business, science, health, entertainment, general)
        /// </summary>
        [Required, StringLength(50)]
        public string Category { get; set; } = string.Empty;

        /// <summary>
        /// Preference weight (default 1.0; increases dynamically as user interacts with this category).
        /// </summary>
        public double Weight { get; set; } = 1.0;
    }
}
