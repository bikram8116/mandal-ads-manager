
using Microsoft.EntityFrameworkCore;
using MandalAds.Api.Models;

namespace MandalAds.Api.Data;

public class AdsDbContext : DbContext
{
    public AdsDbContext(DbContextOptions<AdsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<AdGroup> AdGroups => Set<AdGroup>();

    public DbSet<Advertisement> Advertisements =>
        Set<Advertisement>();

    public DbSet<GoogleAdsConnection> GoogleAdsConnections =>
        Set<GoogleAdsConnection>();

    public DbSet<MetaAdsConnection> MetaAdsConnections =>
        Set<MetaAdsConnection>();

    public DbSet<LinkedInAdsConnection> LinkedInAdsConnections =>
        Set<LinkedInAdsConnection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GoogleAdsConnection>()
            .Property(connection => connection.Id)
            .ValueGeneratedNever();

        modelBuilder.Entity<MetaAdsConnection>()
            .Property(connection => connection.Id)
            .ValueGeneratedNever();

        modelBuilder.Entity<LinkedInAdsConnection>()
            .Property(connection => connection.Id)
            .ValueGeneratedNever();
    }
}
