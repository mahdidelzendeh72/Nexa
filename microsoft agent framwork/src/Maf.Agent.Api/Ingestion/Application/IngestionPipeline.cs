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

/// <summary>یک مرحله در pipelineِ واحدِ ingestion.</summary>
public interface IIngestionStage
{
    /// <summary>ترتیبِ اجرا؛ از <see cref="IngestionStageOrder"/> استفاده کنید.</summary>
    int Order { get; }

    Task ExecuteAsync(IngestionContext context, CancellationToken cancellationToken);
}

/// <summary>pipelineِ واحد که مرحله‌ها را به‌ترتیبِ <see cref="IIngestionStage.Order"/> اجرا می‌کند.</summary>
public interface IIngestionPipeline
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
