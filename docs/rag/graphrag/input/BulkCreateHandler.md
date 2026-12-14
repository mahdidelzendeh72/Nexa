# BulkCreateHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.BulkCreateHandler<TEntity, TItem, TCreateRequest, TCreateResponse>`

## When to use

Insert **many records in one request**. Typical for saving a collection of line items or batch seeding.

Optionally **deletes existing rows first** when `DeleteQuery` is overridden (replace pattern without full recreate abstraction).

## Signature

```csharp
BulkCreateHandler<TEntity, TItem, TCreateRequest, TCreateResponse>(IServiceProvider serviceProvider)
// TCreateRequest : BulkCreateRequestBase<TItem>
// TItem : IBulkCreateItem  (has RequestId for client-side correlation)
// TCreateResponse : BulkCreateResponseBase (IdMap: RequestId → Db Id)
```

## Built-in behavior

- Maps each item via AutoMapper
- Optional pre-delete via `DeleteQuery` (with relate-check)
- `InsertManyAsync` all mapped entities
- Registers relates for all inserted rows
- Returns `IdMap` (client RequestId → generated Guid)
- Runs scripts, updates search index

## Override points

| Method / property | Purpose |
|-------------------|---------|
| `OnMap` / `OnMapAsync` | custom batch mapping |
| `DeleteQuery` | predicate for rows to delete before insert (default: null) |
| `InsertManyAsync` | customize bulk insert |
| `OnRelatedEntitiesSend` | customize relate registration |
| `MapToResponse` | customize response (default: IdMap) |
| `IsAutoSave` | auto-save on insert (default `true`) |

## Example

```csharp
public class BulkCreateSaleModelWarehouseHandler(IServiceProvider serviceProvider)
    : BulkCreateHandler<SaleModelWarehouseEntity, CreateSaleModelWarehouseItem,
        BulkCreateSaleModelWarehouseRequest, BulkCreateResponseBase>(serviceProvider)
{ }
```

## Related

- [BulkRecreateHandler.md](BulkRecreateHandler.md) — delete-then-create with required `ClearQuery`
- [BulkUpsertHandler.md](BulkUpsertHandler.md) — mixed insert/update/delete
