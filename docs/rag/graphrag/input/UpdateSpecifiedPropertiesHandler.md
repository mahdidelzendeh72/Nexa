# UpdateSpecifiedPropertiesHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.UpdateSpecifiedPropertiesHandler`

## When to use

Update **only specific fields** of an entity without loading/updating the full record through `UpdateHandler`.

Useful for toggles (IsEnabled), status flags, or partial patches from other modules.

## Signature

```csharp
UpdateSpecifiedPropertiesHandler(IServiceProvider serviceProvider)
// Request: UpdateSpecifiedPropertiesRequest  (EntityId, Properties[], ApiRouteAddress, QueryPropertyName)
// Response: UpdateSpecifiedPropertiesResponse
```

## Built-in behavior

- Resolves entity type from API route
- Calls `repository.UpdateObjectSpecifiedPropertiesAsync`
- Tracks updated entity for cache sync (`AddOrUpdateIds`)
- Writable handler

## Override points

Fixed implementation — **no virtual overrides**. Call via static helper from other handlers:

```csharp
await BaseHandler.UpdateEntitySpecifiedValues(
    serviceProvider, request, typeof(MyEntity), entityId, "Id");
```

## Related

- [GetSpecifiedPropertiesHandler.md](GetSpecifiedPropertiesHandler.md)
- [UpdateHandler.md](UpdateHandler.md)
