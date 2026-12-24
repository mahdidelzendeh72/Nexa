using System.IO.Compression;
using System.Text.Json;
using Maf.Agent.Api.Knowledge.Application;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// بخش‌های استخراج‌شده را برای ذخیره در ستونِ <c>ExtractedSections</c> به/از bytea
/// تبدیل می‌کند: JSON سپس فشرده‌سازیِ Brotli. این یک دغدغهٔ serialization/compression
/// است و عمداً خارج از entity نگه داشته شده تا نوشتنِ sections بدونِ بارگذاریِ blobِ
/// فایلِ اصلی (ستونِ Data که تا ۱۰۰MB است) با ExecuteUpdate انجام شود.
/// </summary>
internal static class ExtractedSectionCodec
{
    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web);

    public static byte[] Compress(IReadOnlyList<ExtractedSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(sections, SerializerOptions);
        using MemoryStream output = new();
        using (BrotliStream brotli = new(output, CompressionLevel.Optimal))
        {
            brotli.Write(json);
        }

        return output.ToArray();
    }

    public static IReadOnlyList<ExtractedSection> Decompress(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        using MemoryStream input = new(data);
        using BrotliStream brotli = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        brotli.CopyTo(output);
        output.Position = 0;

        return JsonSerializer.Deserialize<List<ExtractedSection>>(output, SerializerOptions)
            ?? [];
    }
}
