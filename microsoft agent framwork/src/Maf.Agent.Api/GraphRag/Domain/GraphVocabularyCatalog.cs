namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// واژگانِ پایهٔ کنترل‌شده برای نوعِ گره‌ها و رابطه‌ها. این فهرست به‌عنوان «پیشنهاد»
/// به مدل داده می‌شود؛ مدل آزاد است نوعِ تازه بسازد، اما این مجموعه نقطهٔ ثقل است و
/// امکانِ کنترل و محدودسازیِ رشدِ واژگان را فراهم می‌کند. چون در کد تعریف شده، همیشه
/// مشخص است «نوع‌های پایه چه هستند» و می‌توان جلوی فراتر رفتن از حدِ معقول را گرفت.
/// </summary>
public static class GraphVocabularyCatalog
{
    /// <summary>نوعِ گره‌های پایه که به‌عنوان پیشنهاد به مدل داده می‌شوند.</summary>
    public static IReadOnlyList<NodeType> BaseNodeTypes { get; } =
    [
        NodeType.Document,
        NodeType.Concept,
        NodeType.Paper,
        NodeType.Image,
        NodeType.Video,
        NodeType.Code,
        NodeType.Rationale,
    ];

    /// <summary>نوعِ رابطه‌های پایه که به‌عنوان پیشنهاد به مدل داده می‌شوند.</summary>
    public static IReadOnlyList<RelationType> BaseRelationTypes { get; } =
    [
        RelationType.References,
        RelationType.Inherits,
        RelationType.Imports,
        RelationType.Calls,
        RelationType.Contains,
        RelationType.ConceptuallyRelatedTo,
        RelationType.Defines,
        RelationType.Method,
        RelationType.SpecificallySimilarTo,
    ];

    /// <summary>نامِ متنیِ نوعِ گره‌های پایه (برای ساختِ پرامپت).</summary>
    public static IReadOnlyList<string> BaseNodeTypeNames { get; } =
        [.. BaseNodeTypes.Select(type => type.Value)];

    /// <summary>نامِ متنیِ نوعِ رابطه‌های پایه (برای ساختِ پرامپت).</summary>
    public static IReadOnlyList<string> BaseRelationTypeNames { get; } =
        [.. BaseRelationTypes.Select(type => type.Value)];
}
