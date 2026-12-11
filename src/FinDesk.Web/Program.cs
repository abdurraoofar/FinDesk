using System.Text;
using FinDesk.App.Data;
using FinDesk.App.Services;
using FinDesk.Web.Components;
using FinDesk.Web.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var configuredDbPath = Environment.GetEnvironmentVariable("FINDESK_DB_PATH");
string dbPath;
if (!string.IsNullOrWhiteSpace(configuredDbPath))
{
    dbPath = configuredDbPath;
}
else
{
    var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var folder = string.IsNullOrWhiteSpace(localAppData)
        ? Path.Combine(AppContext.BaseDirectory, "data")
        : Path.Combine(localAppData, "FinDeskWeb");
    Directory.CreateDirectory(folder);
    dbPath = Path.Combine(folder, "findesk.db");
}

var dbDir = Path.GetDirectoryName(dbPath);
if (!string.IsNullOrWhiteSpace(dbDir))
    Directory.CreateDirectory(dbDir);

builder.Services.AddDbContextFactory<FinDeskDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

builder.Services.AddSingleton<IFinDeskService>(sp =>
    new FinDeskService(
        sp.GetRequiredService<IDbContextFactory<FinDeskDbContext>>(),
        dbPath));

builder.Services.AddScoped<WebHeaderNotifier>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var service = scope.ServiceProvider.GetRequiredService<IFinDeskService>();
    await service.InitializeAsync();
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStaticFiles();
app.UseAntiforgery();
app.MapStaticAssets();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "FinDesk.Web" }));

app.MapGet("/api/reports/pdf", async (IFinDeskService service, int? fundId, DateTime? from, DateTime? to) =>
{
    var data = await service.GetReportsAsync(from, to, fundId);
    var filterSummary = $"{(fundId.HasValue ? $"Fund #{fundId}" : "All Imprest Funds")} | {(from?.ToString("dd MMM yyyy") ?? "Start")} to {(to?.ToString("dd MMM yyyy") ?? "Present")}";
    var tempFile = Path.Combine(Path.GetTempPath(), $"findesk_{Guid.NewGuid():N}.pdf");
    try
    {
        PdfReportExporter.Export(data, filterSummary, tempFile);
        var bytes = await File.ReadAllBytesAsync(tempFile);
        return Results.File(bytes, "application/pdf", $"FinDesk_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
    }
    finally
    {
        if (File.Exists(tempFile)) File.Delete(tempFile);
    }
});

app.MapGet("/api/reports/csv", async (IFinDeskService service, int? fundId, DateTime? from, DateTime? to) =>
{
    var data = await service.GetReportsAsync(from, to, fundId);
    var sb = new StringBuilder();
    sb.AppendLine("FinDesk Imprest & Petty Cash Report");
    sb.AppendLine($"Generated,{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    sb.AppendLine();
    sb.AppendLine("CASH BALANCE STATEMENT");
    sb.AppendLine("Code,Fund Name,Initial Allocation,Replenishments,Expenses,Available Balance");
    foreach (var f in data.CashBalanceStatement)
        sb.AppendLine($"\"{f.Code}\",\"{f.Name.Replace("\"", "\"\"")}\",{f.InitialBalance:F2},{f.TotalReplenishments:F2},{f.TotalExpenses:F2},{f.AvailableBalance:F2}");
    sb.AppendLine();
    sb.AppendLine("CATEGORY-WISE EXPENSE BREAKDOWN");
    sb.AppendLine("Category,Transactions,Total Amount,Share %");
    foreach (var c in data.CategoryBreakdown)
        sb.AppendLine($"\"{c.CategoryName.Replace("\"", "\"\"")}\",{c.TransactionCount},{c.TotalAmount:F2},{c.SharePercentage:F1}%");
    sb.AppendLine();
    sb.AppendLine("TRANSACTION STATEMENT");
    sb.AppendLine("Date,Reference/Voucher,Type,Imprest Fund,Category,Description,Amount");
    foreach (var t in data.TransactionStatement)
    {
        var signed = t.IsExpense ? -t.Amount : t.Amount;
        sb.AppendLine($"{t.Date:yyyy-MM-dd},\"{t.ReferenceOrVoucher}\",\"{t.TypeLabel}\",\"{t.ImprestFundName.Replace("\"", "\"\"")}\",\"{t.CategoryName.Replace("\"", "\"\"")}\",\"{t.Description.Replace("\"", "\"\"")}\",{signed:F2}");
    }

    var bytes = Encoding.UTF8.GetBytes(sb.ToString());
    return Results.File(bytes, "text/csv", $"FinDesk_Report_{DateTime.Now:yyyyMMdd_HHmm}.csv");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
