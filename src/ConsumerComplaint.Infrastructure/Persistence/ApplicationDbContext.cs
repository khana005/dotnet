using ConsumerComplaint.Domain.Common;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ConsumerComplaint.Infrastructure.Persistence;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<ConsumerProfile> ConsumerProfiles => Set<ConsumerProfile>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyRepresentative> CompanyRepresentatives => Set<CompanyRepresentative>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<ComplaintCategory> ComplaintCategories => Set<ComplaintCategory>();
    public DbSet<SLAPolicy> SLAPolicies => Set<SLAPolicy>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<ComplaintAttachment> ComplaintAttachments => Set<ComplaintAttachment>();
    public DbSet<ComplaintMessage> ComplaintMessages => Set<ComplaintMessage>();
    public DbSet<ComplaintStatusHistory> ComplaintStatusHistories => Set<ComplaintStatusHistory>();
    public DbSet<EscalationHistory> EscalationHistories => Set<EscalationHistory>();
    public DbSet<CorrectiveAction> CorrectiveActions => Set<CorrectiveAction>();
    public DbSet<ComplaintFeedback> ComplaintFeedbacks => Set<ComplaintFeedback>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Soft-delete query filters
        builder.Entity<ConsumerProfile>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Company>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<CompanyRepresentative>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Product>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<ProductReview>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<ComplaintCategory>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<SLAPolicy>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Complaint>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<ComplaintAttachment>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<ComplaintMessage>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<ComplaintStatusHistory>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<EscalationHistory>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<CorrectiveAction>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<ComplaintFeedback>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<Notification>().HasQueryFilter(e => !e.IsDeleted);
        builder.Entity<PlatformSetting>().HasQueryFilter(e => !e.IsDeleted);

        // ConsumerProfile
        builder.Entity<ConsumerProfile>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.HasOne<ApplicationUser>().WithOne().HasForeignKey<ConsumerProfile>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // Company
        builder.Entity<Company>(e =>
        {
            e.HasIndex(x => x.RegistrationNumber).IsUnique();
            e.HasIndex(x => new { x.IsVerified, x.IsActive });
            e.Property(x => x.Name).HasMaxLength(180).IsRequired();
            e.Property(x => x.RegistrationNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.SupportEmail).HasMaxLength(180).IsRequired();
            e.Property(x => x.Industry).HasMaxLength(100).IsRequired();
        });

        // CompanyRepresentative
        builder.Entity<CompanyRepresentative>(e =>
        {
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.CompanyId);
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Company).WithMany(c => c.Representatives).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithOne().HasForeignKey<CompanyRepresentative>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ComplaintCategory
        builder.Entity<ComplaintCategory>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.HasOne(x => x.ParentCategory).WithMany(x => x.Subcategories).HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        // Product
        builder.Entity<Product>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.SkuOrModel }).IsUnique();
            e.Property(x => x.Name).HasMaxLength(180).IsRequired();
            e.Property(x => x.SkuOrModel).HasMaxLength(80).IsRequired();
            e.HasOne(x => x.Company).WithMany(c => c.Products).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany(c => c.Products).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ProductReview>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.ConsumerId }).IsUnique();
            e.HasIndex(x => x.ComplaintId).IsUnique();
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.ReviewText).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.Product).WithMany(p => p.Reviews).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Consumer).WithMany(c => c.ProductReviews).HasForeignKey(x => x.ConsumerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Complaint).WithOne().HasForeignKey<ProductReview>(x => x.ComplaintId).OnDelete(DeleteBehavior.Restrict);
        });

        // SLAPolicy
        builder.Entity<SLAPolicy>(e =>
        {
            e.HasIndex(x => x.Priority).IsUnique();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        // Complaint
        builder.Entity<Complaint>(e =>
        {
            e.HasIndex(x => x.ReferenceNumber).IsUnique();
            e.HasIndex(x => new { x.Status, x.SlaDeadlineUtc });
            e.HasIndex(x => new { x.CompanyId, x.Status, x.CreatedAtUtc });
            e.HasIndex(x => new { x.ConsumerId, x.CreatedAtUtc });
            e.HasIndex(x => x.CategoryId);

            e.Property(x => x.ReferenceNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            e.Property(x => x.PurchaseAmount).HasPrecision(18, 2);
            e.Property(x => x.InvoiceNumber).HasMaxLength(100);
            e.Property(x => x.DeviceModel).HasMaxLength(150);
            e.Property(x => x.BatchLotNumber).HasMaxLength(100);
            e.Property(x => x.ManufacturerName).HasMaxLength(180);

            e.HasOne(x => x.Consumer).WithMany(c => c.Complaints).HasForeignKey(x => x.ConsumerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Company).WithMany(c => c.Complaints).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Product).WithMany(p => p.Complaints).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany(c => c.Complaints).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Subcategory).WithMany(c => c.SubcategoryComplaints).HasForeignKey(x => x.SubcategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedRepresentative).WithMany(r => r.AssignedComplaints).HasForeignKey(x => x.AssignedRepresentativeId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.PossibleDuplicateOf).WithMany().HasForeignKey(x => x.PossibleDuplicateOfId).OnDelete(DeleteBehavior.Restrict);
        });

        // ComplaintAttachment
        builder.Entity<ComplaintAttachment>(e =>
        {
            e.HasIndex(x => x.ComplaintId);
            e.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.StoredFileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.Complaint).WithMany(c => c.Attachments).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        });

        // ComplaintMessage
        builder.Entity<ComplaintMessage>(e =>
        {
            e.HasIndex(x => new { x.ComplaintId, x.CreatedAtUtc });
            e.Property(x => x.MessageText).HasMaxLength(2500).IsRequired();
            e.HasOne(x => x.Complaint).WithMany(c => c.Messages).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        });

        // ComplaintStatusHistory
        builder.Entity<ComplaintStatusHistory>(e =>
        {
            e.HasIndex(x => new { x.ComplaintId, x.ChangedAtUtc });
            e.HasOne(x => x.Complaint).WithMany(c => c.StatusHistory).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        });

        // EscalationHistory
        builder.Entity<EscalationHistory>(e =>
        {
            e.HasIndex(x => new { x.ComplaintId, x.EscalatedAtUtc });
            e.HasOne(x => x.Complaint).WithMany(c => c.Escalations).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
        });

        // CorrectiveAction
        builder.Entity<CorrectiveAction>(e =>
        {
            e.HasIndex(x => x.ComplaintId);
            e.HasOne(x => x.Complaint).WithMany(c => c.CorrectiveActions).HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.RecordedByRepresentative).WithMany(r => r.RecordedCorrectiveActions).HasForeignKey(x => x.RecordedByRepresentativeId).OnDelete(DeleteBehavior.Restrict);
        });

        // ComplaintFeedback
        builder.Entity<ComplaintFeedback>(e =>
        {
            e.HasIndex(x => x.ComplaintId).IsUnique();
            e.HasOne(x => x.Complaint).WithOne(c => c.Feedback).HasForeignKey<ComplaintFeedback>(x => x.ComplaintId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Consumer).WithMany(c => c.Feedbacks).HasForeignKey(x => x.ConsumerId).OnDelete(DeleteBehavior.Restrict);
        });

        // Notification
        builder.Entity<Notification>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAtUtc });
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Message).HasMaxLength(1000).IsRequired();
            e.HasOne(x => x.Complaint).WithMany().HasForeignKey(x => x.ComplaintId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // AuditLog
        builder.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => new { x.TimestampUtc, x.EntityType });
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        });

        // PlatformSetting
        builder.Entity<PlatformSetting>(e =>
        {
            e.HasIndex(x => x.SettingKey).IsUnique();
            e.Property(x => x.SettingKey).HasMaxLength(120).IsRequired();
            e.Property(x => x.SettingValue).HasMaxLength(1000).IsRequired();
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAtUtc == default)
                    entry.Entity.CreatedAtUtc = now;
                entry.Entity.UpdatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}
