using LoanPortal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoanPortal.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        b.Property(x => x.NationalIdNumber).HasMaxLength(15).IsRequired();
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.PhoneNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.PasswordHash).HasMaxLength(100).IsRequired();
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.HomeAddress).HasMaxLength(250);
        b.Property(x => x.City).HasMaxLength(60);
        b.Property(x => x.ResidencyStatus).HasMaxLength(50);
        b.Property(x => x.EmployerName).HasMaxLength(150);
        b.Property(x => x.BusinessName).HasMaxLength(150);
        b.Property(x => x.BusinessType).HasMaxLength(100);
        b.Property(x => x.BusinessRegistrationNo).HasMaxLength(50);

        b.HasIndex(x => x.Email).IsUnique();             // UC-01 E1 (emails are stored lower-case)
        b.HasIndex(x => x.NationalIdNumber).IsUnique();  // one account per CNIC
        b.HasIndex(x => new { x.Role, x.IsActive });

        b.HasMany(x => x.RefreshTokens).WithOne(t => t.User).HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("RefreshTokens");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ReplacedByTokenHash).HasMaxLength(64);
        b.Property(x => x.CreatedByIp).HasMaxLength(45);
        b.Property(x => x.RevokedAt).IsConcurrencyToken();
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.UserId, x.RevokedAt });
    }
}

internal sealed class KiborRateConfiguration : IEntityTypeConfiguration<KiborRate>
{
    public void Configure(EntityTypeBuilder<KiborRate> b)
    {
        b.ToTable("KiborRates");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Tenor).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Bid).HasPrecision(9, 4);
        b.Property(x => x.Offer).HasPrecision(9, 4);
        b.Property(x => x.Source).HasMaxLength(150).IsRequired();
        b.Ignore(x => x.Mid);
        b.HasIndex(x => new { x.EffectiveDate, x.Tenor }).IsUnique();
        b.HasIndex(x => new { x.Tenor, x.EffectiveDate });
    }
}

internal sealed class LoanProductConfiguration : IEntityTypeConfiguration<LoanProduct>
{
    public void Configure(EntityTypeBuilder<LoanProduct> b)
    {
        b.ToTable("LoanProducts");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.KiborTenor).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Spread).HasPrecision(9, 4);
        b.Property(x => x.ProcessingFeePercent).HasPrecision(9, 4);
        b.HasIndex(x => new { x.IsActive, x.Category });
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_LoanProducts_Amounts", "\"MinAmount\" > 0 AND \"MaxAmount\" >= \"MinAmount\"");
            t.HasCheckConstraint("CK_LoanProducts_Tenure", "\"MinTenureMonths\" >= 1 AND \"MaxTenureMonths\" >= \"MinTenureMonths\" AND \"MaxTenureMonths\" <= 360");
        });
    }
}

internal sealed class LoanApplicationConfiguration : IEntityTypeConfiguration<LoanApplication>
{
    public void Configure(EntityTypeBuilder<LoanApplication> b)
    {
        b.ToTable("LoanApplications", t =>
        {
            t.HasCheckConstraint("CK_LoanApplications_Amount", "\"RequestedAmount\" > 0");
            t.HasCheckConstraint("CK_LoanApplications_Tenure", "\"TenureMonths\" BETWEEN 1 AND 360");
        });
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ReferenceNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.Purpose).HasMaxLength(300);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.KiborTenor).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.KiborRate).HasPrecision(9, 4);
        b.Property(x => x.Spread).HasPrecision(9, 4);
        b.Property(x => x.AnnualInterestRate).HasPrecision(9, 4);
        b.Property(x => x.DebtBurdenRatio).HasPrecision(9, 2);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Ignore(x => x.TotalPaid);
        b.Ignore(x => x.OutstandingBalance);

        b.HasIndex(x => x.ReferenceNumber).IsUnique();
        b.HasIndex(x => new { x.CustomerId, x.Status });   // customer dashboard
        b.HasIndex(x => new { x.Status, x.SubmittedAt });  // admin triage queue

        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.LoanProduct).WithMany().HasForeignKey(x => x.LoanProductId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(x => x.Assignments).WithOne().HasForeignKey(x => x.LoanApplicationId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Documents).WithOne().HasForeignKey(x => x.LoanApplicationId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Payments).WithOne(p => p.LoanApplication).HasForeignKey(x => x.LoanApplicationId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.LoanApplicationId).OnDelete(DeleteBehavior.Cascade);

        b.Navigation(x => x.Assignments).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Documents).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OfficerAssignmentConfiguration : IEntityTypeConfiguration<OfficerAssignment>
{
    public void Configure(EntityTypeBuilder<OfficerAssignment> b)
    {
        b.ToTable("OfficerAssignments", t => t.HasCheckConstraint("CK_OfficerAssignments_Slot", "\"Slot\" IN (1, 2)"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Decision).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Comments).HasMaxLength(1000);
        b.HasOne(x => x.LoanOfficer).WithMany().HasForeignKey(x => x.LoanOfficerId).OnDelete(DeleteBehavior.Restrict);

        // FR-4.2 / UC-09 E1: two distinct officers, at most one per slot — enforced by the database itself.
        b.HasIndex(x => new { x.LoanApplicationId, x.LoanOfficerId }).IsUnique();
        b.HasIndex(x => new { x.LoanApplicationId, x.Slot }).IsUnique();
        b.HasIndex(x => new { x.LoanOfficerId, x.Decision });
    }
}

internal sealed class EncryptedDocumentConfiguration : IEntityTypeConfiguration<EncryptedDocument>
{
    public void Configure(EntityTypeBuilder<EncryptedDocument> b)
    {
        b.ToTable("Documents");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.OriginalFileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.EncryptionMetadata).HasMaxLength(100).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
        b.HasIndex(x => new { x.LoanApplicationId, x.DocumentType });
        b.HasIndex(x => new { x.UploadedByUserId, x.LoanApplicationId });
    }
}

internal sealed class PaymentLogConfiguration : IEntityTypeConfiguration<PaymentLog>
{
    public void Configure(EntityTypeBuilder<PaymentLog> b)
    {
        b.ToTable("PaymentLogs", t => t.HasCheckConstraint("CK_PaymentLogs_Amount", "\"AmountPaid\" > 0"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TransactionReference).HasMaxLength(50).IsRequired();
        b.HasOne(x => x.ReceiptDocument).WithMany().HasForeignKey(x => x.ReceiptDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.LoanApplicationId, x.TransactionReference }).IsUnique();
        b.HasIndex(x => x.ReceiptDocumentId).IsUnique();
        b.HasIndex(x => new { x.LoanApplicationId, x.PaymentDate });
    }
}

internal sealed class ApplicationEventConfiguration : IEntityTypeConfiguration<ApplicationEvent>
{
    public void Configure(EntityTypeBuilder<ApplicationEvent> b)
    {
        b.ToTable("ApplicationEvents");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.Description).HasMaxLength(600).IsRequired();
        b.Property(x => x.ActorName).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.LoanApplicationId, x.OccurredAt });
        b.HasIndex(x => x.OccurredAt);
    }
}
