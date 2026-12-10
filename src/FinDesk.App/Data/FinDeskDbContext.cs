using FinDesk.App.Models;
using Microsoft.EntityFrameworkCore;

namespace FinDesk.App.Data;

public class FinDeskDbContext : DbContext
{
    public FinDeskDbContext(DbContextOptions<FinDeskDbContext> options) : base(options)
    {
    }

    public DbSet<ImprestFund> ImprestFunds => Set<ImprestFund>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<PettyCashExpense> PettyCashExpenses => Set<PettyCashExpense>();
    public DbSet<CashReplenishment> CashReplenishments => Set<CashReplenishment>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ImprestFund>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.InitialBalance).HasPrecision(18, 2);
        });

        modelBuilder.Entity<ExpenseCategory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
        });

        modelBuilder.Entity<PettyCashExpense>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.VoucherNumber).IsUnique();
            entity.Property(e => e.Amount).HasPrecision(18, 2);

            entity.HasOne(e => e.ImprestFund)
                .WithMany(f => f.Expenses)
                .HasForeignKey(e => e.ImprestFundId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ExpenseCategory)
                .WithMany(c => c.Expenses)
                .HasForeignKey(e => e.ExpenseCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashReplenishment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ReferenceNumber).IsUnique();
            entity.Property(e => e.Amount).HasPrecision(18, 2);

            entity.HasOne(e => e.ImprestFund)
                .WithMany(f => f.Replenishments)
                .HasForeignKey(e => e.ImprestFundId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CompanySettings>(entity =>
        {
            entity.HasKey(e => e.Id);
        });
    }
}
