# BulkUpsertHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.BulkUpsertHandler<TEntity, TItem, TUpdateRequest>`

## When to use

Process a **mixed batch**: insert new rows (`Id == Guid.Empty`), update existing rows, and delete removed rows (`DeletedItems`).

Typical for editable grids where the client sends the full delta.

## Signature

Two variants:

```csharp
// DTO-based (AutoMapper per item)
BulkUpsertHandler<TEntity, TItem, TUpdateRequest>(IServiceProvider serviceProvider)
// TUpdateRequest : BulkUpsertRequestBase<TItem>  — Items + DeletedItems

// Guid-list based (custom OnMap per id)
BulkUpsertHandler<TEntity, TUpdateRequest>(IServiceProvider serviceProvider)
// TUpdateRequest : BulkUpsertRequestBase<Guid>
```

## Built-in behavior

- Optional pre-clear via `DeleteQuery`
- For each item: insert if `Id == Empty`, else load + update
- Blocks update on `IHasIsSystem`
- Deletes `DeletedItems` with relate-check
- Updates relates, search index, scripts

## Override points

| Method | Purpose |
|--------|---------|
| `DeleteQuery` | clear scope before upsert |
| `OnMap` / `OnMapAsync` | custom mapping per item (DTO variant) |
| `OnMap(request, id)` | **abstract** on Guid variant |
| `UpdateAsync` | customize update |
| `GetByIdAsync` | customize load for update path |
| `OnFinishedAsync` | post-batch hook |

## Example

```csharp
public class BulkUpsertSalesInvoiceJournalEntrySettingHandler(IServiceProvider serviceProvider)
    : BulkUpsertHandler<SalesInvoiceJournalEntrySettingEntity,
        SalesInvoiceJournalEntrySettingDto, BulkUpsertSalesInvoiceJournalEntrySettingRequest>(serviceProvider)
{ }
```

## Related

- [BulkRecreateHandler.md](BulkRecreateHandler.md) — full replace (no per-row update)
- [UpdateHandler.md](UpdateHandler.md) — single entity
