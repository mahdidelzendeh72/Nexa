<!-- converted from UpdateHandler.docx -->

# UpdateHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.UpdateHandler<TEntity, TUpdateRequest>`

## When to use

Update **one existing entity** by Id. Handles child collection sync (insert/update/delete line items) via `RegisterChildren`.

For operational documents use `UpdateOperationalHandler` or ERP's `UpdateOperationalHandlerBase`.

## Signature

```csharp
UpdateHandler<TEntity, TUpdateRequest>(IServiceProvider serviceProvider)
// TUpdateRequest : RequestBase, IEntityDto<Guid>
// Response: UpdateResponseBase
```

## Built-in behavior

- Loads entity by Id (or custom `OnFindItem` query)
- Blocks update if `IHasIsSystem.IsSystem == true` (`EnsureCanUpdate`; override to allow e.g. activation)
- Syncs child collections via `RegisterChildrenManagement` (deleted line items removed first)
- Maps request onto entity (`OnMap` / `OnMapAsync`)
- Updates `[RelateEntity]` registry (`BulkUpdateAsync`)
- Runs scripts, refreshes `SadganSearch`
- Updates file attachments on finish

## Override points

| Method | Purpose |
|--------|---------|
| `EnsureCanUpdate` | default: throw if `IHasIsSystem`; override for activation of system rows |
| `OnFindItem` | custom load query (includes, filters) |
| `PreUpdateAsync` | logic before mapping |
| `OnMap` / `OnMapAsync` | custom property mapping |
| `UpdateAsync` | customize repository update |
| `OnFinishAsync` | post-update (default: file container IDs) |
| `RegisterChildren` / `RegisterChildrenAsync` | register child collections for sync |
| `DeleteChildren` | custom child deletion logic |
| `CreateOrUpdateItems` / `CreateOrUpdateInner` / `CreateOrDeleteItems` | helpers for line-item CRUD |

## Example

```csharp
public class UpdateItemHandler(IServiceProvider serviceProvider)
: UpdateHandler<ItemEntity, UpdateItemRequest>(serviceProvider)
{
public override void RegisterChildren(IRegisterChildrenManagement<ItemEntity> register, UpdateItemRequest request)
{
register.Register(x => x.Units, request.Units, request.DeletedUnitIds);
}
}
```

## Related

- [CreateHandler.md](CreateHandler.md)
- [UpdateSpecifiedPropertiesHandler.md](UpdateSpecifiedPropertiesHandler.md)
- [UpsertHandler.md](UpsertHandler.md)