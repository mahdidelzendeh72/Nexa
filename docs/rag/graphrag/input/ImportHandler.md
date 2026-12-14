# ImportHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.ImportHandler<TEntity, TImportRequest>`

## When to use

**Excel import** — parse uploaded file, map rows to entities, insert or upsert into database.

Used for master data seeding, bulk configuration import, initial setup.

## Signature

```csharp
ImportHandler<TEntity, TImportRequest>(IServiceProvider serviceProvider)
// extends ImportHandlerBase<TImportRequest>
// TImportRequest : ImportRequestBase  (Files[])
// Response: ResponseBase
```

## Built-in behavior

- Parses Excel via `IImportEngineFactory` (by file extension)
- `OnConvertData` — transform parsed sheets
- `OnLoadDataAsync` — **abstract** — your import logic
- Helper `Map<T>` — map Excel rows to objects (supports `Persian_*` / `English_*` translation columns)
- Helper `InsertToRepository<T>` — bulk insert with relate registration (throws if data exists when configured)
- Helper `InsertOrUpdateToRepository<T>` — upsert by unique key
- Audit logging disabled by default

## Override points

| Method | Purpose |
|--------|---------|
| `OnLoadDataAsync` | **required abstract** — process parsed data |
| `GetSheetNames` | limit which Excel sheets to read |
| `OnConvertData` | transform raw sheet data before load |
| `IsEnableAuditLogging` | default `false` |

## Example

```csharp
public class ImportChartOfAccountHandler(IServiceProvider serviceProvider)
    : ImportHandler<LedgerAccountEntity, ImportChartOfAccountRequest>(serviceProvider)
{
    protected override string[] GetSheetNames() => ["Accounts"];

    protected override async Task OnLoadDataAsync(ImportChartOfAccountRequest request,
        Dictionary<string, TableResponseDto> data)
    {
        var rows = Map<ImportLedgerAccountRow>(data["Accounts"]);
        await InsertOrUpdateToRepository(
            rows.Select(r => MapToEntity(r.Mapped)).ToList(),
            q => q,
            e => e.Code);
    }
}
```

## Related

- [ExportExcelForReportHandlerBase.md](ExportExcelForReportHandlerBase.md)
- [BulkCreateHandler.md](BulkCreateHandler.md)
