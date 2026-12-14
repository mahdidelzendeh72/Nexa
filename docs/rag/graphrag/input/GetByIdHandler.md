# GetByIdHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.GetByIdHandler<TEntity, TGetRequest, TGetResponse>`

## When to use

Fetch **one entity by Id** with includes (CreatorUser, ModifierUser) and optional Mongo document cache.

Most common read handler in the project.

## Signature

```csharp
GetByIdHandler<TEntity, TGetRequest, TGetResponse>(IServiceProvider serviceProvider)
// TGetRequest : IEntityDto<Guid>
// TGetResponse : DTO (e.g. SalesInvoiceDto)
```

Extends [GetByPredicateHandler.md](GetByPredicateHandler.md).

## Built-in behavior

- Loads entity with `GetAsync(id, includeDetails: true)`
- Auto-includes `CreatorUser` / `ModifierUser` if entity implements `IHasUser<>`
- Mongo cache: reads/writes document when `ApplicationLiveSetting.IsEnabledMongoCache`
- Concurrency stamp validation against cache
- Tree variant (`GetByIdTreeHandler`): loads parent hierarchy, fills `CategoryName`

## Projection modes (get-by-id)

`GetByIdHandler` inherits projection support from [GetByPredicateHandler.md](GetByPredicateHandler.md). `ProcessAsync` lives in the base class; `GetByIdHandler` only customizes `FindItem`, `OnIncludes`, and `OnProjectedAsync`.

`GetByIdHandler` supports two mapping strategies (first match wins in `GetByPredicateHandler.ProcessAsync`):

| Priority | Mode | How to enable | DB query | Mapping |
|----------|------|---------------|----------|---------|
| 1 | **Projection** | `GetProjectionExpression` | single `Select` | AutoMapper `ProjectTo` expression + optional custom members |
| 2 | **Default** | _(nothing / return null)_ | load `TEntity` | `OnMap` (in-memory AutoMapper) |

### `GetProjectionExpression` — AutoMapper + optional custom members

Merge AutoMapper's SQL projection with a sparse custom `MemberInit` in **one** EF `Select`. Assign only members that need custom SQL; the rest stay from the AutoMapper profile.

Full pattern (API, flow, rules, example): **[hybrid-projection.md](../hybrid-projection.md)**.

```csharp
protected override Expression<Func<ProjectModelEntity, ProjectModelDto>>
    GetProjectionExpression(GetByIdProjectModelRequest request)
{
    var language = CurrentLanguage;
    return e => new ProjectModelDto
    {
        CostDocuments = e.CostDocuments.Select(cd => new ProjectModelCostDocumentDto
        {
            FormId = cd.FinancialFormType.FormId,
            FinancialSettingType = cd.FinancialFormType.FinancialSettingType,
            CostDocumentName = cd.FinancialFormType.Form.Translations
                .OrderByDescending(t => t.Language == language)
                .Where(t => t.Title != null)
                .Select(t => t.Title)
                .FirstOrDefault()
        }).ToList()
    };
}
```

Pure AutoMapper projection (profile alone is enough):

```csharp
public class GetByIdCitizenshipHandler(IServiceProvider serviceProvider)
    : GetByIdHandler<CitizenshipEntity, GetByIdCitizenshipRequest, CitizenshipDto>(serviceProvider)
{
    protected override Expression<Func<CitizenshipEntity, CitizenshipDto>> GetProjectionExpression(
        GetByIdCitizenshipRequest request)
        => entity => new CitizenshipDto();
}
```

## Bypass Mongo cache (`ShouldFetchFromMain`)

Request type inherits `ShouldFetchFromMain` from `ByIdRequestBase<TId>`. When `true`, `GetByPredicateHandler.ProcessAsync` skips the Mongo read and loads from PostgreSQL via `FindItem`.

**Important:** With `ShouldFetchFromMain = true`, only the **read** from Mongo is skipped. After loading from PostgreSQL, `PostProcessAsync` still calls `InsertOrUpdateToDocument` and refreshes the cache. Stale data is not returned — the handler reads from the main DB and syncs Mongo.

To always read from DB for a specific entity, set `ShouldFetchFromMain = true` in the Request constructor:

```csharp
public class GetByIdMyEntityRequest : ByIdRequestBase<Guid>
{
    public GetByIdMyEntityRequest() : base(MyApiRoutes.MyEntities)
    {
        ShouldFetchFromMain = true;
    }
}
```

Other ways to set it:

- HTTP: `GET .../get-by-id/{id}?ShouldFetchFromMain=true` (mapped in `ByIdEndpointRequestBase`)
- From another handler: pass `ShouldFetchFromMain = true` on the request object

To disable Mongo read **and** write for one handler, override `FindFromDocument` and `InsertOrUpdateToDocument` to no-op (see `GetByIdBlobHandler`).

## Override points

| Method | Purpose |
|--------|---------|
| `GetProjectionExpression` | AutoMapper + optional custom member `Select` (inherited from base) |
| `FindItem` | customize load (repository + includes) |
| `OnIncludes` | customize EF includes |
| `OnQueryable` | add query filters (soft delete, etc.) |
| `OnMap` / `OnMapAsync` | custom DTO mapping (default path only) |
| `OnProjectedAsync` | async/service-based enrichment after projection; call the base implementation first |
| `FindFromDocument` / `InsertOrUpdateToDocument` | Mongo cache behavior |
| `PostProcessAsync` | post-response (GetById adds document sync) |

### Migrating `OnMapAsync` to projection

`OnMap` / `OnMapAsync` remain the **default** path for most get-by-id handlers. They are not obsolete.

They are skipped **only** when that handler overrides `GetProjectionExpression` (non-null).

When migrating a specific handler to projection:

1. Move SQL-translatable mapping (navigation properties, translations, filtered children) to a **sparse** `GetProjectionExpression`.
2. Move service calls and cross-module lookups to `OnProjectedAsync`.
3. Call `base.OnProjectedAsync(response, request, cancellationToken)` before custom enrichment.
4. For nested collections, assign only differently named / computed item fields — `HybridProjectionComposer` deep-merges them into AutoMapper's item projection.

`GetByIdOperationalHandlerBase` enriches both paths consistently: `OnMapAsync` for loaded entities and `OnProjectedAsync` for projected responses.

## Example

```csharp
public class GetByIdSalesInvoiceHandler(IServiceProvider serviceProvider)
    : GetByIdHandler<SalesInvoiceEntity, GetSalesInvoiceRequest, SalesInvoiceDto>(serviceProvider)
{
    protected override Func<IQueryable<SalesInvoiceEntity>, IQueryable<SalesInvoiceEntity>> OnIncludes(
        GetSalesInvoiceRequest request, Func<...> customQuery)
        => QueryableExtensions.MergeQueryFuncs(
            q => q.Include(x => x.Items).ThenInclude(i => i.Item),
            customQuery);
}
```

## Related

- [hybrid-projection.md](../hybrid-projection.md) — `GetProjectionExpression`, merge flow, when to use
- [GetByPredicateHandler.md](GetByPredicateHandler.md)
- [GetSpecifiedPropertiesHandler.md](GetSpecifiedPropertiesHandler.md)
