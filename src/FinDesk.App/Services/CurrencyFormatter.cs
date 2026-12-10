using System.Globalization;

namespace FinDesk.App.Services;

/// <summary>
/// Formats decimal monetary values using Indian numbering conventions and configurable currency symbol.
/// </summary>
public static class CurrencyFormatter
{
    private static readonly CultureInfo IndianCulture = new("en-IN");

    public static string CurrentSymbol { get; set; } = "₹";

    public static string Format(decimal amount, string? symbolOverride = null)
    {
        var symbol = string.IsNullOrWhiteSpace(symbolOverride) ? CurrentSymbol : symbolOverride;
        var absFormatted = Math.Abs(amount).ToString("#,##0.00", IndianCulture);
        return amount < 0 ? $"-{symbol}{absFormatted}" : $"{symbol}{absFormatted}";
    }
}
