using Microsoft.EntityFrameworkCore;
using News_Recommendation_system.Data;
using News_Recommendation_system.DTOs;
using News_Recommendation_system.Models;

namespace News_Recommendation_system.Services
{
    public class RecommendationService
    {
        private readonly AppDbContext _context;

        public RecommendationService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Content-Based Recommendation Engine:
        /// Combines User Interests + Keyword Similarity (from Likes/Bookmarks/Views) + Freshness.
        /// </summary>
        public async Task<List<NewsArticleDto>> GetRecommendedNewsAsync(int userId, int limit = 20)
        {
            var interests = await _context.UserInterests
                .Where(i => i.UserId == userId)
                .ToListAsync();

            var interactions = await _context.UserInteractions
                .Include(i => i.NewsArticle)
                .Where(i => i.UserId == userId)
                .ToListAsync();

            var articles = await _context.NewsArticles
                .OrderByDescending(a => a.PublishedAt)
                .Take(100)
                .ToListAsync();

            // 1. Build Category Affinity Profile
            var categoryScores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var interest in interests)
            {
                categoryScores[interest.Category] = interest.Weight * 10.0;
            }

            // 2. Build Keyword Preference Vector from user's interactions
            var keywordWeights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var viewedIds = new HashSet<int>();
            var likedIds = new HashSet<int>();
            var bookmarkedIds = new HashSet<int>();

            foreach (var inter in interactions)
            {
                if (inter.Type == InteractionType.View) viewedIds.Add(inter.NewsArticleId);
                if (inter.Type == InteractionType.Like) likedIds.Add(inter.NewsArticleId);
                if (inter.Type == InteractionType.Bookmark) bookmarkedIds.Add(inter.NewsArticleId);

                double signalWeight = inter.Type switch
                {
                    InteractionType.Like => 3.0,
                    InteractionType.Bookmark => 2.5,
                    InteractionType.View => 1.0,
                    _ => 0.5
                };

                // Recent interactions have stronger weight
                var daysOld = Math.Max(0, (DateTime.UtcNow - inter.CreatedAt).TotalDays);
                signalWeight *= Math.Exp(-0.08 * daysOld);

                var cat = inter.NewsArticle.Category;
                categoryScores[cat] = categoryScores.GetValueOrDefault(cat, 0) + signalWeight * 2.0;

                if (!string.IsNullOrWhiteSpace(inter.NewsArticle.Keywords))
                {
                    foreach (var kw in inter.NewsArticle.Keywords.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var cleanKw = kw.Trim();
                        keywordWeights[cleanKw] = keywordWeights.GetValueOrDefault(cleanKw, 0) + signalWeight;
                    }
                }
            }

            double maxCatScore = categoryScores.Values.DefaultIfEmpty(1.0).Max();
            double maxKwWeight = keywordWeights.Values.DefaultIfEmpty(1.0).Max();

            // 3. Score every article
            var scoredList = new List<NewsArticleDto>();

            foreach (var article in articles)
            {
                // A. Category match (0 to 45 points)
                double catScore = categoryScores.TryGetValue(article.Category, out var rawCat)
                    ? (rawCat / maxCatScore) * 45.0
                    : 5.0;

                // B. Content keyword similarity (0 to 40 points)
                double kwScore = 0;
                var matchedKeywords = new List<string>();
                if (!string.IsNullOrWhiteSpace(article.Keywords) && keywordWeights.Count > 0)
                {
                    var articleKws = article.Keywords
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(k => k.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    double matchedSum = 0;
                    foreach (var kw in articleKws)
                    {
                        if (keywordWeights.TryGetValue(kw, out var w))
                        {
                            matchedSum += w;
                            matchedKeywords.Add(kw);
                        }
                    }

                    if (articleKws.Count > 0)
                    {
                        double normalizedMatch = matchedSum / (maxKwWeight * Math.Sqrt(articleKws.Count));
                        kwScore = Math.Min(40.0, normalizedMatch * 40.0);
                    }
                }

                // C. Recency boost (0 to 15 points)
                var hoursOld = Math.Max(0, (DateTime.UtcNow - article.PublishedAt).TotalHours);
                double freshnessScore = Math.Max(0, 15.0 * Math.Exp(-hoursOld / 48.0));

                // D. Slight penalty if already viewed so unread articles rise up
                double viewedPenalty = viewedIds.Contains(article.Id) ? 12.0 : 0.0;

                double totalScore = Math.Clamp(catScore + kwScore + freshnessScore - viewedPenalty, 1.0, 99.0);

                // Human-readable explanation
                string reason;
                if (matchedKeywords.Count > 0)
                    reason = $"Matches {article.Category} & topics: {string.Join(", ", matchedKeywords.Take(3))}";
                else if (categoryScores.ContainsKey(article.Category))
                    reason = $"Matches your interest in {article.Category}";
                else
                    reason = $"Trending in {article.Category}";

                scoredList.Add(new NewsArticleDto
                {
                    Id = article.Id,
                    Title = article.Title,
                    Description = article.Description,
                    Content = article.Content,
                    Url = article.Url,
                    ImageUrl = article.ImageUrl,
                    SourceName = article.SourceName,
                    Category = article.Category,
                    PublishedAt = article.PublishedAt,
                    MatchScore = Math.Round(totalScore, 1),
                    MatchReason = reason,
                    IsViewed = viewedIds.Contains(article.Id),
                    IsLiked = likedIds.Contains(article.Id),
                    IsBookmarked = bookmarkedIds.Contains(article.Id)
                });
            }

            return scoredList
                .OrderByDescending(a => a.MatchScore)
                .ThenByDescending(a => a.PublishedAt)
                .Take(limit)
                .ToList();
        }

        /// <summary>
        /// Records View / Like / Bookmark and dynamically updates user's category interest weight.
        /// </summary>
        public async Task<bool> RecordInteractionAsync(int userId, int articleId, InteractionType type)
        {
            var article = await _context.NewsArticles.FindAsync(articleId);
            if (article == null) return false;

            var existing = await _context.UserInteractions
                .FirstOrDefaultAsync(i => i.UserId == userId && i.NewsArticleId == articleId && i.Type == type);

            if (existing != null)
            {
                // Toggle off Like or Bookmark if already clicked; for View, just update timestamp
                if (type == InteractionType.Like || type == InteractionType.Bookmark)
                {
                    _context.UserInteractions.Remove(existing);
                    await _context.SaveChangesAsync();
                    return false; // toggled off
                }

                existing.CreatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return true;
            }

            _context.UserInteractions.Add(new UserInteraction
            {
                UserId = userId,
                NewsArticleId = articleId,
                Type = type,
                CreatedAt = DateTime.UtcNow
            });

            // Dynamically boost category interest weight
            double boost = type switch
            {
                InteractionType.Like => 0.3,
                InteractionType.Bookmark => 0.25,
                InteractionType.View => 0.1,
                _ => 0.05
            };

            var interest = await _context.UserInterests
                .FirstOrDefaultAsync(i => i.UserId == userId && i.Category == article.Category);

            if (interest == null)
            {
                _context.UserInterests.Add(new UserInterest
                {
                    UserId = userId,
                    Category = article.Category,
                    Weight = 1.0 + boost
                });
            }
            else
            {
                interest.Weight = Math.Min(5.0, interest.Weight + boost);
            }

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
