using FinDesk.App.Models;
using Microsoft.EntityFrameworkCore;

namespace FinDesk.App.Data;

/// <summary>
/// Ensures the SQLite database exists and seeds fictional demonstration records on first launch.
/// </summary>
public static class DbInitializer
{
    public const string DefaultDemoNotice =
        "DEMO NOTICE: Pre-loaded records (Meridian Apex Trading Pvt. Ltd., Head Office Petty Cash ₹20,000.00, " +
        "and ₹5,000.00 in sample expenses leaving ₹15,000.00) are fictional demonstration data marked with [DEMO].";

    public static async Task InitializeAsync(FinDeskDbContext context, CancellationToken ct = default)
    {
        await context.Database.EnsureCreatedAsync(ct);

        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        if (!await context.CompanySettings.AnyAsync(ct))
        {
            context.CompanySettings.Add(new CompanySettings
            {
                CompanyName = "Meridian Apex Trading Pvt. Ltd. (Fictional Demo)",
                CurrencyCode = "INR",
                CurrencySymbol = "₹",
                DemoInformation = DefaultDemoNotice,
                UpdatedAt = DateTime.Now
            });
            await context.SaveChangesAsync(ct);
        }

        if (!await context.ExpenseCategories.AnyAsync(ct))
        {
            var categories = new[]
            {
                new ExpenseCategory { Name = "Stationery", Description = "Paper, pens, toner, and office supplies", IsActive = true, IsDemoData = true },
                new ExpenseCategory { Name = "Transportation", Description = "Local travel, fuel, courier, and conveyance", IsActive = true, IsDemoData = true },
                new ExpenseCategory { Name = "Food", Description = "Tea, coffee, staff refreshments, and working meals", IsActive = true, IsDemoData = true },
                new ExpenseCategory { Name = "Office Maintenance", Description = "Repairs, housekeeping, and facility upkeep", IsActive = true, IsDemoData = true },
                new ExpenseCategory { Name = "Utilities & Postage", Description = "Internet top-ups, postal stamps, and minor utility bills", IsActive = true, IsDemoData = true },
                new ExpenseCategory { Name = "Miscellaneous", Description = "Other approved petty cash disbursements", IsActive = true, IsDemoData = true }
            };

            context.ExpenseCategories.AddRange(categories);
            await context.SaveChangesAsync(ct);
        }

        if (!await context.ImprestFunds.AnyAsync(ct))
        {
            var today = DateTime.Today;
            var demoFund = new ImprestFund
            {
                Name = "Head Office Petty Cash (DEMO)",
                Code = "IMP-DEMO-01",
                InitialBalance = 20000.00m,
                Description = "[DEMO] Fictional demonstration imprest fund for head office petty cash.",
                CreatedAt = today.AddDays(-7),
                IsActive = true,
                IsDemoData = true
            };

            context.ImprestFunds.Add(demoFund);
            await context.SaveChangesAsync(ct);

            var categoryMap = await context.ExpenseCategories
                .ToDictionaryAsync(c => c.Name, c => c.Id, ct);

            var demoExpenses = new[]
            {
                new PettyCashExpense
                {
                    ImprestFundId = demoFund.Id,
                    ExpenseCategoryId = categoryMap["Stationery"],
                    Amount = 1500.00m,
                    Description = "[DEMO] Copier paper reams, printer toner, and desk stationery",
                    ExpenseDate = today.AddDays(-5),
                    VoucherNumber = "VCH-DEMO-001",
                    CreatedAt = today.AddDays(-5).AddHours(11),
                    IsDemoData = true
                },
                new PettyCashExpense
                {
                    ImprestFundId = demoFund.Id,
                    ExpenseCategoryId = categoryMap["Transportation"],
                    Amount = 1000.00m,
                    Description = "[DEMO] Client document courier & local conveyance reimbursement",
                    ExpenseDate = today.AddDays(-4),
                    VoucherNumber = "VCH-DEMO-002",
                    CreatedAt = today.AddDays(-4).AddHours(15),
                    IsDemoData = true
                },
                new PettyCashExpense
                {
                    ImprestFundId = demoFund.Id,
                    ExpenseCategoryId = categoryMap["Food"],
                    Amount = 500.00m,
                    Description = "[DEMO] Pantry tea, coffee, and visitor refreshments",
                    ExpenseDate = today.AddDays(-2),
                    VoucherNumber = "VCH-DEMO-003",
                    CreatedAt = today.AddDays(-2).AddHours(16),
                    IsDemoData = true
                },
                new PettyCashExpense
                {
                    ImprestFundId = demoFund.Id,
                    ExpenseCategoryId = categoryMap["Office Maintenance"],
                    Amount = 2000.00m,
                    Description = "[DEMO] Reception AC servicing and electrical fixture repair",
                    ExpenseDate = today.AddDays(-1),
                    VoucherNumber = "VCH-DEMO-004",
                    CreatedAt = today.AddDays(-1).AddHours(14),
                    IsDemoData = true
                }
            };

            context.PettyCashExpenses.AddRange(demoExpenses);
            await context.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Explicitly clears all financial records and re-seeds the fictional demonstration dataset.
    /// Should only be invoked after explicit user confirmation.
    /// </summary>
    public static async Task ResetToDemoDataAsync(FinDeskDbContext context, CancellationToken ct = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        context.PettyCashExpenses.RemoveRange(context.PettyCashExpenses);
        context.CashReplenishments.RemoveRange(context.CashReplenishments);
        context.ImprestFunds.RemoveRange(context.ImprestFunds);
        context.ExpenseCategories.RemoveRange(context.ExpenseCategories);
        context.CompanySettings.RemoveRange(context.CompanySettings);

        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await InitializeAsync(context, ct);
    }
}
