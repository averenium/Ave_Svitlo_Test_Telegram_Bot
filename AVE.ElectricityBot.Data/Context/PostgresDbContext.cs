using AVE.ElectricityBot.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace AVE.ElectricityBot.Data.Context;

/// <summary>
/// DbContext для PostgreSQL / TimescaleDB
/// </summary>
public class PostgresDbContext : DbContext
{
    public PostgresDbContext(DbContextOptions<PostgresDbContext> options) : base(options)
    {
    }

    public DbSet<ScheduleHistory> ScheduleHistory { get; set; }
    public DbSet<BotUser> Users { get; set; }
    public DbSet<ChannelScrapingState> ChannelScrapingStates { get; set; }

    /// <summary>
    /// Точки моніторингу світла (svitlobot) з поточним станом
    /// </summary>
    public DbSet<LightPoint> LightPoints { get; set; }

    /// <summary>
    /// Історія змін стану точок моніторингу світла
    /// </summary>
    public DbSet<LightPointStatusChange> LightPointStatusChanges { get; set; }

    /// <summary>
    /// Довідник груп відключень (ДТЕК 1.1–18.2, ЦЕК 1.1–6.2)
    /// </summary>
    public DbSet<OutageGroup> OutageGroups { get; set; }

    /// <summary>
    /// Екстрені відключення (місто або група) та їхні джерела
    /// </summary>
    public DbSet<OutageEvent> OutageEvents { get; set; }
    public DbSet<OutageEventSource> OutageEventSources { get; set; }

    /// <summary>
    /// Ручні правки точок моніторингу
    /// </summary>
    public DbSet<LightPointOverride> LightPointOverrides { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OutageGroup>().HasData(OutageGroup.Seed());

        // FK на довідник груп без навігаційних властивостей: ScheduleHistory спільна з Cosmos-контекстом,
        // де довідника немає
        modelBuilder.Entity<ScheduleHistory>()
            .HasOne<OutageGroup>().WithMany().HasForeignKey(h => h.GroupId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<LightPoint>()
            .HasOne<OutageGroup>().WithMany().HasForeignKey(p => p.GroupId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<LightPointStatusChange>()
            .HasOne<OutageGroup>().WithMany().HasForeignKey(c => c.GroupId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OutageEvent>()
            .HasOne<OutageGroup>().WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OutageEvent>()
            .HasMany(e => e.Sources).WithOne().HasForeignKey(s => s.EventId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<LightPointOverride>()
            .HasOne<OutageGroup>().WithMany().HasForeignKey(o => o.GroupId).OnDelete(DeleteBehavior.Restrict);

        // Налаштування BotUser owned entities як JSON (для автоматичного відстеження змін)
        modelBuilder.Entity<BotUser>(entity =>
        {
            // Settings зберігається як JSONB з автоматичним change tracking
            entity.OwnsOne(u => u.Settings, ownedNavigationBuilder =>
            {
                ownedNavigationBuilder.ToJson("settings");
            });

            // Address зберігається як JSONB з автоматичним change tracking
            entity.OwnsOne(u => u.Address, ownedNavigationBuilder =>
            {
                ownedNavigationBuilder.ToJson("address");
            });
        });
    }
}
