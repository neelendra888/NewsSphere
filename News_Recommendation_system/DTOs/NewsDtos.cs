using System.ComponentModel.DataAnnotations;



namespace News_Recommendation_system.DTOs
{
    public class NewsArticleDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? Content { get; set; }
        public string Url { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string SourceName { get; set; } = string.Empty;
        public string Category { get; set; } = "general";
        public DateTime PublishedAt { get; set; }

        // Recommendation metadata
        public double MatchScore { get; set; }
        public string? MatchReason { get; set; }

        // Current user's interaction flags
        public bool IsViewed { get; set; }
        public bool IsLiked { get; set; }
        public bool IsBookmarked { get; set; }
    }

    public class InteractionRequest
    {
        [Required]
        public int NewsArticleId { get; set; }

        /// <summary>
        /// Allowed values: "View", "Like", "Bookmark"
        /// </summary>
        [Required]
        public string Type { get; set; } = "View";
    }
}
