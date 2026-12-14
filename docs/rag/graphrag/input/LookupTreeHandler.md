# LookupTreeHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.LookupTreeHandler<TEntity, TFilterRequest, TItemResponse>`

## When to use

**Hierarchical dropdown / tree picker** for entities that reference themselves via `ParentId`.

Use instead of [LookupHandler.md](LookupHandler.md) when the entity is a tree — categories, departments, chart-of-account nodes, company branches, etc.

See [tree-entity.md](../tree-entity.md) for required entity interfaces.

## Signature

```csharp
LookupTreeHandler<TEntity, TFilterRequest, TItemResponse>(IServiceProvider serviceProvider)
// Extends: LookupHandler<TEntity, TFilterRequest, PagedResultDto<TItemResponse>>

// TFilterRequest : LookupRequestBase, IHasSearchText, new()
// TItemResponse  : IHasHasChildren, IHasLeaf
// TEntity        : IEntity<Guid>, IHasParentWithId<TEntity>, IHasOnlyChildren<TEntity>,
//                  IHasOnlyParentChildren<TEntity>, IHasLeaf, IHasCreationTime
```

## Built-in behavior

Everything from [LookupHandler.md](LookupHandler.md) (cache, soft-delete filter, `IsEnabled`), plus:

- **Search** (`SearchText`): filters by `SadganSearch`, then expands results to include all ancestor nodes so the tree path is visible
- **ImportantId filter**: loads node + ancestors (clears `ParentId` filter)
- Loads parent chain via `TreeHelper.LoadParentsAsync`
- Loads children via `TreeHelper.LoadChildrenAsync`
- Wires flat parent/child links via `TreeHelper.FillAllParentAndChildren`
- Maps `HasChildren` and `IsLeaf` to response DTOs via `TreeHelper.Map`

## Override points

| Method | Purpose |
|--------|---------|
| `PreProcessAsync` | extract `SearchText` from filters |
| `OnQueryable` | search/ImportantId filter logic (call `base` to keep tree behavior) |
| `OnMapAsync` | full tree load + map pipeline (override only if replacing tree logic) |
| `OnIncludes` / `OnMap` | inherited from ListHandler/LookupHandler |

## Example

```csharp
public class LookupFixedAssetCategoryHandler(IServiceProvider serviceProvider)
    : LookupTreeHandler<FixedAssetCategoryEntity,
        LookupFixedAssetCategoryRequest,
        LookupFixedAssetCategoryResponse>(serviceProvider)
{ }
```

```csharp
// LookupBalanceSheetSettingsHandler, LookupCashFlowItemsHandler — same pattern
public class LookupFinancialSettingPurposeTreeHandler(IServiceProvider serviceProvider)
    : LookupTreeHandler<FinancialSettingPurposeTreeEntity,
        LookupFinancialSettingPurposeTreeRequest,
        LookupFinancialSettingPurposeTreeResponse>(serviceProvider)
{ }
```

## Related tree handlers

| Handler | Doc |
|---------|-----|
| `PaginatedTreeHandler` | [PaginatedHandler.md](PaginatedHandler.md) + [tree-entity.md](../tree-entity.md) |
| `GetByIdTreeHandler` | [GetByIdHandler.md](GetByIdHandler.md) + [tree-entity.md](../tree-entity.md) |
| `CreateTreeHandler` | [CreateHandler.md](CreateHandler.md) + [tree-entity.md](../tree-entity.md) |
| `UpdateTreeHandler` | [UpdateHandler.md](UpdateHandler.md) |
| `DeleteTreeHandler` | [DeleteHandler.md](DeleteHandler.md) |
| `BulkCreateTreeHandler` | [BulkCreateHandler.md](BulkCreateHandler.md) |

## Related

- [tree-entity.md](../tree-entity.md) — `IHasParentWithId`, `IHasLeaf`, etc.
- [LookupHandler.md](LookupHandler.md) — flat lookup
