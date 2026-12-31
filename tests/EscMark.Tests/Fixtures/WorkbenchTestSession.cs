using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Workbench;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Tests.Fixtures;

internal sealed class WorkbenchTestSession : IDisposable
{
    public WorkbenchTestSession(
        string? targetPath,
        ViewMode viewMode = ViewMode.SplitHorizontal,
        bool showFileTree = true,
        int widthPx = 1440,
        int heightPx = 900,
        string theme = "rider-dark")
    {
        MarkdownFactory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());
        WorkbenchFactoryInstance = WorkbenchFactory.CreateDefault(MarkdownFactory);

        WorkbenchSettings settings = WorkbenchSettings.Default.With(
            viewMode: viewMode,
            showFileTree: showFileTree,
            scaledHeadings: true,
            syncScrolling: true,
            wordWrapEditor: true,
            scrollEditorTables: true);

        Workbench = WorkbenchFactoryInstance.Open(targetPath, settings, theme);
        ResizeViewport(widthPx, heightPx);
    }

    public IMarkdownDocumentFactory MarkdownFactory { get; }

    public IWorkbenchFactory WorkbenchFactoryInstance { get; }

    public IWorkbench Workbench { get; }

    public void ResizeViewport(int widthPx, int heightPx)
    {
        Workbench.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = widthPx,
            HeightPx = heightPx,
            CellWidthPx = 9,
            CellHeightPx = 20,
            GutterCellWidthPx = 7,
            Heading1CellWidthPx = 14,
            Heading2CellWidthPx = 12,
            Heading3CellWidthPx = 10,
        });
    }

    public void PressKey(KeyCode key, KeyModifiers modifiers = KeyModifiers.None)
        => Workbench.Dispatch(new InputEvent.KeyPressed { Key = key, Modifiers = modifiers });

    public void TypeText(string text)
        => Workbench.Dispatch(new InputEvent.TextEntered { Text = text });

    public void Click(int x, int y, int clickCount = 1, KeyModifiers modifiers = KeyModifiers.None)
    {
        Workbench.Dispatch(new InputEvent.PointerDown { X = x, Y = y, ClickCount = clickCount, Modifiers = modifiers });
        Workbench.Dispatch(new InputEvent.PointerUp { X = x, Y = y });
    }

    public void Drag(int x1, int y1, int x2, int y2, KeyModifiers modifiers = KeyModifiers.None)
    {
        Workbench.Dispatch(new InputEvent.PointerDown { X = x1, Y = y1, ClickCount = 1, Modifiers = modifiers });
        Workbench.Dispatch(new InputEvent.PointerMoved { X = x2, Y = y2, PrimaryButtonHeld = true });
        Workbench.Dispatch(new InputEvent.PointerUp { X = x2, Y = y2 });
    }

    public string CopySelection()
    {
        Workbench.DrainEffects();
        Workbench.Execute(new DocumentCommand.Copy());
        IReadOnlyList<HostEffect> effects = Workbench.DrainEffects();
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (effects[i] is HostEffect.CopyToClipboard clip)
            {
                return clip.Text;
            }
        }

        return string.Empty;
    }

    public (int X, int Y) GetPreviewPixelPoint(int visualLineIndex, int column)
    {
        int previewTopY = Workbench.Layout.PreviewRect.Y
            + Workbench.Layout.DocumentHeaderHeightPx
            + Workbench.Layout.PanePaddingY;
        int textStartX = Workbench.Layout.PreviewContentOriginX + Workbench.Layout.PreviewTextStartOffsetPx;
        int cellW = Workbench.Preview.LineMetrics.GetLineCellWidth(visualLineIndex);
        int y = previewTopY + Workbench.Preview.LineMetrics.GetLineTopY(visualLineIndex) + 4 - Workbench.Preview.ScrollOffsetPx;
        int x = textStartX + (column * cellW);
        return (x, y);
    }

    public void Dispose() => Workbench.Dispose();
}
