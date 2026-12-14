# CreateHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.CreateHandler<TEntity, TCreateRequest>`

## When to use

Insert **one new entity**. Use when the feature is a straightforward create with AutoMapper mapping and no custom pipeline.

For operational documents (numbering, state), use `CreateOperationalHandler` or ERP's `CreateOperationalHandlerBase` in `1_Core`.

## Signature

```csharp
CreateHandler<TEntity, TCreateRequest>(IServiceProvider serviceProvider)
// Response: ResponseBase (Id + optional sheet title)

CreateHandler<TEntity, TCreateRequest, TResponse>(...)  // custom response type
CreateOperationalHandler<TEntity, TCreateRequest>(...)   // OperationalResponseBase + state validation
```

## Built-in behavior

- Maps request → entity via AutoMapper (`OnMap` / `OnMapAsync`)
- Sets `SadganSearch` if entity implements `IHasSearch` + `IHasSadganSearch`
- Inserts via `ISadganRepository.InsertAsync`
- Registers `[RelateEntity]` relationships (`IRelatedEntitiesHandler.BulkCreateAsync`)
- Runs before/after scripts
- Updates file container IDs (`OnFinishAsync` → `ImageFillerHelper`)
- Refreshes search index after save

## Override points

| Method / property | Purpose |
|-------------------|---------|
| `OnMap` / `OnMapAsync` | custom mapping before insert |
| `InsertAsync` | customize insert (e.g. skip auto-save) |
| `GetResponse` | custom response shape (abstract on 3-type variant) |
| `OnFinishAsync` | post-create side effects |
| `CreateSadganSearch` | customize search value |
| `IsAutoSave` | control `InsertAsync` auto-save (default `true`) |
| `IsWritableHandler` | always `true` (sealed in base) |

## Example

```csharp
public class CreateControlSettingHandler(IServiceProvider serviceProvider)
    : CreateHandler<ControlSettingEntity, CreateControlSettingRequest>(serviceProvider)
{ }

public class CreateSalesReturnHandler(IServiceProvider serviceProvider)
    : CreateOperationalHandlerBase<SalesReturnEntity, CreateSalesReturnRequest>(serviceProvider)
{
    protected override async Task<SalesReturnEntity> OnMapAsync(CreateSalesReturnRequest request)
    {
        request.CalculateTrackingParameterUniqueHash();
        var mapped = await base.OnMapAsync(request);
        mapped.StateEnumerationId = request.State;
        return mapped;
    }
}
```

## Related

- [UpdateHandler.md](UpdateHandler.md)
- [BulkCreateHandler.md](BulkCreateHandler.md)
