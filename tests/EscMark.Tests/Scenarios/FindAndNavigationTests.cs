using EscMark.Html;
using EscMark.Markdown;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Tests.Fixtures;
using EscMark.Workbench;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class FindAndNavigationTests
{
    [Fact]
    public void DualPaneFindMatchCaseToggleAndNavigationWorkCorrectly()
    {
        using var session = new WorkbenchTestSession(RepoPaths.KitchenSinkPath, ViewMode.SplitHorizontal, showFileTree: true);
        IWorkbench wb = session.Workbench;

        wb.Execute(new ViewCommand.Find());
        Assert.True(wb.FindBar.IsOpen);

        session.TypeText("computescrollbarthumb");
        int insensitivePreview = wb.FindBar.PreviewMatches.Matches.Count;
        int insensitiveEditor = wb.FindBar.EditorMatches.Matches.Count;
        Assert.True(insensitivePreview > 0);
        Assert.True(insensitiveEditor > 0);

        // Cycle forward and backward across matches.
        session.PressKey(KeyCode.Enter);
        session.PressKey(KeyCode.Enter, KeyModifiers.Shift);

        // Toggle MatchCase ON via clicking the CaseButton rect.
        PaneRect caseBtn = wb.FindBar.Layout.CaseButton;
        session.Click(caseBtn.X + (caseBtn.Width / 2), caseBtn.Y + (caseBtn.Height / 2));
        Assert.True(wb.FindBar.MatchCase);
        Assert.Empty(wb.FindBar.PreviewMatches.Matches);
        Assert.Empty(wb.FindBar.EditorMatches.Matches);

        // Toggle MatchCase OFF restores previous match counts.
        session.Click(caseBtn.X + (caseBtn.Width / 2), caseBtn.Y + (caseBtn.Height / 2));
        Assert.False(wb.FindBar.MatchCase);
        Assert.Equal(insensitivePreview, wb.FindBar.PreviewMatches.Matches.Count);

        session.PressKey(KeyCode.Escape);
        Assert.False(wb.FindBar.IsOpen);
    }

    [Fact]
    public void ViewModeSwitchingTableFormattingAndDialogsOperateCleanly()
    {
        using var session = new WorkbenchTestSession(RepoPaths.KitchenSinkPath, ViewMode.Preview, showFileTree: false);
        IWorkbench wb = session.Workbench;

        // Switching from Preview -> Editor must materialize editor wrap rows.
        wb.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.Editor });
        Assert.True(wb.Editor.WrapRows.Count >= 259);

        wb.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitVertical });
        wb.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal });
        Assert.Equal(ViewMode.SplitHorizontal, wb.Appearance.ViewMode);

        // Format tables command executes without throwing and preserves table count.
        int tableCountBefore = wb.Document.MarkdownDocument.Tables.Count;
        Assert.Equal(4, tableCountBefore);
        wb.Execute(new DocumentCommand.FormatTables());
        Assert.Equal(tableCountBefore, wb.Document.MarkdownDocument.Tables.Count);

        // Modal dialogs open and close cleanly with Escape.
        wb.Execute(new DialogCommand.ShowAbout());
        Assert.IsType<ActiveOverlay.About>(wb.Dialogs.Overlay);
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);

        wb.Execute(new DialogCommand.ShowHelp());
        Assert.IsType<ActiveOverlay.Help>(wb.Dialogs.Overlay);
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);

        wb.Execute(new NavigationCommand.OpenLinks());
        Assert.IsType<ActiveOverlay.LinkPicker>(wb.Dialogs.Overlay);
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);
    }

    [Fact]
    public void LinkedImageOpensViewerByDefaultAndSupportsPillViewerButtonCtrlClickMiddleClickAndHistory()
    {
        using var workspace = new TempWorkspaceFixture();
        string otherPath = workspace.WriteFile("other.md", "# Target Document\n\nReached via link.\n");
        workspace.WriteFile("hero.png", "placeholder");
        string indexPath = workspace.WriteFile(
            "index.md",
            """
            # Index Document

            [![Hero Preview](hero.png)](other.md)

            Read the [other document](other.md) for details.
            """);

        IMarkdownDocumentFactory mdFactory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());
        IWorkbenchFactory wbFactory = WorkbenchFactory.CreateDefault(mdFactory, imageSizeReader: new FixedImageSizeReader(800, 500));
        WorkbenchSettings settings = WorkbenchSettings.Default.With(viewMode: ViewMode.Preview, showFileTree: false);
        using IWorkbench wb = wbFactory.Open(indexPath, settings, "rider-dark");
        wb.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = 1440,
            HeightPx = 900,
            CellWidthPx = 9,
            CellHeightPx = 20,
            GutterCellWidthPx = 7,
            Heading1CellWidthPx = 14,
            Heading2CellWidthPx = 12,
            Heading3CellWidthPx = 10,
        });
        wb.DrainEffects();

        ImageRegion image = Assert.Single(wb.Document.Layout.Images);
        Assert.Equal("other.md", image.LinkTarget);

        ImageVisualBounds? bounds = wb.Preview.ComputeImageBounds(image);
        Assert.NotNull(bounds);
        PaneRect? pillRectOpt = wb.Preview.ComputeImageLinkButtonRect(image);
        Assert.True(pillRectOpt.HasValue);
        PaneRect pillRect = pillRectOpt.Value;

        // Plain left-click on linked image body opens Image Viewer rather than replacing the document.
        int bodyX = bounds.BoxRect.X + 20;
        int bodyY = bounds.BoxRect.Y + (bounds.BoxRect.Height / 2);
        wb.Dispatch(new InputEvent.PointerDown { X = bodyX, Y = bodyY, ClickCount = 1, Modifiers = KeyModifiers.None });
        wb.Dispatch(new InputEvent.PointerUp { X = bodyX, Y = bodyY });

        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);
        ActiveOverlay.ImageViewer viewer = Assert.IsType<ActiveOverlay.ImageViewer>(wb.Dialogs.Overlay);
        Assert.Equal("other.md", viewer.LinkTarget);

        ImageViewerLayout viewerLayout = wb.Dialogs.ComputeImageViewerLayout(viewer);
        Assert.True(viewerLayout.HasLinkTarget);
        Assert.Equal(
            ImageViewerButton.OpenLink,
            viewerLayout.HitTestButton(
                viewerLayout.OpenLinkButton.X + (viewerLayout.OpenLinkButton.Width / 2),
                viewerLayout.OpenLinkButton.Y + (viewerLayout.OpenLinkButton.Height / 2)));

        // Clicking Open Link inside the Image Viewer closes it and navigates in-place to other.md.
        int openLinkX = viewerLayout.OpenLinkButton.X + (viewerLayout.OpenLinkButton.Width / 2);
        int openLinkY = viewerLayout.OpenLinkButton.Y + (viewerLayout.OpenLinkButton.Height / 2);
        wb.Dispatch(new InputEvent.PointerDown { X = openLinkX, Y = openLinkY, ClickCount = 1, Modifiers = KeyModifiers.None });
        wb.Dispatch(new InputEvent.PointerUp { X = openLinkX, Y = openLinkY });

        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);
        Assert.Equal(Path.GetFullPath(otherPath), wb.Document.ActiveFile?.FullPath);

        // Alt+Left navigates back to index.md; Alt+Right steps forward; Alt+Left returns to index.md.
        wb.Dispatch(new InputEvent.KeyPressed { Key = KeyCode.Left, Modifiers = KeyModifiers.Alt });
        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);

        wb.Dispatch(new InputEvent.KeyPressed { Key = KeyCode.Right, Modifiers = KeyModifiers.Alt });
        Assert.Equal(Path.GetFullPath(otherPath), wb.Document.ActiveFile?.FullPath);

        wb.Dispatch(new InputEvent.KeyPressed { Key = KeyCode.Left, Modifiers = KeyModifiers.Alt });
        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);

        // Hovering and clicking the floating Open Link pill navigates in-place to other.md.
        int pillX = pillRect.X + (pillRect.Width / 2);
        int pillY = pillRect.Y + (pillRect.Height / 2);
        wb.Dispatch(new InputEvent.PointerMoved { X = pillX, Y = pillY, PrimaryButtonHeld = false });
        Assert.Equal(image.Id, wb.Chrome.Hover.ImageLinkButtonId);
        Assert.Equal("other.md", wb.Chrome.Hover.LinkUrl);

        wb.Dispatch(new InputEvent.PointerDown { X = pillX, Y = pillY, ClickCount = 1, Modifiers = KeyModifiers.None });
        wb.Dispatch(new InputEvent.PointerUp { X = pillX, Y = pillY });
        Assert.Equal(Path.GetFullPath(otherPath), wb.Document.ActiveFile?.FullPath);

        wb.Execute(new NavigationCommand.GoBack());
        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);
        wb.DrainEffects();

        // Ctrl+Click on linked image body opens other.md in a new EscMark window without replacing index.md.
        wb.Dispatch(new InputEvent.PointerDown { X = bodyX, Y = bodyY, ClickCount = 1, Modifiers = KeyModifiers.Control });
        wb.Dispatch(new InputEvent.PointerUp { X = bodyX, Y = bodyY });
        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);
        Assert.Contains(
            wb.DrainEffects(),
            e => e is HostEffect.OpenInNewWindow win && string.Equals(win.FilePath, Path.GetFullPath(otherPath), StringComparison.Ordinal));

        // Middle-click on linked image also emits HostEffect.OpenInNewWindow and leaves index.md active.
        wb.Dispatch(new InputEvent.MiddlePointerDown { X = bodyX, Y = bodyY });
        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);
        Assert.Contains(
            wb.DrainEffects(),
            e => e is HostEffect.OpenInNewWindow win && string.Equals(win.FilePath, Path.GetFullPath(otherPath), StringComparison.Ordinal));

        // Ctrl+Click and Middle-click on a regular Markdown text link also open in a new window.
        int linkLine = -1;
        int linkCol = -1;
        for (int i = 0; i < wb.Document.Layout.Lines.Count; i++)
        {
            string plain = wb.Document.Layout.Lines[i].ExtractPlainText();
            int idx = plain.IndexOf("other document", StringComparison.Ordinal);
            if (idx >= 0)
            {
                linkLine = i;
                linkCol = idx + 2;
                break;
            }
        }

        Assert.True(linkLine >= 0);
        int textY = wb.Layout.PreviewRect.Y + wb.Layout.DocumentHeaderHeightPx + wb.Layout.PanePaddingY
            + wb.Preview.LineMetrics.GetLineTopY(linkLine) + 4 - wb.Preview.ScrollOffsetPx;
        int textX = wb.Layout.PreviewContentOriginX + wb.Layout.PreviewTextStartOffsetPx
            + (linkCol * wb.Preview.LineMetrics.GetLineCellWidth(linkLine));

        wb.Dispatch(new InputEvent.PointerDown { X = textX, Y = textY, ClickCount = 1, Modifiers = KeyModifiers.Control });
        wb.Dispatch(new InputEvent.PointerUp { X = textX, Y = textY });
        Assert.Equal(Path.GetFullPath(indexPath), wb.Document.ActiveFile?.FullPath);
        Assert.Contains(
            wb.DrainEffects(),
            e => e is HostEffect.OpenInNewWindow win && string.Equals(win.FilePath, Path.GetFullPath(otherPath), StringComparison.Ordinal));

        wb.Dispatch(new InputEvent.MiddlePointerDown { X = textX, Y = textY });
        Assert.Contains(
            wb.DrainEffects(),
            e => e is HostEffect.OpenInNewWindow win && string.Equals(win.FilePath, Path.GetFullPath(otherPath), StringComparison.Ordinal));
    }

    [Fact]
    public void NavigationHistoryRestoresScrollOffsetAndHonorsUnsavedChangesGuard()
    {
        using var workspace = new TempWorkspaceFixture();
        string filler = string.Join("\n\n", Enumerable.Range(1, 50).Select(static i => $"Paragraph {i} with enough content to scroll cleanly."));
        string firstPath = workspace.WriteFile("first.md", $"# First\n\n{filler}\n\nJump to [Second](second.md).\n");
        string secondPath = workspace.WriteFile("second.md", "# Second\n\nDestination content.\n");

        using var session = new WorkbenchTestSession(firstPath, ViewMode.SplitHorizontal, showFileTree: false);
        IWorkbench wb = session.Workbench;

        // Scroll preview down before following the link to second.md via LinkPicker.
        wb.Dispatch(new InputEvent.MouseWheel
        {
            X = wb.Layout.PreviewRect.X + 40,
            Y = wb.Layout.PreviewRect.Y + 80,
            DeltaLines = -8f,
        });
        int scrollBeforeJump = wb.Preview.ScrollOffsetPx;
        Assert.True(scrollBeforeJump > 0);

        wb.Execute(new NavigationCommand.OpenLinks());
        session.PressKey(KeyCode.Enter);
        Assert.Equal(Path.GetFullPath(secondPath), wb.Document.ActiveFile?.FullPath);
        Assert.Equal(0, wb.Preview.ScrollOffsetPx);

        // Navigate back restores first.md and its previous preview scroll position.
        wb.Execute(new NavigationCommand.GoBack());
        Assert.Equal(Path.GetFullPath(firstPath), wb.Document.ActiveFile?.FullPath);
        Assert.Equal(scrollBeforeJump, wb.Preview.ScrollOffsetPx);

        // Make an unsaved edit on first.md; GoForward must trigger the UnsavedChanges guard.
        session.PressKey(KeyCode.I);
        session.TypeText("edited ");
        Assert.True(wb.Document.IsDirty);

        wb.Execute(new NavigationCommand.GoForward());
        ActiveOverlay.UnsavedChanges unsaved = Assert.IsType<ActiveOverlay.UnsavedChanges>(wb.Dialogs.Overlay);
        PendingUnsavedAction.NavigateHistory pending = Assert.IsType<PendingUnsavedAction.NavigateHistory>(unsaved.PendingAction);
        Assert.True(pending.Forward);

        // Cancel keeps first.md open.
        session.PressKey(KeyCode.Escape);
        Assert.IsType<ActiveOverlay.None>(wb.Dialogs.Overlay);
        Assert.Equal(Path.GetFullPath(firstPath), wb.Document.ActiveFile?.FullPath);

        // Choosing Don't Save completes the forward navigation to second.md.
        wb.Execute(new NavigationCommand.GoForward());
        UnsavedDialogLayout dlgLayout = wb.Dialogs.ComputeUnsavedLayout();
        session.Click(
            dlgLayout.DontSaveButton.X + (dlgLayout.DontSaveButton.Width / 2),
            dlgLayout.DontSaveButton.Y + (dlgLayout.DontSaveButton.Height / 2));
        Assert.Equal(Path.GetFullPath(secondPath), wb.Document.ActiveFile?.FullPath);
    }

    [Fact]
    public void ShadcnStyleAndPalettesParseLayoutSwitchAndPairDarkLight()
    {
        IMarkdownDocumentFactory mdFactory = MarkdownDocumentFactory.CreateDefault(HtmlParserFactory.CreateDefault());
        IWorkbenchFactory wbFactory = WorkbenchFactory.CreateDefault(mdFactory);

        Assert.Equal(UiStyle.Shadcn, wbFactory.StyleParser.Parse("shadcn"));
        Assert.Equal(UiStyle.Shadcn, wbFactory.StyleParser.Parse("shadcn-ui"));
        Assert.Equal(UiStyle.Shadcn, wbFactory.StyleParser.Parse("ShadcnUI"));

        using var session = new WorkbenchTestSession(RepoPaths.KitchenSinkPath, ViewMode.SplitHorizontal, showFileTree: true);
        IWorkbench wb = session.Workbench;

        wb.Execute(new ThemeCommand.SetStyle { Style = UiStyle.Shadcn });
        Assert.Equal(UiStyle.Shadcn, wb.Appearance.Style);
        Assert.True(wb.Appearance.UseScaledHeadings);
        Assert.Equal(10, wb.Layout.FileTreeRect.X);
        Assert.Equal(10, wb.Layout.TreeSplitterRect.Width);
        Assert.Equal(10, wb.Layout.SplitDividerRect.Width);

        wb.Execute(new ThemeCommand.SelectBuiltInTheme { Theme = BuiltInTheme.ShadcnDark });
        Assert.Equal("Shadcn Dark", wb.Appearance.ActiveThemeName);
        Assert.False(wb.Appearance.IsLightTheme);

        wb.Execute(new ThemeCommand.ToggleDarkLight());
        Assert.Equal("Shadcn Light", wb.Appearance.ActiveThemeName);
        Assert.True(wb.Appearance.IsLightTheme);

        wb.Execute(new ThemeCommand.ToggleDarkLight());
        Assert.Equal("Shadcn Dark", wb.Appearance.ActiveThemeName);
        Assert.False(wb.Appearance.IsLightTheme);

        // Appearance popup exposes Shadcn themes and Shadcn style.
        wb.Execute(new ThemeCommand.ToggleAppearancePopup());
        Assert.True(wb.Chrome.IsAppearancePopupOpen);
        IReadOnlyList<PopupItem> appearanceItems = wb.Chrome.Snapshot.AppearancePopupItems;
        Assert.Contains(appearanceItems, item => item.Entry.Label == "Shadcn Dark" && item.Entry.IsChecked);
        Assert.Contains(appearanceItems, item => item.Entry.Label == "Shadcn Light" && !item.Entry.IsChecked);
        Assert.Contains(appearanceItems, item => item.Entry.Label == "Shadcn" && item.Entry.IsChecked);

        WorkbenchSettings captured = wb.Appearance.CaptureSettings(1440, 900, 14);
        Assert.Equal(UiStyle.Shadcn, captured.Style);
        Assert.Equal("Shadcn Dark", captured.Theme);
        Assert.Equal("Shadcn Dark", captured.LastDarkTheme);
        Assert.Equal("Shadcn Light", captured.LastLightTheme);
    }

    private sealed class FixedImageSizeReader : IImageSizeReader
    {
        private readonly ImageDimensions _dimensions;

        public FixedImageSizeReader(int widthPx, int heightPx)
        {
            _dimensions = new ImageDimensions(widthPx, heightPx);
        }

        public ImageDimensions? TryReadSize(string fullPath) => _dimensions;
    }
}
