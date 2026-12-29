namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>حالتِ جست‌وجوی گراف.</summary>
public enum GraphSearchMode
{
    /// <summary>موجودیت‌محور: گره‌های کاندید از تطبیقِ متنیِ برچسب/توضیحات + چانکِ اسنادشان.</summary>
    Local,

    /// <summary>معنایی: embeddingِ سؤال و نزدیک‌ترین چانکِ اسناد.</summary>
    Semantic,

    /// <summary>جامعه‌محور: عنوان و توضیحِ جوامع.</summary>
    Global,

    /// <summary>ترکیبی: ۳ جامعهٔ بزرگ + چانکِ گره‌های برتر + چانکِ معنایی.</summary>
    Hybrid,
}

/// <summary>گرهِ ارجاع‌شده در پاسخ؛ برای نمایشِ انیمیشنیِ glow روی گراف.</summary>
public sealed record GraphNodeCitation(Guid Id, string Label);

/// <summary>چانکِ سندِ ارجاع‌شده در پاسخ.</summary>
public sealed record GraphChunkCitation(long ChunkId, Guid DocumentId);

/// <summary>سندِ ارجاع‌شده در پاسخ به‌همراه نامش.</summary>
public sealed record GraphDocumentCitation(Guid Id, string Name);

/// <summary>جامعهٔ ارجاع‌شده در جست‌وجوی جامعه‌محور.</summary>
public sealed record GraphCommunityCitation(Guid Id, string Title);

/// <summary>ارجاع‌های پاسخ به گراف: گره‌ها، چانک‌ها، اسناد و جوامع.</summary>
public sealed record GraphSearchCitations(
    IReadOnlyList<GraphNodeCitation> Nodes,
    IReadOnlyList<GraphChunkCitation> Chunks,
    IReadOnlyList<GraphDocumentCitation> Documents,
    IReadOnlyList<GraphCommunityCitation> Communities);

/// <summary>
/// نتیجهٔ جست‌وجوی گراف: یک رشتهٔ <see cref="Context"/> (برای دادن به مدل یا نمایش) و
/// <see cref="Citations"/> (برای glow روی گراف در فرانت).
/// </summary>
public sealed record GraphSearchResult(
    string Query,
    GraphSearchMode Mode,
    string Context,
    GraphSearchCitations Citations);

/// <summary>جست‌وجوی گراف: رشتهٔ context + citation به گراف را برمی‌گرداند (بدونِ LLM).</summary>
public interface IGraphSearchService
{
    Task<GraphSearchResult> SearchAsync(
        string query,
        GraphSearchMode mode,
        int limit,
        CancellationToken cancellationToken);
}
