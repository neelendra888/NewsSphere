using System.ComponentModel.DataAnnotations;

namespace News_Recommendation_system.Models
{
    public class NewsArticle
    {
        [Key]
        public int Id { get; set; }

        [Required, StringLength(300)]
        public string Title { get; set; } = string.Empty;

        [StringLength(1500)]
        public string? Description { get; set; }

        public string? Content { get; set; }

        [Required, StringLength(600)]
        public string Url { get; set; } = string.Empty;

        [StringLength(600)]
        public string? ImageUrl { get; set; }

        [StringLength(100)]
        public string SourceName { get; set; } = "Unknown";

        [Required, StringLength(50)]
        public string Category { get; set; } = "general";

        /// <summary>
        /// Comma-separated keywords extracted from title/description for content-based recommendation.
        /// </summary>
        [StringLength(500)]
        public string? Keywords { get; set; }

        public DateTime PublishedAt { get; set; } = DateTime.UtcNow;

        public DateTime CachedAt { get; set; } = DateTime.UtcNow;

        public ICollection<UserInteraction> Interactions { get; set; } = new List<UserInteraction>();
    }
}