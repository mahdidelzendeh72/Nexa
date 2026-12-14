# GetSpecifiedPropertiesHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.GetSpecifiedPropertiesHandler`

## When to use

Read **only selected properties** of one entity — without loading the full DTO or running a full GetById handler.

Useful for cross-module reads, validation checks, or lightweight UI partial updates.

## Signature

Non-generic — resolves entity type from `ApiRouteAddress` at runtime.

```csharp
GetSpecifiedPropertiesHandler(IServiceProvider serviceProvider)
// Request: GetSpecifiedPropertiesRequest  (EntityId, Properties[], ApiRouteAddress, QueryPropertyName)
// Response: GetSpecifiedPropertiesResponse  (list of PropertyDto)
```

## Built-in behavior

- Resolves entity type from API route
- Calls `repository.GetObjectSpecifiedPropertiesAsync`
- Returns name/value pairs (strings)
- Read-only handler

## Override points

This handler has a fixed `ProcessAsync` — **no virtual overrides**. For custom behavior, extend `BaseHandler` directly or call via static helper:

```csharp
await BaseHandler.GetServiceResponseOfSpecifiedValues<TRequest>(
    serviceProvider, entityId, "Property1", "Property2");
```

## Example (API usage)

Request selects `Name`, `Code` from an entity identified by route + Id — response returns only those fields.

## Related

- [PaginatedSpecifiedPropertiesHandler.md](PaginatedSpecifiedPropertiesHandler.md)
- [UpdateSpecifiedPropertiesHandler.md](UpdateSpecifiedPropertiesHandler.md)
- [GetByIdHandler.md](GetByIdHandler.md)
