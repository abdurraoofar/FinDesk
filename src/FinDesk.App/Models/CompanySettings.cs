using System.ComponentModel.DataAnnotations;

namespace FinDesk.App.Models;

/// <summary>
/// Stores company profile, currency configuration, and demo data disclosure settings.
/// </summary>
public class CompanySettings
{
    public int Id { get; set; }

    [Required]
    [MaxLength(160)]
    public string CompanyName { get; set; } = string.Empty;

    [Required]
    [MaxLength(10)]
    public string CurrencyCode { get; set; } = "INR";

    [Required]
    [MaxLength(10)]
    public string CurrencySymbol { get; set; } = "₹";

    [MaxLength(600)]
    public string DemoInformation { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
