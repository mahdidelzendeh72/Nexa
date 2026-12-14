# UpsertHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.UpsertHandler<TEntity, TUpdateRequest>`

## When to use

**Insert if not found, update if exists** — single record identified by a custom predicate (not always Id).

Use when the client sends one DTO and the server decides create vs update (e.g. settings keyed by a business field).

## Signature

```csharp
UpsertHandler<TEntity, TUpdateRequest>(IServiceProvider serviceProvider)
// TUpdateRequest : RequestBase, IEntityDto<Guid>  → finds by Id

UpsertHandlerBase<TEntity, TUpdateRequest>  → FindAsync is abstract
```

## Built-in behavior

- `FindAsync` predicate locates existing row
- If not found: AutoMapper insert + relate registration
- If found: map request, update, refresh relates
- Supports child deletion via `RegisterDeleteChildren`
- Updates `SadganSearch` on both paths

## Override points

| Method | Purpose |
|--------|---------|
| `FindAsync` | **required** on `UpsertHandlerBase` — how to find existing row |
| `OnMap` | custom mapping on update path |
| `InsertAsync` | customize insert |
| `UpdateAsync` | customize update |
| `OnFinishAsync` | post-save hook |
| `RegisterDeleteChildren` | register children to remove before update |

## Example

```csharp
public class UpsertLedgerAccountHandler(IServiceProvider serviceProvider)
    : UpsertHandlerBase<LedgerAccountEntity, UpsertLedgerAccountRequest>(serviceProvider)
{
    protected override Expression<Func<LedgerAccountEntity, bool>> FindAsync(UpsertLedgerAccountRequest request)
        => x => x.Code == request.Code && x.CompanyBranchId == request.CompanyBranchId;
}
```

## Related

- [CreateHandler.md](CreateHandler.md)
- [UpdateHandler.md](UpdateHandler.md)
- [BulkUpsertHandler.md](BulkUpsertHandler.md)
