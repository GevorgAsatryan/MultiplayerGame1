using Microsoft.EntityFrameworkCore;

namespace Sever
{
    public class MultiplayerDbContext : DbContext
    {
        public MultiplayerDbContext(
            DbContextOptions<MultiplayerDbContext> options)
            : base(options)
        {
        }

        public DbSet<Question> Questions => Set<Question>();

        public DbSet<QuestionOption> QuestionOptions =>
            Set<QuestionOption>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Question>(entity =>
            {
                entity.HasKey(q => q.Id);

                entity.Property(q => q.Text)
                    .IsRequired();

                entity.Property(q => q.Correct)
                    .IsRequired();

                entity.Property(q => q.Time)
                    .IsRequired();

                entity.HasMany(q => q.Options)
                    .WithOne(o => o.Question)
                    .HasForeignKey(o => o.QuestionId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<QuestionOption>(entity =>
            {
                entity.HasKey(o => o.Id);

                entity.Property(o => o.Text)
                    .IsRequired();

                entity.Property(o => o.QuestionId)
                    .IsRequired();
            });
        }
    }
}
