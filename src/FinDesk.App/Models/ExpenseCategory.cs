using System.ComponentModel.DataAnnotations;

namespace FinDesk.App.Models;

/// <summary>
/// Categorizes petty cash expenses for reporting and audit grouping.
/// </summary>
public class ExpenseCategory
{
    public int Id { get; set; }

    [Required]
    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(240)]
    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public bool IsDemoData { get; set; }

    public ICollection<PettyCashExpense> Expenses { get; set; } = new List<PettyCashExpense>();
}
