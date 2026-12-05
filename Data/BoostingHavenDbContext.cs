using BoostingHaven.Models;
using Microsoft.EntityFrameworkCore;

namespace BoostingHaven.Data;

public class BoostingHavenDbContext : DbContext
{
    public BoostingHavenDbContext(DbContextOptions<BoostingHavenDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<ExternalAccount> ExternalAccounts => Set<ExternalAccount>();
    public DbSet<ServiceEntity> Services => Set<ServiceEntity>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<OrderAttachment> OrderAttachments => Set<OrderAttachment>();
    public DbSet<OrderSessionToken> OrderSessionTokens => Set<OrderSessionToken>();
    public DbSet<PlayerProfile> PlayerProfiles => Set<PlayerProfile>();
    public DbSet<PlayerEarning> PlayerEarnings => Set<PlayerEarning>();
    public DbSet<OrderMatchLog> OrderMatchLogs => Set<OrderMatchLog>();
    public DbSet<OrderProof> OrderProofs => Set<OrderProof>();
    public DbSet<OrderAuditLog> OrderAuditLogs => Set<OrderAuditLog>();
    public DbSet<OrderMessage> OrderMessages => Set<OrderMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 0. SQL Server error 1785 (multiple cascade paths) se bachne ke liye
        //    pehle saari FKs Restrict (NO ACTION). Neeche sirf safe wali Cascade ki gayi hain.
        foreach (var fk in modelBuilder.Model.GetEntityTypes()
                     .SelectMany(e => e.GetForeignKeys())
                     .Where(fk => !fk.IsOwnership))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }

        // 1. User Indexes
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(u => u.GoogleSubjectId);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.DiscordUserId);

        // 2. ExternalAccount Indexes
        modelBuilder.Entity<ExternalAccount>()
            .HasIndex(ea => new { ea.Provider, ea.ProviderSubjectId })
            .IsUnique();

        // 3. Order Indexes
        modelBuilder.Entity<Order>()
            .HasIndex(o => o.OrderNumber)
            .IsUnique();

        modelBuilder.Entity<Order>()
            .HasIndex(o => o.WhatsAppReference);

        modelBuilder.Entity<Order>()
            .HasIndex(o => o.Status);

        modelBuilder.Entity<Order>()
            .HasIndex(o => o.CreatedAt);

        // 4. Relationships

        // Order -> User: dono FKs Restrict (SetNull se 1785 aata tha)
        modelBuilder.Entity<Order>()
            .HasOne(o => o.User)
            .WithMany(u => u.Orders)
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Order>()
            .HasOne(o => o.AssignedPlayer)
            .WithMany()
            .HasForeignKey(o => o.AssignedPlayerId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // Order delete hone pe uske children khud delete (single path, safe)
        modelBuilder.Entity<Order>()
            .HasMany(o => o.OrderDetails)
            .WithOne(d => d.Order)
            .HasForeignKey(d => d.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasMany(o => o.StatusHistory)
            .WithOne(h => h.Order)
            .HasForeignKey(h => h.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasMany(o => o.Attachments)
            .WithOne(a => a.Order)
            .HasForeignKey(a => a.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasMany(o => o.MatchLogs)
            .WithOne(m => m.Order)
            .HasForeignKey(m => m.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasMany(o => o.Proofs)
            .WithOne(p => p.Order)
            .HasForeignKey(p => p.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasMany(o => o.AuditLogs)
            .WithOne(a => a.Order)
            .HasForeignKey(a => a.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasMany(o => o.Messages)
            .WithOne(m => m.Order)
            .HasForeignKey(m => m.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<User>()
            .HasMany(u => u.ExternalAccounts)
            .WithOne(ea => ea.User)
            .HasForeignKey(ea => ea.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}