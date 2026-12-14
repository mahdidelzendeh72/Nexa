# BulkDeleteHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.BulkDeleteHandler<TEntity, TItem, TUpdateRequest>`

## When to use

Delete **many entities by Id list** in one request. Typical for removing selected grid rows or clearing line items.

## Signature

```csharp
BulkDeleteHandler<TEntity, TItem, TUpdateRequest>(IServiceProvider serviceProvider)
// TUpdateRequest : BulkDeleteRequestBase  (Ids: List<Guid>)
// Response: EmptyResponseBase
```

## Built-in behavior

- Loads all entities matching `request.Ids`
- Relate-check via `DeleteHandlerBase.OnDelete` (blocks if referenced)
- System-entity protection
- `DeleteManyAsync` + removes relate records
- Runs scripts, tracks deleted IDs

## Override points

| Method | Purpose |
|--------|---------|
| `BeforeDeleteAsync` | pre-delete hook |
| `AfterDeleteAsync` | post-delete hook |
| `InitializeRelatedEntities` | customize relate error messages |

## Example

```csharp
public class BulkDeleteGroupPaymentJournalEntrySettingHandler(IServiceProvider serviceProvider)
    : BulkDeleteHandler<GroupPaymentJournalEntrySettingEntity, GroupPaymentJournalEntrySettingDto,
        BulkDeleteGroupPaymentJournalEntrySettingRequest>(serviceProvider)
{ }
```

## Related

- [DeleteHandler.md](DeleteHandler.md)
- [BulkUpsertHandler.md](BulkUpsertHandler.md)
