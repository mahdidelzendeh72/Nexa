# BulkRecreateHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.BulkRecreateHandler<TEntity, TItem, TCreateRequest, TCreateResponse>`

## When to use

**Replace an entire collection** — delete all rows matching a scope, then insert the new set. Common for "save all lines" on a parent form where the client sends the full list.

Differs from [BulkCreateHandler.md](BulkCreateHandler.md): `ClearQuery` is **required** (abstract).

## Signature

```csharp
abstract BulkRecreateHandler<TEntity, TItem, TCreateRequest, TCreateResponse>(...)
// TCreateRequest : BulkRecreateRequestBase<TItem>
```

Extends `BulkCreateHandler` — inherits insert, IdMap, and relate registration.

## Built-in behavior

1. Delete all entities matching `ClearQuery(request)` (with relate-check)
2. Insert all items from request
3. Return IdMap

## Override points

| Method | Purpose |
|--------|---------|
| `ClearQuery` | **required abstract** — which existing rows to remove |
| All [BulkCreateHandler.md](BulkCreateHandler.md) overrides | `OnMap`, `InsertManyAsync`, etc. |

## Example

```csharp
public class BulkRecreateInvoiceItemsHandler(IServiceProvider serviceProvider)
    : BulkRecreateHandler<InvoiceItemEntity, InvoiceItemDto,
        BulkRecreateInvoiceItemsRequest, BulkCreateResponseBase>(serviceProvider)
{
    protected override Expression<Func<InvoiceItemEntity, bool>> ClearQuery(BulkRecreateInvoiceItemsRequest request)
        => x => x.InvoiceId == request.InvoiceId;
}
```

## Related

- [BulkCreateHandler.md](BulkCreateHandler.md)
- [BulkUpsertHandler.md](BulkUpsertHandler.md)
