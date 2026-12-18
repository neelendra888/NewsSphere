using News_Recommendation_system.Data;
using News_Recommendation_system.Models;
using System.Text.Json;
using System.Text.RegularExpressions;
using static System.Net.Mime.MediaTypeNames;


using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using News_Recommendation_system.Data;
using News_Recommendation_system.Models;

namespace News_Recommendation_system.Services
{
    public class NewsApiService
    {
        private readonly HttpClient _httpClient;
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;
        private readonly ILogger<NewsApiService> _logger;

        private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "that", "this", "with", "from", "are", "was", "were",
            "have", "has", "had", "not", "but", "what", "all", "can", "out", "about",
            "into", "over", "after", "new", "more", "will", "how", "why", "who", "its",
            "you", "your", "they", "their", "been", "says", "said", "than", "amid"
        };

        public NewsApiService(
            HttpClient httpClient,
            AppDbContext context,
            IConfiguration config,
            ILogger<NewsApiService> logger)
        {
            _httpClient = httpClient;
            _context = context;
            _config = config;
            _logger = logger;
        }

        /// <summary>
        /// Fetches live news (or fallback sample news if no valid API key is configured)
        /// and caches articles in SQL Server.
        /// </summary>
        public async Task<List<NewsArticle>> FetchAndCacheNewsAsync(string category = "general", string? query = null)
        {
            category = NormalizeCategory(category);

            var apiKey = _config["NewsApi:ApiKey"] ?? string.Empty;
            var provider = _config["NewsApi:Provider"] ?? "GNews";
            var country = _config["NewsApi:Country"] ?? "in";
            var lang = _config["NewsApi:Language"] ?? "en";

            bool hasApiKey = !string.IsNullOrWhiteSpace(apiKey)
                && !apiKey.Contains("YOUR_", StringComparison.OrdinalIgnoreCase);

            List<NewsArticle> fetched = new();

            if (hasApiKey)
            {
                try
                {
                    fetched = provider.Equals("NewsAPI", StringComparison.OrdinalIgnoreCase)
                        ? await FetchFromNewsApiOrgAsync(apiKey, category, query, country, lang)
                        : await FetchFromGNewsAsync(apiKey, category, query, country, lang);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Live news fetch failed for category {Category}. Using cached/sample data.", category);
                }
            }

            if (fetched.Count > 0)
            {
                await SaveNewArticlesAsync(fetched);
            }
            else if (!await _context.NewsArticles.AnyAsync())
            {
                // Seed initial sample articles so the app works immediately without an API key
                await SaveNewArticlesAsync(GetSampleArticles());
            }

            var dbQuery = _context.NewsArticles.AsQueryable();

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim().ToLower();
                dbQuery = dbQuery.Where(a =>
                    a.Title.ToLower().Contains(q) ||
                    (a.Description != null && a.Description.ToLower().Contains(q)) ||
                    (a.Keywords != null && a.Keywords.ToLower().Contains(q)));
            }
            else if (category != "all")
            {
                dbQuery = dbQuery.Where(a => a.Category == category);
            }

