using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FinDesk.App.Models;

/// <summary>
/// Represents a cash replenishment (top-up) added into an imprest fund.
/// </summary>
public class CashReplenishment
{
    public int Id { get; set; }

    public int ImprestFundId { get; set; }
    public ImprestFund? ImprestFund { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    public DateTime ReplenishmentDate { get; set; } = DateTime.Today;

    [Required]
    [MaxLength(60)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Notes { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public bool IsDemoData { get; set; }
}
