# DeleteHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.DeleteHandler<TEntity, TDeleteRequest>`

## When to use

Delete **one entity** by Id. Includes relate-check (cannot delete if referenced elsewhere) and system-entity protection.

## Signature

```csharp
DeleteHandler<TEntity, TDeleteRequest>(IServiceProvider serviceProvider)
// TDeleteRequest : RequestBase, IEntityDto<Guid>
// Response: DeleteResponseBase
```

## Built-in behavior

- Runs before/after scripts
- Checks `IRelatedEntitiesHandler.CanDeleteManyAsync` — blocks if entity is used elsewhere
- Blocks delete if `IHasIsSystem.IsSystem == true`
- Soft/hard delete via repository
- Removes relate records after delete
- Tracks deleted IDs for cache sync

## Override points

| Method / property | Purpose |
|-------------------|---------|
| `OnDelete` | customize delete flow (call `base.OnDelete` first) |
| `DeleteQuery` | change which records match (default: `x.Id == request.Id`) |
| `InitializeRelatedEntities` | customize relate error messages |
| `ShouldIncludeWithDetails` | load with navigation properties before delete |
| `BeforeDeleteManyAsync` / `AfterDeleteManyAsync` | hooks around delete |
| `GetEntityName` | localize entity name in errors |

## Example

```csharp
public class DeleteSalesPriceListHandler(IServiceProvider serviceProvider)
    : DeleteHandler<SalesPriceListEntity, DeleteSalesPriceListRequest>(serviceProvider)
{
    protected override IRelatedEntitiesHandler InitializeRelatedEntities()
    {
        var handler = base.InitializeRelatedEntities();
        handler.InitializeParameterNames(
            Localize(Localizer.Sale.Labels.SalesPriceMain),
            Localize(Localizer.Sale.Labels.SalesPriceDependent));
        return handler;
    }
}
```

## Related

- [DeleteAllHandler.md](DeleteAllHandler.md)
- [BulkDeleteHandler.md](BulkDeleteHandler.md)
