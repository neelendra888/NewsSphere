using Microsoft.EntityFrameworkCore;
using News_Recommendation_system.Models;



namespace News_Recommendation_system.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<NewsArticle> NewsArticles => Set<NewsArticle>();
        public DbSet<UserInterest> UserInterests => Set<UserInterest>();
        public DbSet<UserInteraction> UserInteractions => Set<UserInteraction>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<NewsArticle>()
                .HasIndex(a => a.Url)
                .IsUnique();

            modelBuilder.Entity<UserInterest>()
                .HasIndex(ui => new { ui.UserId, ui.Category })
                .IsUnique();

            modelBuilder.Entity<UserInteraction>()
                .HasIndex(i => new { i.UserId, i.NewsArticleId, i.Type })
                .IsUnique();

            modelBuilder.Entity<UserInterest>()
                .HasOne(ui => ui.User)
                .WithMany(u => u.Interests)
                .HasForeignKey(ui => ui.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserInteraction>()
                .HasOne(i => i.User)
                .WithMany(u => u.Interactions)
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserInteraction>()
                .HasOne(i => i.NewsArticle)
                .WithMany(a => a.Interactions)
                .HasForeignKey(i => i.NewsArticleId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}