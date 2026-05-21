using Microsoft.EntityFrameworkCore;

using StripeSubsDemo.Models;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) {}

    public DbSet<User> Users => Set<User>();
    public DbSet<CustomerMap> CustomerMaps => Set<CustomerMap>();
    public DbSet<SubscriptionRecord> Subscriptions => Set<SubscriptionRecord>();
    public DbSet<PriceRecord> Prices => Set<PriceRecord>();
    public DbSet<PaymentRecord> PaymentRecords => Set<PaymentRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .Property(x => x.Email)
            .HasMaxLength(256);

        modelBuilder.Entity<User>()
            .HasIndex(x => x.Email)
            .IsUnique();

        modelBuilder.Entity<CustomerMap>()
            .Property(x => x.StripeCustomerId)
            .HasMaxLength(128);

        modelBuilder.Entity<CustomerMap>()
            .HasIndex(x => x.StripeCustomerId)
            .IsUnique();

        modelBuilder.Entity<SubscriptionRecord>()
            .Property(x => x.StripeCustomerId)
            .HasMaxLength(128);

        modelBuilder.Entity<SubscriptionRecord>()
            .Property(x => x.StripeSubscriptionId)
            .HasMaxLength(128);

        modelBuilder.Entity<SubscriptionRecord>()
            .Property(x => x.StripePriceId)
            .HasMaxLength(128);

        modelBuilder.Entity<SubscriptionRecord>()
            .Property(x => x.Status)
            .HasMaxLength(64);

        modelBuilder.Entity<SubscriptionRecord>()
            .Property(x => x.LatestInvoiceId)
            .HasMaxLength(128);

        modelBuilder.Entity<SubscriptionRecord>()
            .HasIndex(x => x.StripeSubscriptionId)
            .IsUnique();

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.StripeEventId)
            .HasMaxLength(128);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.StripeInvoiceId)
            .HasMaxLength(128);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.StripePaymentIntentId)
            .HasMaxLength(128);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.StripeCustomerId)
            .HasMaxLength(128);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.StripeSubscriptionId)
            .HasMaxLength(128);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.Currency)
            .HasMaxLength(16);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.Status)
            .HasMaxLength(64);

        modelBuilder.Entity<PaymentRecord>()
            .Property(x => x.FailureMessage)
            .HasMaxLength(512);

        modelBuilder.Entity<PaymentRecord>()
            .HasIndex(x => x.StripeEventId)
            .IsUnique();

        modelBuilder.Entity<PaymentRecord>()
            .HasIndex(x => x.StripeInvoiceId)
            .IsUnique();
    }
}