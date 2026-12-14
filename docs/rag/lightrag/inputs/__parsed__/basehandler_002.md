# BaseHandler

**Location:** `Sadgan.Shared.Server.Application.Handlers.BaseHandler<TRequest, TResponse>`

Root class for all handlers. Implements MassTransit `IConsumer<TRequest>` and orchestrates the request pipeline.

## When to use

Use `BaseHandler` directly when **none of the CRUD base handlers** fit — custom workflows, integrations, health checks, multi-step orchestration, or read queries with special logic.

For standard create/update/delete/list, prefer the specialized handlers in this folder.

## Dependency injection

Pass **only** `IServiceProvider` to the constructor. All other services are resolved at runtime via `GetService<T>()` or `GetRepository<TEntity>()` — never via constructor injection.

## Direct usage

```csharp
using MassTransit;
using Sadgan.Shared.Server.Application.Handlers;
using Sadgan.Shared.Server.Application.ResponseModels;

public class ApplicationLiveSettingHandler(IServiceProvider serviceProvider)
    : BaseHandler<ApplicationLiveSettingRequest, EmptyResponseBase>(serviceProvider)
{
    protected override Task<EmptyResponseBase> ProcessAsync(ConsumeContext<ApplicationLiveSettingRequest> context)
    {
        var setting = GetService<ApplicationLiveSetting>();
        // custom logic ...
        return EmptyResponseBase.EmptyTask;
    }
}
```

Writable handler example:

```csharp
public class MyCustomWriteHandler(IServiceProvider serviceProvider)
    : BaseHandler<MyRequest, MyResponse>(serviceProvider)
{
    protected override bool IsWritableHandler => true;

    protected override async Task<MyResponse> ProcessAsync(ConsumeContext<MyRequest> context)
    {
        var repo = GetRepository<MyEntity>();
        // ...
        return new MyResponse();
    }
}
```

## Request pipeline

Every handler runs through this flow (in `OnConsumeBase`):

1. `OnCheckLicenseAsync` — license validation
2. `OnRequest` — early request hook
3. `PreProcessAsync` — normalize Persian strings, convert dates to UTC
4. `CheckPermissionsAsync` — policy checks from `RequestBase`
5. `ProcessAsync` — **your main logic** (abstract — must implement)
6. `PostProcessAsync` — response post-processing
7. Unit of work save (writable handlers)
8. `OnUnitOfWorkCompleted` — cache/search side effects

## Unit of work ownership

- **Read-only root handlers must not create a UoW at all** (`IsWritableHandler == false` and
  `ShouldDisableUseReadOnly == false`). They use the request DI scope so DbContexts are not
  disposed mid-request. Creating a UoW here previously caused disposed-context 500s (e.g.
  `ScriptDbContext` on `forms/get-by-key/...`).
- Only a **root writable** handler (or one with `ShouldDisableUseReadOnly`) creates, completes,
  and disposes its own transactional UoW.
- Nested handlers and explicit worker UoWs reuse the ambient UoW and never complete/dispose it.
- The gateway skips `AbpUnitOfWorkMiddleware` **only for writable handler routes** (matched by HTTP
  verb + route). Read routes and ABP framework endpoints keep the middleware UoW, because ABP throws
  `A DbContext can only be created inside a unit of work!` when no UoW is ambient.
- Concurrency leases acquired inside an ambient UoW are released only after its completion or
  disposal; see [handler-concurrency-limiter.md](handler-concurrency-limiter.md).

### Writable operation progress (SignalR)

For **root** writable handlers (`IsSupportForOperationProgress`, default = `IsWritableHandler`), `IHandlerOperationProgress` reports live progress to the current user via `NotificationHub` method `ReceiveHandlerOperationProgress`.

Payload includes `GroupKey` / `GroupTitle` (e.g. scripts under group `Scripts`) and `StepKey` / `StepTitle`. Titles come from `Localizer.Global.HandlerOperationProgress`. On failure, the client receives the current step/group and error message.

## Built-in helpers (instance)

| Method | Purpose |
|--------|---------|
| `GetRepository<TEntity>()` | `ISadganRepository` for current module |
| `GetService<T>()` | DI resolve |
| `GetScriptExecutor()` | run validation scripts |
| `ExecuteScriptBeforeSaveAsync` / `AfterSaveAsync` | script hooks |
| `ThrowsBusinessException(...)` | throw localized business error |
| `AddOrUpdateIds` / `DeletedIds` | track changes for cache sync |
| `UpdateSearchValue` | refresh `SadganSearch` index |

## Static helpers (`BaseHandler` class)

Call from any handler without inheritance:

| Method | Purpose |
|--------|---------|
| `GetServiceResponse<TReq, TRes>(...)` | invoke another handler via mediator |
| `GetRepository<TEntity>(serviceProvider, isWritable)` | repository outside handler instance |
| `UpdateProperties(entity, request, ...)` | map request onto tracked entity |
| `PaginatedServiceResponseByHandlerType(...)` | call a paginated handler |
| `FetchById<TReq, TRes>(...)` | fetch single item via handler |
| `GetServiceResponseOfSpecifiedValues(...)` | read selected properties |

## Override points

| Member | Default | Purpose |
|--------|---------|---------|
| `ProcessAsync` | abstract | **Required** — main business logic |
| `IsWritableHandler` | `false` | set `true` for DB writes (enables UoW, license check) |
| `ConnectionResolverType` | Main / ReadOnlyUser | which DB connection |
| `ShouldDisableUseReadOnly` | `false` | force main connection on read handler |
| `ShouldNormalizePersianString` | `true` | normalize Persian text in request |
| `IsEnableAuditLogging` | `IsWritableHandler` | audit trail (off for read-only handlers) |
| `ShouldLimitConcurrentRequest` | `false` | in-process semaphore via `HandlerConcurrencyLimiter` |
| `GetConcurrentLockKey` | `GetType()` | lock key; for nested operational creates use `typeof(TargetEntity).Name`; for request-dependent keys (Import Excel) override `GetConcurrentLockKey(TRequest)` — see [handler-concurrency-limiter.md](handler-concurrency-limiter.md) |
| `ShouldUnitOfWorkCompleteAndSave` | `true` | auto-save UoW |
| `OnRequest` | empty | inspect/mutate request early |
| `PreProcessAsync` | normalize + dates | pre-validation |
| `PostProcessAsync` | empty | post-map response |
| `CheckPermissionsAsync` | policy check | override for custom auth |
| `OnCheckLicenseAsync` | license check | override to skip/customize |
| `OnUnitOfWorkCompleted` | cache/search | after save |
| `OnAfterSaveUnitOfWork` | empty | after UoW complete |
| `GetRepository<TEntity>()` | default repo | custom repository selection |
| `ExecuteScriptBeforeSaveAsync` / `AfterSaveAsync` | script runner | customize script behavior |
| `RespondAsync` | send response | customize MassTransit respond |
| `SaveChangesAsync` | UoW save | custom save timing |
| `LocalizedMessage` | null | custom user-facing message |

## Related

- [handler-concurrency-limiter.md](handler-concurrency-limiter.md) — shared lock keys + reentrancy for nested creates
- [CreateHandler.md](CreateHandler.md) — standard create
- [handler.md](../handler.md) — index and naming conventions
