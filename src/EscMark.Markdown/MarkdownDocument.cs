using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Syntax;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Markdown.Export;
using EscMark.Markdown.Layout;
using EscMark.Markdown.Parsing;
using EscMark.Markdown.Syntax;
using EscMark.Markdown.Tables;

namespace EscMark.Markdown;

/// <summary>
/// Lazy aggregate root implementing <see cref="IMarkdownDocument"/> over either raw Markdown text or logical lines,
/// supporting O(1) incremental line-edit highlight preservation.
/// </summary>
internal sealed class MarkdownDocument : IMarkdownDocument
{
    private readonly MarkdownParser _parser;
    private readonly LayoutComposer _layoutComposer;
    private readonly EditorMarkdownHighlighter _editorHighlighter;
    private readonly MarkdownTableFormatter _tableFormatter;

    private string? _sourceText;
    private IReadOnlyList<string>? _sourceLines;
    private ParsedMarkdown? _parsed;
    private IReadOnlyList<EditorTableRegion>? _tables;
    private DocumentHighlight? _highlight;
    private ChunkedHighlightRows? _highlightRows;
    private DocumentLayout? _cachedLayout;
    private int _cachedMaxColumns;
    private bool _cachedUseScaledHeadings;

    public MarkdownDocument(
        string sourceText,
        MarkdownParser parser,
        LayoutComposer layoutComposer,
        EditorMarkdownHighlighter editorHighlighter,
        MarkdownTableFormatter tableFormatter)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(layoutComposer);
        ArgumentNullException.ThrowIfNull(editorHighlighter);
        ArgumentNullException.ThrowIfNull(tableFormatter);

