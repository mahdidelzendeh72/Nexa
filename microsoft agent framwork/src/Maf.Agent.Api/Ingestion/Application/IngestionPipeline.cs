using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Ingestion.Application;

/// <summary>
/// ترتیبِ اجرای مرحله‌ها در pipelineِ واحدِ ingestion. هر فیچر مرحله‌هایش را با یکی از
/// این مقادیر ثبت می‌کند تا جریانِ «آپلود تا گراف» قطعی و خطی باشد.
/// </summary>
public static class IngestionStageOrder
{
    public const int ExtractText = 100;
    public const int Chunk = 200;
    public const int Embed = 300;
    public const int PersistDocument = 400;
    public const int GraphExtract = 500;
    public const int GraphResolve = 600;
    public const int GraphPersist = 700;
    public const int GraphCommunity = 800;
}

/// <summary>
/// ترتیبِ اجرای مرحله‌ها در pipelineِ حذفِ سند. اول سهمِ سند از گراف پاک می‌شود و سپس
/// سندِ Knowledge به‌صورتِ منطقی حذف می‌شود.
/// </summary>
public static class DeletionStageOrder
{
    public const int GraphCleanup = 100;
    public const int KnowledgeSoftDelete = 200;
}

/// <summary>
/// حالتِ مشترکی که بین مرحله‌ها جریان دارد. برای اینکه به دامنهٔ هیچ فیچری وابسته
/// نباشد، داده‌های میانیِ هر مرحله در یک «کیفِ typed» نگه‌داری می‌شوند؛ هر مرحله
/// مقدارِ موردنیازش را با نوع می‌گذارد/برمی‌دارد.
/// </summary>
public sealed class IngestionContext(Guid documentId)
{
    private readonly Dictionary<Type, object> _state = [];

    public Guid DocumentId { get; } = documentId;

    public void Set<T>(T value)
        where T : class => _state[typeof(T)] = value;

    public T? Get<T>()
        where T : class =>
        _state.TryGetValue(typeof(T), out object? value) ? (T)value : null;

    public T Require<T>()
        where T : class =>
        Get<T>() ?? throw new InvalidOperationException(
            $"The ingestion stage state '{typeof(T).Name}' was expected but is missing.");
}

/// <summary>نتیجهٔ اجرای یک مرحله برای ثبت در audit.</summary>
public enum IngestionStageOutcome
{
    /// <summary>مرحله کارِ واقعی انجام داد.</summary>
    Worked,

    /// <summary>مرحله no-op بود (کارش قبلاً انجام شده بود یا موضوعیت نداشت).</summary>
    Skipped,
}

/// <summary>
/// یک مرحله در یک pipelineِ مرحله‌ای (ingest یا delete). مرحله‌ها به‌ترتیبِ
/// <see cref="Order"/> اجرا می‌شوند و حالتِ مشترک را از <see cref="IngestionContext"/>
/// می‌خوانند/می‌نویسند.
/// </summary>
public interface IPipelineStage
{
    /// <summary>ترتیبِ اجرا؛ از <see cref="IngestionStageOrder"/> استفاده کنید.</summary>
    int Order { get; }

    Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken);
}

/// <summary>یک مرحله در pipelineِ «آپلود تا گراف».</summary>
public interface IIngestionStage : IPipelineStage;

/// <summary>یک مرحله در pipelineِ حذفِ سند.</summary>
public interface IDocumentDeletionStage : IPipelineStage;

/// <summary>
/// پیشرفتِ هر مرحله را به‌صورتِ audit ثبت می‌کند تا معلوم شود هر سند تا کجا رفته است.
/// پیاده‌سازی باید از یک <c>DbContext</c>ِ مستقل استفاده کند تا با تراکنش‌ها و
/// <c>ChangeTracker.Clear</c>ی که مرحله‌ها می‌زنند تداخل نکند.
/// </summary>
public interface IIngestionProgressRecorder
{
    /// <summary>شروعِ یک مرحله را ثبت می‌کند و شناسهٔ رکوردِ ساخته‌شده را برمی‌گرداند.</summary>
    Task<Guid> StartAsync(
        Guid documentId,
        IngestionOperation operation,
        string stageName,
        int order,
        CancellationToken cancellationToken);

    Task FinishAsync(Guid runId, IngestionStageOutcome outcome, CancellationToken cancellationToken);

    Task FailAsync(Guid runId, string error, CancellationToken cancellationToken);
}

/// <summary>pipelineِ واحد که مرحله‌های <see cref="IIngestionStage"/> را به‌ترتیبِ Order اجرا می‌کند.</summary>
public interface IIngestionPipeline
{
    Task<IngestionContext> RunAsync(Guid documentId, CancellationToken cancellationToken);
}

/// <summary>pipelineِ حذف که مرحله‌های <see cref="IDocumentDeletionStage"/> را به‌ترتیبِ Order اجرا می‌کند.</summary>
public interface IDocumentDeletionPipeline
{
    Task<IngestionContext> RunAsync(Guid documentId, CancellationToken cancellationToken);
}

/// <summary>صفِ درون‌پردازشیِ اسنادی که منتظرِ پردازش‌اند (آپلود و retry در آن می‌نویسند).</summary>
public interface IIngestionQueue
{
    ValueTask EnqueueAsync(Guid documentId, CancellationToken cancellationToken);

    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken);
}

/// <summary>
/// وقتی pipeline برای یک سند شکست می‌خورد فراخوانی می‌شود. هر فیچر می‌تواند پاک‌سازی/
/// علامت‌گذاریِ شکست را انجام دهد (مثلاً Knowledge وضعیتِ سند را Failed کند).
/// </summary>
public interface IIngestionFailureObserver
{
    Task OnFailedAsync(
        Guid documentId,
        Exception exception,
        CancellationToken cancellationToken);
}

/// <summary>
/// در startup، شناسهٔ اسنادی که پردازششان ناتمام مانده را برمی‌گرداند تا دوباره صف
/// شوند (resume پس از restart). هر فیچر می‌تواند منبعِ خودش را فراهم کند.
/// </summary>
public interface IIngestionBacklogSource
{
    Task<IReadOnlyCollection<Guid>> GetPendingDocumentIdsAsync(
        CancellationToken cancellationToken);
}
