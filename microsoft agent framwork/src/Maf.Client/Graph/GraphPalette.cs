namespace Maf.Client.Graph;

/// <summary>
/// رنگِ قطعی برای یک کلید (شناسهٔ جامعه یا نوعِ گره) تا رنگِ گره‌ها در گراف با legend
/// هم‌خوان باشد. از یک پالتِ ثابت و هشِ FNV استفاده می‌کند تا یک کلید همیشه یک رنگ بگیرد.
/// </summary>
public static class GraphPalette
{
    public const string Fallback = "#b0b7c3";

    private static readonly string[] Colors =
    [
        "#4e79a7", "#59a14f", "#e15759", "#f28e2b", "#b07aa1", "#76b7b2",
        "#edc948", "#ff9da7", "#9c755f", "#86bcb6", "#d37295", "#8cd17d",
    ];

    public static string ForKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return Fallback;
        }

        uint hash = 2166136261u;
        foreach (char character in key)
        {
            hash ^= character;
            hash *= 16777619u;
        }

        return Colors[(int)(hash % (uint)Colors.Length)];
    }

    /// <summary>
    /// رنگِ مجزا برای یک اندیس بر اساسِ «زاویهٔ طلایی» تا موجودیت‌های پرتعداد
    /// (مثل جامعه‌ها که بیش از تعدادِ پالت هستند) رنگِ یکتا و همسایه‌های متمایز بگیرند.
    /// </summary>
    public static string DistinctColor(int index)
    {
        double hue = index * 137.508 % 360.0;
        int lightness = index % 2 == 0 ? 55 : 45;
        return FormattableString.Invariant($"hsl({hue:0.##}, 62%, {lightness}%)");
    }
}
