using Microsoft.EntityFrameworkCore;
using Uplift.API.Models;

namespace Uplift.API.Data;

public class UpliftDbContext(
    DbContextOptions<UpliftDbContext> options
) : DbContext(options)
{
    public DbSet<Debt> Debts => Set<Debt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var debt = modelBuilder.Entity<Debt>();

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