        _sourceText = sourceText;
        _parser = parser;
        _layoutComposer = layoutComposer;
        _editorHighlighter = editorHighlighter;
        _tableFormatter = tableFormatter;
    }

    public MarkdownDocument(
        IReadOnlyList<string> sourceLines,
        MarkdownParser parser,
        LayoutComposer layoutComposer,
        EditorMarkdownHighlighter editorHighlighter,
        MarkdownTableFormatter tableFormatter)
    {
        ArgumentNullException.ThrowIfNull(sourceLines);
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(layoutComposer);
        ArgumentNullException.ThrowIfNull(editorHighlighter);
        ArgumentNullException.ThrowIfNull(tableFormatter);

        _sourceLines = sourceLines;
        _parser = parser;
        _layoutComposer = layoutComposer;
        _editorHighlighter = editorHighlighter;
        _tableFormatter = tableFormatter;
    }

    private MarkdownDocument(
        IReadOnlyList<string> sourceLines,
        MarkdownParser parser,
        LayoutComposer layoutComposer,
        EditorMarkdownHighlighter editorHighlighter,
        MarkdownTableFormatter tableFormatter,
        ChunkedHighlightRows? highlightRows,
        IReadOnlyList<EditorTableRegion>? tables)
    {
        _sourceLines = sourceLines;
        _parser = parser;
        _layoutComposer = layoutComposer;
        _editorHighlighter = editorHighlighter;
        _tableFormatter = tableFormatter;
        _highlightRows = highlightRows;
        _tables = tables;
        if (highlightRows is not null)
        {
            _highlight = highlightRows.Count == 0
                ? DocumentHighlight.Empty
                : new DocumentHighlight { Lines = highlightRows };
        }
    }

    public string SourceText
    {
        get
        {
            if (_sourceText is null)
            {
                IReadOnlyList<string> lines = _sourceLines ?? [];
                _sourceText = lines.Count == 0 ? string.Empty : string.Join('\n', lines);
            }

            return _sourceText;
        }
    }

    public IReadOnlyList<string> SourceLines
    {
        get
        {
            if (_sourceLines is null)
            {
                _sourceLines = SplitLines(_sourceText ?? string.Empty);
            }

            return _sourceLines;
        }
    }

    public IReadOnlyList<MarkdownBlock> Blocks => GetParsed().Blocks;

    public IReadOnlyList<DocumentLink> Links => GetParsed().Links;

    public IReadOnlyList<EditorTableRegion> Tables
    {
        get
        {
            if (_tables is null)
            {
                _tables = _sourceLines is not null
                    ? _tableFormatter.FindTables(_sourceLines)
                    : _tableFormatter.FindTables(_sourceText ?? string.Empty);
            }

            return _tables;
        }
    }

    public DocumentLayout CreateLayout(DocumentLayoutOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        int effectiveWidth = Math.Max(options.MaxColumns, 16);
        if (_cachedLayout is not null
            && _cachedMaxColumns == effectiveWidth
            && _cachedUseScaledHeadings == options.UseScaledHeadings)
        {
            return _cachedLayout;
        }

        DocumentLayout layout = _layoutComposer.Compose(GetParsed(), effectiveWidth, options.UseScaledHeadings);
        _cachedLayout = layout;
        _cachedMaxColumns = effectiveWidth;
        _cachedUseScaledHeadings = options.UseScaledHeadings;
        return layout;
    }

    public DocumentHighlight Highlight()
    {
        if (_highlight is null)
        {
            ChunkedHighlightRows rows;
            if (_sourceLines is not null)
            {
                rows = _sourceLines.Count == 0
                    ? ChunkedHighlightRows.Empty
                    : _editorHighlighter.HighlightDocument(_sourceLines);
            }
            else
            {
                string text = _sourceText ?? string.Empty;
                rows = text.Length == 0
                    ? ChunkedHighlightRows.Empty
                    : _editorHighlighter.HighlightDocument(text);
            }

            _highlightRows = rows;
            _highlight = rows.Count == 0
                ? DocumentHighlight.Empty
                : new DocumentHighlight
                {
                    Lines = rows,
                };
        }

        return _highlight;
    }

    public TableFormatResult FormatTables()
        => _tableFormatter.FormatLines(SourceLines);

    public TableFormatResult FormatTable(EditorTableId tableId)
    {
        IReadOnlyList<EditorTableRegion> tables = Tables;
        for (int i = 0; i < tables.Count; i++)
        {
            if (tables[i].Id == tableId)
            {
                return _tableFormatter.FormatRange(SourceLines, tables[i].Lines);
            }
        }

        return TableFormatResult.Unchanged;
    }

    public string ExportHtml(HtmlExportOptions? options = null)
        => new MarkdownHtmlExporter().Export(GetParsed().Blocks, options);

    public IMarkdownDocument WithLineEdit(
        IReadOnlyList<string> updatedLines,
        int startLine,
        int oldLineCount,
        int newLineCount,
        bool mayAffectTables = true)
    {
        ArgumentNullException.ThrowIfNull(updatedLines);

        ChunkedHighlightRows? nextRows = null;
        if (_highlightRows is not null)
        {
            nextRows = _editorHighlighter.ApplyLineEdit(
                updatedLines,
                _highlightRows,
                startLine,
                oldLineCount,
                newLineCount);
        }

        IReadOnlyList<EditorTableRegion>? preservedTables = null;
        if (!mayAffectTables && oldLineCount == newLineCount && _tables is not null)
        {
            preservedTables = _tables;
        }

        return new MarkdownDocument(
            updatedLines,
            _parser,
            _layoutComposer,
            _editorHighlighter,
            _tableFormatter,
            nextRows,
            preservedTables);
    }

    private ParsedMarkdown GetParsed()
    {
        if (_parsed is null)
        {
            _parsed = _parser.Parse(SourceText);
        }

        return _parsed;
    }

    private static IReadOnlyList<string> SplitLines(string text)
    {
        if (text.Length == 0)
        {
            return [];
        }

        ReadOnlySpan<char> span = text.AsSpan();
        int estimatedLines = Math.Max(16, text.Length / 40);
        List<string> lines = new(estimatedLines);
        int pos = 0;
        while (pos <= span.Length)
        {
            int nl = span[pos..].IndexOf('\n');
            if (nl < 0)
            {
                lines.Add(pos == 0 ? text : text[pos..]);
                break;
            }

            int end = pos + nl;
            int contentEnd = end > pos && span[end - 1] == '\r' ? end - 1 : end;
            lines.Add(contentEnd == pos ? string.Empty : text[pos..contentEnd]);
            pos = end + 1;
        }

        return lines;
    }
}
