# FinDesk — Accounting & Imprest Management System

FinDesk is a standalone Windows desktop application built with **C#**, **.NET 10**, **WPF**, **MVVM**, **Entity Framework Core**, and **SQLite** for managing imprest funds, petty cash disbursements, cash replenishments, and financial reporting.

## Features

1. **Executive Dashboard**: Live KPIs for Total Imprest Allocation, Available Petty Cash, Total Expenses, Total Replenishments, recent transactions, category breakdown, and active imprest funds.
2. **Imprest Fund Management**: Create imprest funds with opening balances and inspect per-fund expenses and replenishments.
3. **Add Expense**: Record petty cash vouchers with category selection, date, voucher number, description, and strict real-time + transactional enforcement preventing expenses greater than available cash.
4. **Cash Replenishment**: Add cash top-ups with auto-generated reference numbers and immediate balance updates.
5. **Transactions Ledger**: Unified immutable audit ledger with search and filtering by fund, type (Expense / Replenishment), and date range.
6. **Financial Reports**: Total expense summary, category-wise expense breakdown, consolidated & fund-level Cash Balance Statement, monthly cash flow summary, and CSV export.
7. **Basic Settings**: Configure company name, INR (`₹`) currency display, inspect demo dataset documentation, view the SQLite file path, and optionally reset to the seeded demo dataset.

## Pre-Seeded Fictional Demonstration Data

On first launch, FinDesk initializes a local SQLite database at `%LocalApplicationData%\FinDesk\findesk.db` and seeds clearly tagged `[DEMO]` records:

- **Company**: `Meridian Apex Trading Pvt. Ltd. (Fictional Demo)`
- **Imprest Fund**: `Head Office Petty Cash (DEMO)` (`IMP-DEMO-01`) — **₹20,000.00**
- **Seeded Expenses**:
  - Stationery (`VCH-DEMO-001`): **₹1,500.00**
  - Transportation (`VCH-DEMO-002`): **₹1,000.00**
  - Food (`VCH-DEMO-003`): **₹500.00**
  - Office Maintenance (`VCH-DEMO-004`): **₹2,000.00**
- **Expected Remaining Cash**: **₹15,000.00**

## How to Run

From the repository root (`FinDesk`):

```powershell
dotnet run --project src/FinDesk.App/FinDesk.App.csproj
```

Or build and run the compiled executable:

```powershell
dotnet build
.\src\FinDesk.App\bin\Debug\net10.0-windows\FinDesk.App.exe
```

## Running Tests

```powershell
dotnet test
```
