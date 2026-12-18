using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly TokenService _tokenService;
        private readonly PasswordHasher<User> _passwordHasher = new();

        public AuthController(AppDbContext context, TokenService tokenService)
        {
            _context = context;
            _tokenService = tokenService;
        }

        [HttpPost("register")]
        public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (await _context.Users.AnyAsync(u => u.Email == email))
            {
                return BadRequest(new { message = "Email is already registered." });
            }

            var user = new User
            {
                FullName = request.FullName.Trim(),
                Email = email,
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

            var categories = request.Interests
                .Select(NewsApiService.NormalizeCategory)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToList();

            if (categories.Count == 0)
            {
                categories.Add("general");
                categories.Add("technology");
            }

            foreach (var cat in categories)
            {
                user.Interests.Add(new UserInterest
                {
                    Category = cat,
                    Weight = 1.5
                });
            }

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            var token = _tokenService.GenerateToken(user);

            return Ok(new AuthResponse
            {
                Token = token,
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Interests = categories
            });
        }

        [HttpPost("login")]
        public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await _context.Users
                .Include(u => u.Interests)
                .FirstOrDefaultAsync(u => u.Email == email);

            if (user == null)
            {
                return Unauthorized(new { message = "Invalid email or password." });
            }

            var verify = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (verify == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new { message = "Invalid email or password." });
            }

            var token = _tokenService.GenerateToken(user);

            return Ok(new AuthResponse
            {
                Token = token,
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Interests = user.Interests.OrderByDescending(i => i.Weight).Select(i => i.Category).ToList()
            });
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> Me()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId)) return Unauthorized();

            var user = await _context.Users
                .Include(u => u.Interests)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            var stats = await _context.UserInteractions
                .Where(i => i.UserId == userId)
                .GroupBy(i => i.Type)
                .Select(g => new { Type = g.Key.ToString(), Count = g.Count() })
                .ToListAsync();

            return Ok(new
            {
                user.Id,
                user.FullName,
                user.Email,
                Interests = user.Interests
                    .OrderByDescending(i => i.Weight)
                    .Select(i => new { i.Category, Weight = Math.Round(i.Weight, 2) }),
                Stats = stats
            });
        }

        [Authorize]
        [HttpPut("interests")]
        public async Task<IActionResult> UpdateInterests([FromBody] UpdateInterestsRequest request)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId)) return Unauthorized();

            var selected = request.Categories
                .Select(NewsApiService.NormalizeCategory)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct()
                .ToHashSet();

            var existing = await _context.UserInterests
                .Where(i => i.UserId == userId)
                .ToListAsync();

            // Remove deselected categories
            var toRemove = existing.Where(e => !selected.Contains(e.Category)).ToList();
            if (toRemove.Count > 0) _context.UserInterests.RemoveRange(toRemove);

            // Add newly selected categories
            var existingCats = existing.Select(e => e.Category).ToHashSet();
            foreach (var cat in selected)
            {
                if (!existingCats.Contains(cat))
                {
                    _context.UserInterests.Add(new UserInterest
                    {
                        UserId = userId,
                        Category = cat,
                        Weight = 1.5
                    });
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "Interests updated successfully.", categories = selected });
        }
    }
}
