using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartUniversity.Elibrary.Api.Models;

namespace SmartUniversity.Elibrary.Api.Data;

public sealed class ElibraryDbContext : DbContext, IDataProtectionKeyContext
{
    public ElibraryDbContext(DbContextOptions<ElibraryDbContext> options) : base(options)
    {
    }

    public DbSet<ExternalAccount> ExternalAccounts => Set<ExternalAccount>();
    public DbSet<AuthorProfile> AuthorProfiles => Set<AuthorProfile>();
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();
    public DbSet<SyncSetting> SyncSettings => Set<SyncSetting>();
    public DbSet<SyncJob> SyncJobs => Set<SyncJob>();
    public DbSet<ImportedPublication> ImportedPublications => Set<ImportedPublication>();
    public DbSet<SyncHistory> SyncHistories => Set<SyncHistory>();
    public DbSet<DeliveryBatch> DeliveryBatches => Set<DeliveryBatch>();
    public DbSet<AuthorMetricSnapshot> AuthorMetrics => Set<AuthorMetricSnapshot>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<ExternalAccount>(entity =>
        {
            entity.ToTable("ExternalAccounts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TeacherId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Login).HasMaxLength(256).IsRequired();
            entity.Property(x => x.ProviderType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ConnectionStatus).HasMaxLength(32).IsRequired();
            entity.Property(x => x.LastError).HasMaxLength(2000);
            entity.HasIndex(x => x.TeacherId);
            entity.HasIndex(x => new { x.TeacherId, x.IsActive });
            entity.HasOne(x => x.AuthorProfile)
                .WithOne(x => x.ExternalAccount!)
                .HasForeignKey<AuthorProfile>(x => x.ExternalAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuthorProfile>(entity =>
        {
            entity.ToTable("AuthorProfiles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AuthorId).HasMaxLength(64);
            entity.Property(x => x.SpinCode).HasMaxLength(64);
            entity.Property(x => x.Orcid).HasMaxLength(64);
            entity.Property(x => x.FullName).HasMaxLength(512);
            entity.Property(x => x.Organization).HasMaxLength(512);
            entity.Property(x => x.ProfileUrl).HasMaxLength(1024);
            entity.HasIndex(x => x.ExternalAccountId).IsUnique();
        });

        builder.Entity<AuthSession>(entity =>
        {
            entity.ToTable("AuthSessions");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ExternalAccountId);
            entity.HasOne(x => x.ExternalAccount)
                .WithMany(x => x.AuthSessions)
                .HasForeignKey(x => x.ExternalAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SyncSetting>(entity =>
        {
            entity.ToTable("SyncSettings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TeacherId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SyncInterval).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.TeacherId).IsUnique();
        });

        builder.Entity<SyncJob>(entity =>
        {
            entity.ToTable("SyncJobs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TeacherId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TriggerType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.CurrentStage).HasMaxLength(64);
            entity.Property(x => x.ErrorMessage).HasMaxLength(2000);
            entity.HasIndex(x => new { x.ExternalAccountId, x.Status });
            entity.HasIndex(x => x.TeacherId);
            entity.HasOne(x => x.ExternalAccount)
                .WithMany(x => x.SyncJobs)
                .HasForeignKey(x => x.ExternalAccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.History)
                .WithOne(x => x.SyncJob!)
                .HasForeignKey<SyncHistory>(x => x.SyncJobId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ImportedPublication>(entity =>
        {
            entity.ToTable("ImportedPublications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExternalPublicationId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.DOI).HasMaxLength(256);
            entity.Property(x => x.EDN).HasMaxLength(64);
            entity.Property(x => x.Title).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.PublicationType).HasMaxLength(64);
            entity.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => new { x.ExternalAccountId, x.ExternalPublicationId }).IsUnique();
            entity.HasOne(x => x.ExternalAccount)
                .WithMany(x => x.Publications)
                .HasForeignKey(x => x.ExternalAccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SyncHistory>(entity =>
        {
            entity.ToTable("SyncHistory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TeacherId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ResultStatus).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.TeacherId);
            entity.HasIndex(x => x.SyncJobId).IsUnique();
        });

        builder.Entity<DeliveryBatch>(entity =>
        {
            entity.ToTable("DeliveryBatches");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExternalBatchId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.DeliveryStatus).HasMaxLength(32).IsRequired();
            entity.Property(x => x.LastError).HasMaxLength(2000);
            entity.HasIndex(x => x.ExternalBatchId);
            entity.HasIndex(x => x.DeliveryStatus);
            entity.HasOne(x => x.SyncJob)
                .WithMany(x => x.DeliveryBatches)
                .HasForeignKey(x => x.SyncJobId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuthorMetricSnapshot>(entity =>
        {
            entity.ToTable("AuthorMetrics");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Value).HasMaxLength(128);
            entity.Property(x => x.Source).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.ExternalAccountId);
        });

        builder.Entity<DataProtectionKey>(entity =>
        {
            entity.ToTable("DataProtectionKeys");
        });
    }
}
