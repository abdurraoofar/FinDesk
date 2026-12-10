using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FinDesk.App.Models;

/// <summary>
/// Represents a petty cash imprest fund with an initial allocation and tracked movements.
/// </summary>
public class ImprestFund
{
    public int Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal InitialBalance { get; set; }

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public bool IsActive { get; set; } = true;

    public bool IsDemoData { get; set; }

    public ICollection<PettyCashExpense> Expenses { get; set; } = new List<PettyCashExpense>();
    public ICollection<CashReplenishment> Replenishments { get; set; } = new List<CashReplenishment>();
}
