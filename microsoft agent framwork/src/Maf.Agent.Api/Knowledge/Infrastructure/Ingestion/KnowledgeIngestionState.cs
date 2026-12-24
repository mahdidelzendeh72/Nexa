using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>سند و تلاشِ درحال‌پردازش که بین مرحله‌های Knowledge رد می‌شوند.</summary>
internal sealed record KnowledgeIngestionState(
    KnowledgeDocument Document,
    KnowledgeProcessingAttempt Attempt);

/// <summary>بخش‌های متنِ استخراج‌شده از سند.</summary>
internal sealed record ExtractedSectionSet(IReadOnlyList<ExtractedSection> Sections);

/// <summary>
/// chunkهای ذخیره‌شدهٔ سند (با Id). مرحلهٔ Chunk یا آن‌ها را تازه می‌نویسد یا در skip
/// از DB بازسازی می‌کند؛ مرحلهٔ Embed برای تولیدِ embedding به متن و Idشان نیاز دارد.
/// </summary>
internal sealed record PersistedChunkSet(IReadOnlyList<KnowledgeChunk> Chunks);
