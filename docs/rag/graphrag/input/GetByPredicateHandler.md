# GetByPredicateHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.GetByPredicateHandler<TEntity, TGetRequest, TGetResponse>`

## When to use

Fetch **one entity** by a custom lookup strategy. Base for [GetByIdHandler.md](GetByIdHandler.md) and any read handler that finds a single row by non-Id criteria.

Read-only (`IsWritableHandler = false`) — uses read-only DB connection by default.

## Signature

```csharp
GetByPredicateHandler<TEntity, TGetRequest, TGetResponse>(IServiceProvider serviceProvider)
// FindItem is abstract
```

## Built-in behavior

- Optional Mongo document cache (`FindFromDocument` / `InsertOrUpdateToDocument`)
- Optional SQL projection (`GetProjectionExpression`) — see [hybrid-projection.md](../hybrid-projection.md)
- Loads entity via abstract `FindItem` when projection is not used
- Maps to response with AutoMapper
- Fills `CreatorFullName` / `LastModifierFullName` on `GuidDtoBase`
- Fills `CompanyBranchName` on multilingual entities
- Attaches files in `RespondAsync`

## `ProcessAsync` flow

```
FindFromDocument (Mongo cache, when applicable)
  → GetProjectionExpression?  → merged Select (AutoMapper + custom)
  → FindItem + OnMapAsync     → default
```

Projection requires `TGetRequest : IEntityDto<TKey>` (e.g. get-by-id requests).

## Override points

| Method | Purpose |
|--------|---------|
| `FindItem` | **required abstract** — load entity (default path) |
| `GetProjectionExpression` | AutoMapper `ProjectTo` + optional custom member `Select` |
| `OnIncludes` / `OnQueryable` | query shaping before projection |
| `OnProjectedAsync` | post-projection hook (e.g. load `Translations`) |
| `OnMap` / `OnMapAsync` | custom response mapping (default path only) |
| `FindFromDocument` | Mongo cache read |
| `InsertOrUpdateToDocument` | Mongo cache write |
| `GetEntityName` | entity name for tooling |

## Example

```csharp
public abstract class GetByCodeHandler<TEntity, TRequest, TResponse>(IServiceProvider sp)
    : GetByPredicateHandler<TEntity, TRequest, TResponse>(sp)
    where TRequest : GetByCodeRequest
{
    protected override async Task<TEntity> FindItem(TRequest request, CancellationToken ct)
    {
        var repo = GetRepository<TEntity>();
        return await repo.FirstOrDefaultAsync(x => x.Code == request.Code, ct);
    }
}
```

## Related

- [hybrid-projection.md](../hybrid-projection.md) — `GetProjectionExpression`, merge flow
- [GetByIdHandler.md](GetByIdHandler.md)
