namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// سیاست‌های مجوزدهیِ فیچر GraphRag. در این فاز به نقش‌های موجودِ Knowledge نگاشت
/// می‌شوند (گراف روی اسنادِ دانش ساخته می‌شود)؛ در صورت نیاز می‌توان بعداً نقش‌های
/// اختصاصی گراف اضافه کرد.
/// </summary>
public static class GraphRagPolicies
{
    public const string Read = "GraphRag.Read";
    public const string Manage = "GraphRag.Manage";
}
