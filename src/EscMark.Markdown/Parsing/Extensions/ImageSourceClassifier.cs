using EscMark.Markdown.Abstractions.Parsing.Extensions;

namespace EscMark.Markdown.Parsing.Extensions;

/// <summary>
/// Classifies GitHub theme-visibility URL fragment suffixes (<c>#gh-dark-mode-only</c> and <c>#gh-light-mode-only</c>).
/// </summary>
internal sealed class ImageSourceClassifier
{
    private const string DarkOnlySuffix = "#gh-dark-mode-only";
    private const string LightOnlySuffix = "#gh-light-mode-only";

    internal static ImageThemeVisibility Classify(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return ImageThemeVisibility.Always;
        }

        if (url.EndsWith(DarkOnlySuffix, StringComparison.OrdinalIgnoreCase))
        {
            return ImageThemeVisibility.DarkOnly;
        }

        if (url.EndsWith(LightOnlySuffix, StringComparison.OrdinalIgnoreCase))
        {
            return ImageThemeVisibility.LightOnly;
        }

        return ImageThemeVisibility.Always;
    }

    internal static int ComputeInlineImageWidthCols(int? widthPx, string altText, byte headingLevel = 0, string? sourceUrl = null)
    {
        double approxCellW = headingLevel switch
        {
            1 => 16.0,
            2 => 13.0,
            3 => 11.0,
            _ => 9.0,
        };
        if (widthPx is { } px && px > 0)
        {
            return Math.Clamp((int)Math.Ceiling(px / approxCellW), 2, 16);
        }

        string label = string.IsNullOrWhiteSpace(altText) ? "img" : altText.Trim();
        int cols = Math.Clamp(label.Length + 2, 2, 16);
        if (IsLikelyBadgeUrl(sourceUrl))
        {
            cols = Math.Max(cols, 14);
        }

        return cols;
    }

    private static bool IsLikelyBadgeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return url.Contains("shields.io", StringComparison.OrdinalIgnoreCase)
            || url.Contains("badge.svg", StringComparison.OrdinalIgnoreCase)
            || url.Contains("badgen.net", StringComparison.OrdinalIgnoreCase)
            || url.Contains("codecov.io", StringComparison.OrdinalIgnoreCase)
            || url.Contains("coveralls.io", StringComparison.OrdinalIgnoreCase);
    }

    internal static string BuildInlinePlaceholderLabel(string altText, int targetCols)
    {
        string label = string.IsNullOrWhiteSpace(altText) ? "img" : altText.Trim();
        if (targetCols <= 2)
        {
            return new string(' ', Math.Max(2, targetCols));
        }

        int maxInner = targetCols - 2;
        if (label.Length > maxInner)
        {
            label = label[..maxInner];
        }

        int padTotal = Math.Max(0, maxInner - label.Length);
        int left = padTotal / 2;
        int right = padTotal - left;
        return $" {new string(' ', left)}{label}{new string(' ', right)} ";
    }
}
