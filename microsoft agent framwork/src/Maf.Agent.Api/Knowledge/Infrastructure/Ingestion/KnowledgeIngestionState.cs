using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>سند و تلاشِ درحال‌پردازش که بین مرحله‌های Knowledge رد می‌شوند.</summary>
internal sealed record KnowledgeIngestionState(
    KnowledgeDocument Document,
    KnowledgeProcessingAttempt Attempt);

/// <summary>بخش‌های متنِ استخراج‌شده از سند.</summary>
internal sealed record ExtractedSectionSet(IReadOnlyList<ExtractedSection> Sections);

/// <summary>پیش‌نویسِ chunkهای تولیدشده.</summary>
internal sealed record KnowledgeChunkDraftSet(IReadOnlyList<KnowledgeChunkDraft> Drafts);

/// <summary>نتیجهٔ تولیدِ embedding برای chunkها.</summary>
internal sealed record KnowledgeEmbeddingResult(KnowledgeEmbeddingBatch Batch);
