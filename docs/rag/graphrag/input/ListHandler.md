# ListHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.ListHandler<TEntity, TFilterRequest, TPagedResponse>`

## When to use

Return a **filtered, sorted, paginated list** without company-branch access restrictions.

Use [PaginatedHandler.md](PaginatedHandler.md) for main UI grids (adds branch permission filter). Use `ListHandler` for internal lists, reports, or entities without branch scope.

## Signature

```csharp
ListHandler<TEntity, TFilterRequest, TPagedResponse>(IServiceProvider serviceProvider)
// TFilterRequest : FilterRequestBase, IPagedResultRequest, ILimitedResultRequest
// TPagedResponse : typically PagedResultDto<TDto>
// TEntity : IEntity<Guid>, IHasCreationTime
```

## Built-in behavior

- Applies filters/sorts from `FilterRequestBase` via repository
- Default sort: `CreationTime` desc, then `Id`
- Auto-includes translations for multilingual entities
- Supports internal filters: `Ids`, `Id`, `CompanyBranchIds`, `ShouldReturnOnlyTotalCount`
- `IgnoreSoftDelete` filter bypasses soft-delete query filter
- Fills image URLs after mapping

## Override points

| Method | Purpose |
|--------|---------|
| `Filter` | customize entire query pipeline |
| `OnQueryable` | add `Where` clauses |
| `OnIncludes` | EF includes (default: translations) |
| `OnSorts` | custom default sorting |
| `OnMap` / `OnMapAsync` | entity list → response DTO |
| `GetRepository` | custom repository instance |

## Example

```csharp
public class PaginatedReasonsHandler(IServiceProvider serviceProvider)
    : ListHandler<ReasonEntity, FilterReasonsRequest, PagedResultDto<FilterReasonsResponse>>(serviceProvider)
{ }
```

Note: many handlers named `Paginated*` extend `PaginatedHandler`, not `ListHandler` directly.

## Related

- [PaginatedHandler.md](PaginatedHandler.md)
- [LookupHandler.md](LookupHandler.md)
