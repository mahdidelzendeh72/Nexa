namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// یک رکورد provenance/شاهد: نشان می‌دهد یک گره یا یال از کدام سند و چانک آمده است.
/// هر گره/یال می‌تواند چند <see cref="GraphSourceLink"/> داشته باشد (مثلاً از چند چانک
/// یا چند سند). این مدل دو کار می‌کند: (۱) نمایشِ شاهد در پاسخ‌ها، (۲) مدیریتِ چرخهٔ
/// عمر — با حذف/آپدیت سند می‌توان لینک‌های متأثر را یافت و گره/یالِ یتیم را پاک کرد.
/// <para>
/// <see cref="SourceHash"/> هشِ محتوای چانکِ مبدأ در لحظهٔ ساخت است و به تشخیصِ
/// تغییرِ واقعیِ محتوا هنگام آپدیت سند کمک می‌کند تا فقط چانک‌های تغییرکرده دوباره
/// استخراج شوند.
/// </para>
/// </summary>
public sealed class GraphSourceLink
{
    public const int MaxSnippetLength = 4096;
    public const int MaxSourceHashLength = 128;
    public const int MaxSourceTypeLength = 64;

    private GraphSourceLink()
    {
    }

    private GraphSourceLink(
        GraphEntityKind entityKind,
        Guid entityId,
        Guid documentId,
        long? chunkId,
        string sourceType,
        string sourceHash,
        string? snippet,
        double strength,
        DateTimeOffset createdAt)
    {
        if (entityId == Guid.Empty)
        {
            throw new ArgumentException("An entity identifier is required.", nameof(entityId));
        }

        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document identifier is required.", nameof(documentId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourceType);
        if (sourceType.Length > MaxSourceTypeLength)
        {
            throw new ArgumentException(
                $"A source type cannot exceed {MaxSourceTypeLength} characters.",
                nameof(sourceType));
        }

        if (chunkId is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(chunkId),
                chunkId,
                "A chunk identifier must be positive when supplied.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourceHash);
        if (sourceHash.Length > MaxSourceHashLength)
        {
            throw new ArgumentException(
                $"A source hash cannot exceed {MaxSourceHashLength} characters.",
                nameof(sourceHash));
        }

        if (double.IsNaN(strength) || double.IsInfinity(strength) || strength < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(strength),
                strength,
                "A contributed strength must be a finite, non-negative number.");
        }

        string? trimmedSnippet = string.IsNullOrWhiteSpace(snippet) ? null : snippet.Trim();
        if (trimmedSnippet is { Length: > MaxSnippetLength })
        {
            trimmedSnippet = trimmedSnippet[..MaxSnippetLength];
        }

        EntityKind = entityKind;
        EntityId = entityId;
        DocumentId = documentId;
        ChunkId = chunkId;
        SourceType = sourceType.Trim().ToLowerInvariant();
        SourceHash = sourceHash.Trim();
        Snippet = trimmedSnippet;
        Strength = strength;
        CreatedAt = createdAt;
    }

    public long Id { get; private set; }
    public GraphEntityKind EntityKind { get; private set; }
    public Guid EntityId { get; private set; }
    public Guid DocumentId { get; private set; }
    public long? ChunkId { get; private set; }

    /// <summary>نوعِ منبع (مثل <c>file</c> / <c>website</c> / <c>database</c> / <c>notion</c>).</summary>
    public string SourceType { get; private set; } = null!;

    /// <summary>هشِ محتوای چانکِ مبدأ در لحظهٔ ساخت؛ برای تشخیص تغییر هنگام آپدیت سند.</summary>
    public string SourceHash { get; private set; } = null!;

    /// <summary>متنِ شاهد برای نمایش در پاسخ (اختیاری).</summary>
    public string? Snippet { get; private set; }

    /// <summary>
    /// سهمِ همین شاهد به وزنِ یال (برای linkِ یال = strengthِ همان occurrence؛ برای
    /// linkِ گره = 0). هنگامِ حذف/تغییرِ سند با این مقدار، سهمِ سند از وزنِ یال دقیق کم
    /// می‌شود.
    /// </summary>
    public double Strength { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static GraphSourceLink ForNode(
        Guid nodeId,
        Guid documentId,
        long? chunkId,
        string sourceType,
        string sourceHash,
        string? snippet,
        DateTimeOffset createdAt) =>
        new(
            GraphEntityKind.Node,
            nodeId,
            documentId,
            chunkId,
            sourceType,
            sourceHash,
            snippet,
            0d,
            createdAt);

    /// <summary>
    /// این شاهد را به یک موجودیتِ دیگرِ هم‌نوع منتقل می‌کند؛ در جریانِ dedup وقتی گره/یالِ
    /// تکراری در متعارف (canonical) ادغام می‌شود استفاده می‌شود تا provenance حفظ شود و
    /// فقط موجودیتِ مقصدش عوض شود.
    /// </summary>
    public void ReassignEntity(Guid entityId)
    {
        if (entityId == Guid.Empty)
        {
            throw new ArgumentException("An entity identifier is required.", nameof(entityId));
        }

        EntityId = entityId;
    }

    public static GraphSourceLink ForEdge(
        Guid edgeId,
        Guid documentId,
        long? chunkId,
        string sourceType,
        string sourceHash,
        string? snippet,
        double strength,
        DateTimeOffset createdAt) =>
        new(
            GraphEntityKind.Edge,
            edgeId,
            documentId,
            chunkId,
            sourceType,
            sourceHash,
            snippet,
            strength,
            createdAt);
}
