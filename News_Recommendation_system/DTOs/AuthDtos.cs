using System.ComponentModel.DataAnnotations;



namespace News_Recommendation_system.DTOs
{
    public class RegisterRequest
    {
        [Required, StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required, MinLength(6)]
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// Initial favorite categories chosen at signup (e.g. ["technology", "sports"])
        /// </summary>
        public List<string> Interests { get; set; } = new();
    }

    public class LoginRequest
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    public class AuthResponse
    {
        public string Token { get; set; } = string.Empty;
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<string> Interests { get; set; } = new();
    }

    public class UpdateInterestsRequest
    {
        [Required]
        public List<string> Categories { get; set; } = new();
    }
}