using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using News_Recommendation_system.Data;
using News_Recommendation_system.DTOs;
using News_Recommendation_system.Models;
using News_Recommendation_system.Services;

namespace News_Recommendation_system.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class NewsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly NewsApiService _newsApiService;
        private readonly RecommendationService _recommendationService;

        public NewsController(
            AppDbContext context,
            NewsApiService newsApiService,
            RecommendationService recommendationService)
        {
            _context = context;
            _newsApiService = newsApiService;
            _recommendationService = recommendationService;
        }

        private int? GetUserId()
        {
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idStr, out var id) ? id : null;
        }

        /// <summary>
        /// Public / General news feed by category or search query.
        /// </summary>
        [HttpGet("feed")]
        public async Task<ActionResult<List<NewsArticleDto>>> GetFeed(
            [FromQuery] string category = "general",
            [FromQuery] string? query = null)
        {
            var articles = await _newsApiService.FetchAndCacheNewsAsync(category, query);
            var userId = GetUserId();

            HashSet<int> viewed = new(), liked = new(), bookmarked = new();
            if (userId.HasValue)
            {
                var interactions = await _context.UserInteractions
                    .Where(i => i.UserId == userId.Value)
                    .ToListAsync();

                viewed = interactions.Where(i => i.Type == InteractionType.View).Select(i => i.NewsArticleId).ToHashSet();
                liked = interactions.Where(i => i.Type == InteractionType.Like).Select(i => i.NewsArticleId).ToHashSet();
                bookmarked = interactions.Where(i => i.Type == InteractionType.Bookmark).Select(i => i.NewsArticleId).ToHashSet();
            }

            var result = articles.Select(a => new NewsArticleDto
            {
                Id = a.Id,
                Title = a.Title,
                Description = a.Description,
                Content = a.Content,
                Url = a.Url,
                ImageUrl = a.ImageUrl,
                SourceName = a.SourceName,
                Category = a.Category,
                PublishedAt = a.PublishedAt,
                IsViewed = viewed.Contains(a.Id),
                IsLiked = liked.Contains(a.Id),
                IsBookmarked = bookmarked.Contains(a.Id)
            }).ToList();

            return Ok(result);
        }

        /// <summary>
        /// Personalized "For You" feed using C# Content-Based Recommendation Engine.
        /// </summary>
        [Authorize]
        [HttpGet("recommended")]
        public async Task<ActionResult<List<NewsArticleDto>>> GetRecommended(
            [FromQuery] bool refresh = false,
            [FromQuery] int limit = 20)
        {
            var userId = GetUserId();
            if (!userId.HasValue) return Unauthorized();

            // Fetch fresh articles for user's top 2 interested categories if requested or DB is empty
            if (refresh || !await _context.NewsArticles.AnyAsync())
            {
                var topCats = await _context.UserInterests
                    .Where(i => i.UserId == userId.Value)
                    .OrderByDescending(i => i.Weight)
                    .Take(2)
                    .Select(i => i.Category)
                    .ToListAsync();

                if (topCats.Count == 0) topCats.Add("general");

                foreach (var cat in topCats)
                {
                    await _newsApiService.FetchAndCacheNewsAsync(cat);
                }
            }

            var recommended = await _recommendationService.GetRecommendedNewsAsync(userId.Value, limit);
            return Ok(recommended);
        }

        /// <summary>
        /// Record View, Like, or Bookmark interaction to improve future recommendations.
        /// </summary>
        [Authorize]
        [HttpPost("interact")]
        public async Task<IActionResult> Interact([FromBody] InteractionRequest request)
        {
            var userId = GetUserId();
            if (!userId.HasValue) return Unauthorized();

            if (!Enum.TryParse<InteractionType>(request.Type, ignoreCase: true, out var interactionType))
            {
                return BadRequest(new { message = "Invalid Type. Use View, Like, or Bookmark." });
            }

            var active = await _recommendationService.RecordInteractionAsync(
                userId.Value,
                request.NewsArticleId,
                interactionType);

            return Ok(new
            {
                articleId = request.NewsArticleId,
                type = interactionType.ToString(),
                active
            });
        }

        [Authorize]
        [HttpGet("bookmarks")]
        public async Task<ActionResult<List<NewsArticleDto>>> GetBookmarks()
        {
            var userId = GetUserId();
            if (!userId.HasValue) return Unauthorized();

            var interactions = await _context.UserInteractions
                .Where(i => i.UserId == userId.Value)
                .ToListAsync();

            var likedIds = interactions.Where(i => i.Type == InteractionType.Like).Select(i => i.NewsArticleId).ToHashSet();
            var viewedIds = interactions.Where(i => i.Type == InteractionType.View).Select(i => i.NewsArticleId).ToHashSet();

            var bookmarked = await _context.UserInteractions
                .Include(i => i.NewsArticle)
                .Where(i => i.UserId == userId.Value && i.Type == InteractionType.Bookmark)
                .OrderByDescending(i => i.CreatedAt)
                .Select(i => new NewsArticleDto
                {
                    Id = i.NewsArticle.Id,
                    Title = i.NewsArticle.Title,
                    Description = i.NewsArticle.Description,
                    Content = i.NewsArticle.Content,
                    Url = i.NewsArticle.Url,
                    ImageUrl = i.NewsArticle.ImageUrl,
                    SourceName = i.NewsArticle.SourceName,
                    Category = i.NewsArticle.Category,
                    PublishedAt = i.NewsArticle.PublishedAt,
                    IsBookmarked = true,
                    IsLiked = likedIds.Contains(i.NewsArticleId),
                    IsViewed = viewedIds.Contains(i.NewsArticleId)
                })
                .ToListAsync();

            return Ok(bookmarked);
        }

        [Authorize]
        [HttpGet("history")]
        public async Task<ActionResult<List<NewsArticleDto>>> GetHistory()
        {
            var userId = GetUserId();
            if (!userId.HasValue) return Unauthorized();

            var interactions = await _context.UserInteractions
                .Where(i => i.UserId == userId.Value)
                .ToListAsync();

            var likedIds = interactions.Where(i => i.Type == InteractionType.Like).Select(i => i.NewsArticleId).ToHashSet();
            var bookmarkedIds = interactions.Where(i => i.Type == InteractionType.Bookmark).Select(i => i.NewsArticleId).ToHashSet();

            var history = await _context.UserInteractions
                .Include(i => i.NewsArticle)
                .Where(i => i.UserId == userId.Value && i.Type == InteractionType.View)
                .OrderByDescending(i => i.CreatedAt)
                .Take(30)
                .Select(i => new NewsArticleDto
                {
                    Id = i.NewsArticle.Id,
                    Title = i.NewsArticle.Title,
                    Description = i.NewsArticle.Description,
                    Content = i.NewsArticle.Content,
                    Url = i.NewsArticle.Url,
                    ImageUrl = i.NewsArticle.ImageUrl,
                    SourceName = i.NewsArticle.SourceName,
                    Category = i.NewsArticle.Category,
                    PublishedAt = i.NewsArticle.PublishedAt,
                    IsViewed = true,
                    IsLiked = likedIds.Contains(i.NewsArticleId),
                    IsBookmarked = bookmarkedIds.Contains(i.NewsArticleId)
                })
                .ToListAsync();

            return Ok(history);
        }
    }
}
