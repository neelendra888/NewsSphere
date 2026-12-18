using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace News_Recommendation_system.Models
{
    public enum InteractionType
    {
        View = 1,
        Like = 2,
        Bookmark = 3
    }

    public class UserInteraction
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;

        [Required]
        public int NewsArticleId { get; set; }

        [ForeignKey(nameof(NewsArticleId))]
        public NewsArticle NewsArticle { get; set; } = null!;

        [Required]
        public InteractionType Type { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
