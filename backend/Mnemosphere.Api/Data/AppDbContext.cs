using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Mnemosphere.Api.Domain;

namespace Mnemosphere.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Museum> Museums => Set<Museum>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Exhibit> Exhibits => Set<Exhibit>();
    public DbSet<GuideMessage> GuideMessages => Set<GuideMessage>();
    public DbSet<GenerationRun> GenerationRuns => Set<GenerationRun>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<AiConfiguration> AiConfigurations => Set<AiConfiguration>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.DisplayName).HasMaxLength(100);
        });

        builder.Entity<Museum>(e =>
        {
            e.HasIndex(x => new { x.OwnerId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => x.ShareToken).IsUnique();
            e.Property(x => x.Topic).HasMaxLength(200);
            e.Property(x => x.Title).HasMaxLength(160);
            e.Property(x => x.Summary).HasMaxLength(800);
            e.Property(x => x.IdempotencyKey).HasMaxLength(128);
            e.Property(x => x.ShareToken).HasMaxLength(96);
            e.Property(x => x.ModelUsed).HasMaxLength(120);
            e.Property(x => x.PromptVersion).HasMaxLength(32);
            e.Property(x => x.SchemaVersion).HasMaxLength(32);
            e.Property(x => x.LastErrorCode).HasMaxLength(64);
            e.Property(x => x.LastErrorMessage).HasMaxLength(400);

            e.HasOne(x => x.Owner)
                .WithMany(u => u.Museums)
                .HasForeignKey(x => x.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Room>(e =>
        {
            e.HasIndex(x => new { x.MuseumId, x.OrderIndex }).IsUnique();
            e.Property(x => x.Title).HasMaxLength(120);
            e.Property(x => x.Mood).HasMaxLength(32);
            e.Property(x => x.Layout).HasMaxLength(32);
            e.Property(x => x.Narration).HasMaxLength(800);

            e.HasOne(x => x.Museum)
                .WithMany(m => m.Rooms)
                .HasForeignKey(x => x.MuseumId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Exhibit>(e =>
        {
            e.HasIndex(x => new { x.RoomId, x.OrderIndex }).IsUnique();
            e.Property(x => x.Type).HasMaxLength(32);
            e.Property(x => x.Title).HasMaxLength(120);
            e.Property(x => x.Text).HasMaxLength(1000);
            e.Property(x => x.AssetRef).HasMaxLength(64);
            e.Property(x => x.YearLabel).HasMaxLength(48);

            e.HasOne(x => x.Room)
                .WithMany(r => r.Exhibits)
                .HasForeignKey(x => x.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GuideMessage>(e =>
        {
            e.Property(x => x.Question).HasMaxLength(400);
            e.Property(x => x.Answer).HasMaxLength(1600);
            e.Property(x => x.ModelUsed).HasMaxLength(120);
            e.Property(x => x.PromptVersion).HasMaxLength(32);

            e.HasOne(x => x.Exhibit)
                .WithMany(ex => ex.GuideMessages)
                .HasForeignKey(x => x.ExhibitId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.User)
                .WithMany(u => u.GuideMessages)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<GenerationRun>(e =>
        {
            e.Property(x => x.Model).HasMaxLength(120);
            e.Property(x => x.PromptVersion).HasMaxLength(32);
            e.Property(x => x.SchemaVersion).HasMaxLength(32);
            e.Property(x => x.ErrorCode).HasMaxLength(64);
            e.Property(x => x.ErrorMessage).HasMaxLength(400);

            e.HasOne(x => x.Museum)
                .WithMany(m => m.GenerationRuns)
                .HasForeignKey(x => x.MuseumId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Feedback>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(120);
            e.Property(x => x.Comment).HasMaxLength(600);

            e.HasOne(x => x.Museum)
                .WithMany(m => m.Feedbacks)
                .HasForeignKey(x => x.MuseumId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Exhibit)
                .WithMany(ex => ex.Feedbacks)
                .HasForeignKey(x => x.ExhibitId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(x => x.User)
                .WithMany(u => u.Feedbacks)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AiConfiguration>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ActiveModel).HasMaxLength(120);
            e.Property(x => x.FallbackModel).HasMaxLength(120);
            e.Property(x => x.ActivePromptVersion).HasMaxLength(32);
            e.Property(x => x.SchemaVersion).HasMaxLength(32);
            e.Property(x => x.PreviousModel).HasMaxLength(120);
            e.Property(x => x.PreviousPromptVersion).HasMaxLength(32);
            e.Property(x => x.UpdatedBy).HasMaxLength(120);
        });

        builder.Entity<AdminAuditLog>(e =>
        {
            e.Property(x => x.AdminEmail).HasMaxLength(160);
            e.Property(x => x.Action).HasMaxLength(80);
            e.Property(x => x.Target).HasMaxLength(160);
            e.Property(x => x.Details).HasMaxLength(600);
        });
    }
}
