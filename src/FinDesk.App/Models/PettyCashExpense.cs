using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FinDesk.App.Models;

/// <summary>
/// Represents an immutable petty cash expense voucher drawn from an imprest fund.
/// </summary>
public class PettyCashExpense
{
    public int Id { get; set; }

    public int ImprestFundId { get; set; }
    public ImprestFund? ImprestFund { get; set; }

    public int ExpenseCategoryId { get; set; }
    public ExpenseCategory? ExpenseCategory { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required]
    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    public DateTime ExpenseDate { get; set; } = DateTime.Today;

    [Required]
    [MaxLength(60)]
    public string VoucherNumber { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public bool IsDemoData { get; set; }
}
