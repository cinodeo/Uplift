using Microsoft.EntityFrameworkCore;
using Uplift.API.Models;

namespace Uplift.API.Data;

public class UpliftDbContext(
    DbContextOptions<UpliftDbContext> options
) : DbContext(options)
{
    public DbSet<Debt> Debts => Set<Debt>();

    public DbSet<PaymentEntry> PaymentEntries => Set<PaymentEntry>();

    public DbSet<GardenItem> GardenItems => Set<GardenItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var item = modelBuilder.Entity<GardenItem>();
        item.HasKey(i => i.Code);
        item.HasIndex(i => i.Slot).IsUnique().HasFilter(""" "Equipped" """);
        item.ToTable(table =>
        {
            table.HasCheckConstraint("CK_GardenItems_Price", """ "PricePaid" > 0 """);
            table.HasCheckConstraint("CK_GardenItems_Slot", """ "Slot" IN ('head','eyes','neck') """);
        });

        var entry = modelBuilder.Entity<PaymentEntry>();
        entry.HasKey(e => new { e.DebtId, e.Sequence });
        entry.HasIndex(e => new { e.DebtId, e.RequestId }).IsUnique();
        entry.HasIndex(e => new { e.DebtId, e.Replaces }).IsUnique();
        entry.HasOne<Debt>().WithMany().HasForeignKey(e => e.DebtId).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne<PaymentEntry>().WithMany().HasForeignKey(e => new { e.DebtId, e.Replaces })
            .OnDelete(DeleteBehavior.Restrict);
        entry.Property(e => e.Amount).HasPrecision(18, 2);
        entry.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Entry_Amount", """
                ("Kind" IN ('payment','fee','waiver','increase','decrease')
                  AND "Amount" IS NOT NULL AND "Amount" BETWEEN 0.01 AND 999999999)
                OR ("Kind" IN ('settlement','undo') AND "Amount" IS NULL)
                """);
            table.HasCheckConstraint("CK_Entry_Link", """
                "Sequence" > 0 AND ("Replaces" IS NULL OR "Replaces" < "Sequence")
                AND ("Kind" <> 'undo' OR "Replaces" IS NOT NULL)
                AND ("InstallmentDue" IS NULL OR ("Kind" = 'payment' AND "Replaces" IS NULL))
                """);
        });

        var debt = modelBuilder.Entity<Debt>();

        debt.Property(x => x.InterestPeriod).HasDefaultValue("unknown");
        debt.Property(x => x.ConfirmedBalance).HasPrecision(18, 2);
        debt.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Debts_PathPriority", """ "PathPriority" > 0 """);
            table.HasCheckConstraint("CK_Debts_Period",
                """ "InterestPeriod" IN ('unknown','monthly','annual') """);
            table.HasCheckConstraint("CK_Debts_Snapshot",
                """ ("ConfirmedBalance" IS NOT NULL AND "BalanceAsOf" IS NOT NULL AND "ConfirmedBalance" BETWEEN 0 AND 999999999) OR ("ConfirmedBalance" IS NULL AND "BalanceAsOf" IS NULL) """);
        });

        debt.Property(x => x.CreditorName)
            .HasMaxLength(200)
            .IsRequired();

        debt.Property(x => x.PrincipalAmount)
            .HasPrecision(18, 2);

        debt.Property(x => x.InterestRate)
            .HasPrecision(9, 4);

        debt.Property(x => x.TotalPayable)
            .HasPrecision(18, 2);

        debt.Property(x => x.MonthlyPayment)
            .HasPrecision(18, 2);
    }
}