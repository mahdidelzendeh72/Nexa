# DeleteAllHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.DeleteAllHandler<TEntity, TDeleteRequest>`

## When to use

Delete **all rows** of an entity table (or scoped subset via override). Rare — typically for seed/reset or clearing a child table before import.

## Signature

```csharp
DeleteAllHandler<TEntity, TDeleteRequest>(IServiceProvider serviceProvider)
// TDeleteRequest : DeleteAllRequestBase
```

Extends `DeleteHandlerBase` — same relate-check and system-entity protection as [DeleteHandler.md](DeleteHandler.md).

## Built-in behavior

- `DeleteQuery` returns `x => true` — matches all entities
- Same relate-check, script, and cache pipeline as single delete

## Override points

| Method | Purpose |
|--------|---------|
| `DeleteQuery` | **override to scope** which rows are deleted (default: all) |
| `OnDelete` | custom delete logic |
| `BeforeDeleteManyAsync` / `AfterDeleteManyAsync` | pre/post hooks |
| `InitializeRelatedEntities` | customize relate messages |

## Example

```csharp
// Delete all settings for a parent — override DeleteQuery:
protected override Expression<Func<SettingEntity, bool>> DeleteQuery(DeleteAllSettingsRequest request)
    => x => x.ParentId == request.ParentId;
```

## Related

- [DeleteHandler.md](DeleteHandler.md)
- [BulkDeleteHandler.md](BulkDeleteHandler.md)
