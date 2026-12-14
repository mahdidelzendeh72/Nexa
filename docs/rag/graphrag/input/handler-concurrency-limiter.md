# Handler concurrency limiter

**Code:** `Sadgan.Shared.Server.Application.Handlers.HandlerConcurrencyLimiter`  
**Used by:** `BaseHandler.OnConsume` when `ShouldLimitConcurrentRequest` is `true`  
**Decision:** [ADR-0008](../../decisions/0008-reentrant-handler-concurrency-lock-keys.md)

## Problem

Operational create handlers generate form numbers under `CreateNumberingMethodHandlerBase` with `ShouldLimitConcurrentRequest => true` and lock key `typeof(TEntity).Name` (e.g. `"StockDocumentEntity"`).

Many orchestrator handlers also set `ShouldLimitConcurrentRequest => true` and call those creates via `GetServiceResponse` (e.g. Toll Manufacturing → `CreateStockEntryRequest`).

Two traps:

1. **Different lock keys** → outer and inner do not share one queue; concurrent creates of the same entity can still race.
2. **Same lock key without reentrancy** → `SemaphoreSlim(1,1)` is not reentrant → nested `Wait` on the same key deadlocks.

The lock must remain held through `CompleteAsync`; releasing it when the handler body returns
allows the next request to read stale committed data and allocate the same number.

## Solution (process-local)

`HandlerConcurrencyLimiter` keeps:

- A **shared** `ConcurrentDictionary<object, SemaphoreSlim>` (not on the generic `BaseHandler<,>` type) so two different handler types with the same key share one semaphore.
- An `AsyncLocal` stack of held keys so nested calls with the **same key** skip a second `Wait` (reentrant for that async flow).
- A per-`IUnitOfWork` lease dictionary in `IUnitOfWork.Items`. Its semaphore is released once from
  `OnCompleted` or final `Disposed`, so both successful commits and rollbacks are safe.

Flow in `OnConsume`:

1. Resolve `lockKey = GetConcurrentLockKey()`.
2. If the key is held by the execution context **or current UoW** → run without waiting.
3. Else `Wait` and register the lease on the ambient UoW, when one exists.
4. Release immediately only when there was no ambient UoW; otherwise release after commit/dispose.

Parallel branches (e.g. cartable `Parallel.ForEachAsync` with new scopes) do **not** inherit the parent `AsyncLocal`; they compete for the semaphore normally.

## Agent rules when writing handlers

### When the handler creates another operational form

If `ProcessAsync` (or a nested BL call) invokes a create that uses `CreateNumberingMethodHandlerBase` / `CreateOperationalHandlerBase`:

1. Set `ShouldLimitConcurrentRequest => true`.
2. Override `GetConcurrentLockKey()` to the **same key as the target create handler** — usually `typeof(TargetEntity).Name` (must match `CreateNumberingMethodHandlerBase`).

```csharp
protected override bool ShouldLimitConcurrentRequest => true;
protected override object GetConcurrentLockKey() => typeof(StockDocumentEntity).Name;
```

Real examples:

| Orchestrator | Creates | Lock key |
|--------------|---------|----------|
| `CreateTollManufacturingStockEntryHandler` | `CreateStockEntryRequest` | `typeof(StockDocumentEntity).Name` |
| `CreateTollManufacturingStockIssueHandler` | `CreateStockIssueRequest` | `typeof(StockDocumentEntity).Name` |
| `PostJournalEntryHandlerBase` / `PostForeignExchangeRevaluationHandler` | `CreateJournalEntryRequest` | `typeof(JournalEntryEntity).Name` / `nameof(...JournalEntryEntity)` |
| `UpdateDebitAndCreditDeclarationStatusHandler` | `CreateDebitAndCreditDeclarationRequest` | `typeof(DebitAndCreditDeclarationEntity).Name` |
| `BulkUpsertSaleOfferGatePassHandler` | `CreateSaleOfferGatePassRequest` | `typeof(SaleOfferGatePassEntity).Name` |
| `CreateInventoryReservationSaleHandler` | `CreateInventoryReservationRequest` | `typeof(InventoryReservationEntity).Name` |

Prefer putting the override on a **shared base** when many subclasses nest the same create (e.g. `PostJournalEntryHandlerBase`, `CreateStockSaleHandlerBase`).

### When Import Excel runs for an operational form

`ImportExcelHandlerBase` overrides `GetConcurrentLockKey(TRequest)` to the **create handler’s entity name** (via `HandlerEntityName` → `Create*Handler` → `GetEntityTypeSample`), matching `CreateNumberingMethodHandlerBase`.

Effect:

- While import holds the lock for the whole request, a separate UI/API **Create** of the same form waits in the same queue.
- Nested per-row creates inside import are reentrant on that key (no deadlock).
- Example: import `HandlerEntityName = StockEntryEntity` resolves `CreateStockEntryHandler` → lock `"StockDocumentEntity"`.
- Resolution is **fail-closed**: a missing `HandlerEntityName`, Create handler, or handler entity type stops the import instead of falling back to a different lock key.

Do **not** use `request.EntityName` alone for the lock (it may be a child entity like `StockDocumentItemEntity`).

### When parallel work creates forms in isolated UoWs

Do **not** force the outer orchestrator onto the same entity lock key if that would make parallel workers skip the inner lock via reentrancy. Keep the outer key distinct (default `GetType()`) so each parallel item still waits on the create handler’s entity key.

Example: `ExecuteJournalEntryCartableHandler` stays on default type key; parallel items still serialize on `JournalEntryEntity` inside `CreateJournalEntryHandler`.

### Anti-patterns

```csharp
// ❌ Same entity create nested, but lock key = handler type → no shared queue with CreateStockEntry
protected override bool ShouldLimitConcurrentRequest => true;
// GetConcurrentLockKey defaults to GetType()

// ❌ Invent a string key that does not match CreateNumberingMethodHandlerBase
protected override object GetConcurrentLockKey() => "StockEntry";

// ❌ Complete/dispose an ambient UoW outside the lease lifecycle
// The entity lock must remain attached to that UoW through commit or rollback.
```

## Related

- [basehandler.md](basehandler.md) — `ShouldLimitConcurrentRequest` / `GetConcurrentLockKey`
- [CreateHandler.md](CreateHandler.md) / operational bases in [handler.md](../handler.md)
- [ADR-0008](../../decisions/0008-reentrant-handler-concurrency-lock-keys.md)