            return await dbQuery
                .OrderByDescending(a => a.PublishedAt)
                .Take(30)
                .ToListAsync();
        }

        private async Task<List<NewsArticle>> FetchFromGNewsAsync(
            string apiKey, string category, string? query, string country, string lang)
        {
            var gnewsCat = category == "all" ? "general" : category;
            var url = string.IsNullOrWhiteSpace(query)
                ? $"https://gnews.io/api/v4/top-headlines?category={gnewsCat}&lang={lang}&country={country}&max=10&apikey={apiKey}"
                : $"https://gnews.io/api/v4/search?q={Uri.EscapeDataString(query)}&lang={lang}&max=10&apikey={apiKey}";

            var json = await _httpClient.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);

            var list = new List<NewsArticle>();
            if (!doc.RootElement.TryGetProperty("articles", out var articles)) return list;

            foreach (var item in articles.EnumerateArray())
            {
                var title = item.GetProperty("title").GetString() ?? "";
                var articleUrl = item.GetProperty("url").GetString() ?? "";
                if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(articleUrl)) continue;

                var desc = item.TryGetProperty("description", out var d) ? d.GetString() : null;
                var content = item.TryGetProperty("content", out var c) ? c.GetString() : null;
                var image = item.TryGetProperty("image", out var img) ? img.GetString() : null;
                var source = item.TryGetProperty("source", out var src) && src.TryGetProperty("name", out var sn)
                    ? sn.GetString() ?? "GNews"
                    : "GNews";

                var pubAt = item.TryGetProperty("publishedAt", out var p) && DateTime.TryParse(p.GetString(), out var dt)
                    ? dt.ToUniversalTime()
                    : DateTime.UtcNow;

                list.Add(new NewsArticle
                {
                    Title = Truncate(title, 300),
                    Description = Truncate(desc, 1500),
                    Content = content,
                    Url = Truncate(articleUrl, 600),
                    ImageUrl = Truncate(image, 600),
                    SourceName = Truncate(source, 100),
                    Category = category == "all" ? "general" : category,
                    Keywords = ExtractKeywords($"{title} {desc}"),
                    PublishedAt = pubAt,
                    CachedAt = DateTime.UtcNow
                });
            }

            return list;
        }

        private async Task<List<NewsArticle>> FetchFromNewsApiOrgAsync(
            string apiKey, string category, string? query, string country, string lang)
        {
            var newsApiCat = category == "all" ? "general" : category;
            var url = string.IsNullOrWhiteSpace(query)
                ? $"https://newsapi.org/v2/top-headlines?country={country}&category={newsApiCat}&pageSize=15&apiKey={apiKey}"
                : $"https://newsapi.org/v2/everything?q={Uri.EscapeDataString(query)}&language={lang}&pageSize=15&apiKey={apiKey}";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("NewsRecommendationSystem/1.0");

            var response = await _httpClient.SendAsync(req);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(json);
            var list = new List<NewsArticle>();
            if (!doc.RootElement.TryGetProperty("articles", out var articles)) return list;

            foreach (var item in articles.EnumerateArray())
            {
                var title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                var articleUrl = item.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(title) || title == "[Removed]" || string.IsNullOrWhiteSpace(articleUrl))
                    continue;

                var desc = item.TryGetProperty("description", out var d) ? d.GetString() : null;
                var content = item.TryGetProperty("content", out var c) ? c.GetString() : null;
                var image = item.TryGetProperty("urlToImage", out var img) ? img.GetString() : null;
                var source = item.TryGetProperty("source", out var src) && src.TryGetProperty("name", out var sn)
                    ? sn.GetString() ?? "NewsAPI"
                    : "NewsAPI";

                var pubAt = item.TryGetProperty("publishedAt", out var p) && DateTime.TryParse(p.GetString(), out var dt)
                    ? dt.ToUniversalTime()
                    : DateTime.UtcNow;

                list.Add(new NewsArticle
                {
                    Title = Truncate(title, 300),
                    Description = Truncate(desc, 1500),
                    Content = content,
                    Url = Truncate(articleUrl, 600),
                    ImageUrl = Truncate(image, 600),
                    SourceName = Truncate(source, 100),
                    Category = category == "all" ? "general" : category,
                    Keywords = ExtractKeywords($"{title} {desc}"),
                    PublishedAt = pubAt,
                    CachedAt = DateTime.UtcNow
                });
            }

            return list;
        }

        private async Task SaveNewArticlesAsync(List<NewsArticle> articles)
        {
            var urls = articles.Select(a => a.Url).Distinct().ToList();
            var existingUrlList = await _context.NewsArticles
    .Where(a => urls.Contains(a.Url))
    .Select(a => a.Url)
    .ToListAsync();

            var existingUrls = existingUrlList.ToHashSet();

            var toInsert = articles
                .Where(a => !existingUrls.Contains(a.Url))
                .GroupBy(a => a.Url)
                .Select(g => g.First())
                .ToList();

            if (toInsert.Count > 0)
            {
                _context.NewsArticles.AddRange(toInsert);
                await _context.SaveChangesAsync();
            }
        }

        public static string ExtractKeywords(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var words = Regex.Matches(text.ToLowerInvariant(), @"[a-z0-9]{3,}")
                .Select(m => m.Value)
                .Where(w => !StopWords.Contains(w))
                .GroupBy(w => w)
                .OrderByDescending(g => g.Count())
                .Take(12)
                .Select(g => g.Key);

            return string.Join(",", words);
        }

        public static string NormalizeCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category)) return "general";
            return category.Trim().ToLowerInvariant();
        }

        private static string Truncate(string? value, int maxLen)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= maxLen ? value : value[..maxLen];
        }

        private static List<NewsArticle> GetSampleArticles() => new()
        {
            new NewsArticle
            {
                Title = "AI Breakthroughs Transform Software Engineering and Cloud Infrastructure",
                Description = "Major technology companies unveil next-generation developer tools powered by efficient AI models and edge computing.",
                Url = "https://example.com/news/ai-software-2026",
                ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=800",
                SourceName = "TechPulse",
                Category = "technology",
                Keywords = "ai,software,cloud,developer,technology,computing,models",
                PublishedAt = DateTime.UtcNow.AddHours(-2)
            },
            new NewsArticle
            {
                Title = "Semiconductor Startups Expand Chip Manufacturing Facilities in India",
                Description = "New investments in microchip design and fabrication aim to strengthen the domestic electronics supply chain.",
                Url = "https://example.com/news/semiconductor-india-2026",
                ImageUrl = "https://images.unsplash.com/photo-1518770660439-4636190af475?w=800",
                SourceName = "TechDaily",
                Category = "technology",
                Keywords = "semiconductor,chip,india,electronics,manufacturing,startups,technology",
                PublishedAt = DateTime.UtcNow.AddHours(-5)
            },
            new NewsArticle
            {
                Title = "Indian Equity Markets Rally as Digital Banking Adoption Accelerates",
                Description = "Strong quarterly earnings from fintech and banking leaders lift investor confidence across major indices.",
                Url = "https://example.com/news/markets-rally-2026",
                ImageUrl = "https://images.unsplash.com/photo-1611974789855-9c2a0a7236a3?w=800",
                SourceName = "MarketWatch IN",
                Category = "business",
                Keywords = "markets,banking,fintech,india,investors,earnings,business",
                PublishedAt = DateTime.UtcNow.AddHours(-3)
            },
            new NewsArticle
            {
                Title = "India Clinches Thrilling Last-Over Victory in T20 Series Finale",
                Description = "A disciplined bowling spell and calm finishing partnership sealed a memorable cricket win in front of a packed stadium.",
                Url = "https://example.com/news/cricket-t20-finale-2026",
                ImageUrl = "https://images.unsplash.com/photo-1531415074968-036ba1b575da?w=800",
                SourceName = "SportsLine",
                Category = "sports",
                Keywords = "cricket,india,t20,victory,bowling,stadium,sports",
                PublishedAt = DateTime.UtcNow.AddHours(-1)
            },
            new NewsArticle
            {
                Title = "ISRO Announces Next-Generation Lunar Mapping Mission Schedule",
                Description = "Scientists prepare high-resolution orbital instruments to study lunar polar water ice deposits.",
                Url = "https://example.com/news/isro-lunar-mission-2026",
                ImageUrl = "https://images.unsplash.com/photo-1446776811953-b23d57bd21aa?w=800",
                SourceName = "ScienceToday",
                Category = "science",
                Keywords = "isro,space,lunar,science,mission,orbital,water",
                PublishedAt = DateTime.UtcNow.AddHours(-4)
            },
            new NewsArticle
            {
                Title = "Daily 20-Minute Walk Linked to Significant Cardiovascular Benefits",
                Description = "New clinical research highlights how consistent light exercise improves heart health and sleep quality.",
                Url = "https://example.com/news/heart-health-walk-2026",
                ImageUrl = "https://images.unsplash.com/photo-1571019613454-1cb2f99b2d8b?w=800",
                SourceName = "HealthFirst",
                Category = "health",
                Keywords = "health,heart,exercise,sleep,clinical,walk,research",
                PublishedAt = DateTime.UtcNow.AddHours(-6)
            },
            new NewsArticle
            {
                Title = "Global Film Festival Spotlights Independent Regional Cinema",
                Description = "Critics praise original storytelling and sound design from emerging filmmakers across Asia and Europe.",
                Url = "https://example.com/news/film-festival-2026",
                ImageUrl = "https://images.unsplash.com/photo-1489599849927-2ee91cede3ba?w=800",
                SourceName = "CultureBeat",
                Category = "entertainment",
                Keywords = "film,cinema,festival,movie,storytelling,entertainment,filmmakers",
                PublishedAt = DateTime.UtcNow.AddHours(-7)
            },
            new NewsArticle
            {
                Title = "Smart City Transit Upgrades Roll Out Real-Time Metro Tracking",
                Description = "Commuters across major metro corridors gain live arrival predictions and unified QR ticketing.",
                Url = "https://example.com/news/smart-city-transit-2026",
                ImageUrl = "https://images.unsplash.com/photo-1477959858617-67f85cf4f1df?w=800",
                SourceName = "CivicDaily",
                Category = "general",
                Keywords = "city,metro,transit,commuters,smart,live,ticketing",
                PublishedAt = DateTime.UtcNow.AddHours(-8)
            }
        };
    }
}
