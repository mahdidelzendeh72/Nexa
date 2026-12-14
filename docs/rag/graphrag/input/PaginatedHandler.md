# PaginatedHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.PaginatedHandler<TEntity, TFilterRequest, TPagedResponse>`

## When to use

Main **UI grid / list API** with filters, pagination, and **company-branch access control**.

This is the most common list handler in SadganErp modules.

## Signature

```csharp
PaginatedHandler<TEntity, TFilterRequest, TPagedResponse>(IServiceProvider serviceProvider)
// TFilterRequest : FilterRequestBase, IPagedResultRequest, ILimitedResultRequest
// TPagedResponse : IHasTotalCount (typically PagedResultDto<TDto>)
```

Extends [ListHandler.md](ListHandler.md).

## Built-in behavior

Everything from `ListHandler`, plus:

- Filters by user's accessible company branches (`IHasCompanyBranch`, `IHasNullableCompanyBranch`, `IHasCompany`)
- Strips CreatorUser/ModifierUser includes if entity doesn't implement `IHasUser<>`
- Fills creator/modifier display names when includes are requested
- Tree variant (`PaginatedTreeHandler`): search, parent/child loading

## Override points

| Method / property | Purpose |
|-------------------|---------|
| `UseOnlyCompanyToCheckPermissions` | use company-level instead of branch-level filter |
| `GetUserCompanyBranches` | customize branch resolution |
| `OnQueryable` | add filters (calls base branch filter first) |
| `OnMap` / `OnMapAsync` | response mapping |
| `PreProcessAsync` | pre-filter setup |
| All [ListHandler.md](ListHandler.md) overrides | `Filter`, `OnIncludes`, `OnSorts`, etc. |

## Example

```csharp
public class PaginatedWarehousesHandler(IServiceProvider serviceProvider)
    : PaginatedHandler<WarehouseEntity, FilterWarehousesRequest, PagedResultDto<FilterWarehousesResponse>>(serviceProvider)
{ }
```

## Related

- [ListHandler.md](ListHandler.md)
- [LookupHandler.md](LookupHandler.md)
