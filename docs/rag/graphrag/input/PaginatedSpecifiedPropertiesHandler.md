# PaginatedSpecifiedPropertiesHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.PaginatedSpecifiedPropertiesHandler`

## When to use

Paginated list where each row returns **only selected properties** — not full DTOs.

Useful for dashboards, cross-module grids, or reporting that needs a subset of fields from many rows.

## Signature

```csharp
PaginatedSpecifiedPropertiesHandler(IServiceProvider serviceProvider)
// Request: PaginatedSpecifiedPropertiesRequest  (EntityName or HandlerFullName, Properties[], Filters)
// Response: PagedResultDto<GetSpecifiedPropertiesResponse>
```

## Built-in behavior

- Finds the target `PaginatedHandler` by entity name or handler full name
- Calls `PaginatedServiceResponseByHandlerType` to get paginated DTOs
- Projects only requested properties per row (simple types as string, complex types as JSON)
- Read-only handler

## Override points

Fixed implementation — **no virtual overrides**. Customize by:

- Overriding the underlying `PaginatedHandler` for the entity
- Or extending `BaseHandler` for a custom projection handler

## Related

- [GetSpecifiedPropertiesHandler.md](GetSpecifiedPropertiesHandler.md)
- [PaginatedHandler.md](PaginatedHandler.md)
