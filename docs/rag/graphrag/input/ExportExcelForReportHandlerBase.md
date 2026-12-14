# ExportExcelForReportHandlerBase

**Location:** `Sadgan.Shared.Server.Application.Handlers.ExportExcelForReportHandlerBase<TRequest, TExportItem>`

## When to use

Export data to **Excel file** for reports — generates `.xlsx`, uploads to blob storage, returns download URL.

Use for printable reports, Excel downloads from grids, regulatory exports.

## Signature

```csharp
abstract ExportExcelForReportHandlerBase<TRequest, TExportItem>(IServiceProvider serviceProvider)
// TRequest : ExportExcelFilterRequestBase
// Response: FileUrlResponse
```

## Built-in behavior

- `GetExportItemsAsync` — fetch data to export (**abstract**)
- `GetExportColumns` — define columns (**abstract**)
- Builds `TableResponseDto` from column definitions
- Exports via `IExportEngineFactory` (xlsx)
- Uploads to temp blob container, returns `FileUrlResponse`
- Concurrent request limiting enabled (`ShouldLimitConcurrentRequest = true`)

## Column definition

```csharp
new ExportExcelColumnDefinition<TExportItem>
{
    LocalizerKey = "...",           // localized header
    FallbackTitle = "...",          // fallback header
    PropertyPath = "Customer.Name", // dot-path to property
    ValueSelector = item => "...",  // or custom value func
    ColumnType = typeof(decimal)    // optional column type
}
```

## Override points

| Method / property | Purpose |
|-------------------|---------|
| `GetExportItemsAsync` | **required abstract** — fetch rows |
| `GetExportColumns` | **required abstract** — column definitions |
| `GetFileNamePrefix` | output file name prefix (default `"exportExcel"`) |
| `BuildTableResponse` | customize table building |
| `GetColumnTitle` / `GetColumnValue` | customize cell rendering |
| `ExportAndCreateFileUrlResponseAsync` | customize upload flow |
| `ExtractValue` | format enum/date values |

## Example

```csharp
public class ExportSalesInvoiceReportHandler(IServiceProvider serviceProvider)
    : ExportExcelForReportHandlerBase<ExportSalesInvoiceReportRequest, SalesInvoiceReportRow>(serviceProvider)
{
    protected override async Task<IReadOnlyCollection<SalesInvoiceReportRow>> GetExportItemsAsync(
        ExportSalesInvoiceReportRequest request)
        => await LoadReportRows(request);

    protected override IReadOnlyCollection<ExportExcelColumnDefinition<SalesInvoiceReportRow>> GetExportColumns()
        => [ new() { LocalizerKey = "...", PropertyPath = nameof(SalesInvoiceReportRow.InvoiceNumber) }, ... ];
}
```

## Related

- [ImportHandler.md](ImportHandler.md)
- [PaginatedHandler.md](PaginatedHandler.md)
