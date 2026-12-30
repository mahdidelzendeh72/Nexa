namespace Maf.Client.Graph;

public sealed record GraphSnapshot(
    IReadOnlyList<GraphNodeView> Nodes,
    IReadOnlyList<GraphEdgeView> Edges,
    IReadOnlyList<GraphCommunityView> Communities);

public sealed record GraphNodeView(
    Guid Id,
    string Label,
    string Type,
    string Confidence,
    Guid? CommunityId);

public sealed record GraphEdgeView(
    Guid Id,
    Guid Source,
    Guid Target,
    string Type,
    double Weight,
    string Confidence);

public sealed record GraphCommunityView(
    Guid Id,
    string? Title,
    int MemberCount);

public sealed record SourceEvidenceView(
    Guid DocumentId,
    string? DocumentName,
    long? ChunkId,
    string SourceType,
    string? Snippet,
    double Strength);

public sealed record GraphNodeDetailView(
    Guid Id,
    string Label,
    string Type,
    string Confidence,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<SourceEvidenceView> Evidence);

public sealed record GraphEdgeDetailView(
    Guid Id,
    Guid Source,
    Guid Target,
    string? SourceLabel,
    string? TargetLabel,
    string Type,
    double Weight,
    string Confidence,
    IReadOnlyList<SourceEvidenceView> Evidence);

public sealed record GraphCommunityMemberView(
    Guid Id,
    string Label,
    string Type);

public sealed record GraphCommunityDetailView(
    Guid Id,
    string? Title,
    string? Summary,
    string? Model,
    int? TokenUsage,
    DateTimeOffset? GeneratedAt,
    IReadOnlyList<GraphCommunityMemberView> Members);

public sealed record StageRunView(
    string StageName,
    int Order,
    int Attempt,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs,
    string? Error);

public sealed record DocumentStageTimelineView(
    Guid DocumentId,
    IReadOnlyList<StageRunView> Stages);

// --- جست‌وجوی گراف ---

public sealed record GraphNodeCitation(Guid Id, string Label);

public sealed record GraphChunkCitation(long ChunkId, Guid DocumentId);

public sealed record GraphDocumentCitation(Guid Id, string Name);

public sealed record GraphCommunityCitation(Guid Id, string Title);

public sealed record GraphSearchCitations(
    IReadOnlyList<GraphNodeCitation> Nodes,
    IReadOnlyList<GraphChunkCitation> Chunks,
    IReadOnlyList<GraphDocumentCitation> Documents,
    IReadOnlyList<GraphCommunityCitation> Communities);

public sealed record GraphSearchResultView(
    string Query,
    string Context,
    GraphSearchCitations Citations);

public sealed record GraphChatCitations(
    IReadOnlyList<Guid> NodeIds,
    IReadOnlyList<GraphCommunityCitation> Communities);
