using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.StartPage;
using EscMark.Workbench.Abstractions.Views.Workspace;
using Xunit;

namespace EscMark.Tests.Scenarios;

/// <summary>
/// Tier 1 functional scenarios covering multi-tab management, Start Page, Find and Replace,
/// workspace search, outline navigation, interactive Markdown elements, smart editing helpers,
/// real DPI scaling, and external host events.
/// </summary>
[Trait("Category", "Functional")]
public sealed class WorkbenchFeaturesTests
{
    [Fact]
    public void NullTargetPath_OpensStartPageWithoutWorkspaceScan_AndNewUntitledCreatesTab()
    {
        using var session = new WorkbenchTestSession(targetPath: null, viewMode: ViewMode.Preview, showFileTree: false);

        Assert.False(session.Workbench.Workspace.HasWorkspace);
        Assert.False(session.Workbench.Document.HasOpenDocument);
        Assert.False(session.Workbench.Appearance.ShowFileTree);
        Assert.Equal(3, session.Workbench.Workspace.StartPage.Actions.Count);

        StartPageButton newDocButton = Assert.Single(
            session.Workbench.Workspace.StartPage.Actions,
            a => a.Action == StartPageAction.NewUntitled);

        session.Click(newDocButton.Bounds.X + (newDocButton.Bounds.Width / 2), newDocButton.Bounds.Y + (newDocButton.Bounds.Height / 2));

        Assert.True(session.Workbench.Document.HasOpenDocument);
        Assert.True(session.Workbench.Document.IsUntitled);
        Assert.Single(session.Workbench.Document.Tabs);
        Assert.Equal(0, session.Workbench.Document.ActiveTabIndex);
        Assert.NotNull(session.Workbench.Editor.Buffer);
    }

    [Fact]
    public void OpeningFileInHomeDirectory_DoesNotCrashOrHangScanningHome()
    {
        string homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(homeDir) || !Directory.Exists(homeDir))
        {
            return;
        }

        string tempFile = Path.Combine(homeDir, $".escmark-test-{Guid.NewGuid():N}.md");
        File.WriteAllText(tempFile, "# Home Safety Test\n\nScoped safely.\n");
        try
        {
            using var session = new WorkbenchTestSession(tempFile, viewMode: ViewMode.Preview, showFileTree: true);

            Assert.True(session.Workbench.Document.HasOpenDocument);
            Assert.False(session.Workbench.Workspace.HasWorkspace);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    [Fact]
    public void MultiTabWorkflow_PreservesScroll_AndGuardsDirtyTabClose()
    {
        using var fixture = new TempWorkspaceFixture();
        string fileA = fixture.WriteFile("alpha.md", string.Join('\n', Enumerable.Range(1, 80).Select(i => $"# Alpha Heading {i}\n\nParagraph {i}.")));
        string fileB = fixture.WriteFile("beta.md", "# Beta\n\nOriginal beta text.\n");

        using var session = new WorkbenchTestSession(fileA, viewMode: ViewMode.SplitHorizontal, showFileTree: true);
        Assert.Single(session.Workbench.Document.Tabs);

        // Scroll file A down before opening file B.
        session.Workbench.Dispatch(new InputEvent.MouseWheel
        {
            X = session.Workbench.Layout.PreviewRect.X + 40,
            Y = session.Workbench.Layout.PreviewRect.Y + 100,
            DeltaLines = -6f,
        });
        int alphaScroll = session.Workbench.Preview.ScrollOffsetPx;
        Assert.True(alphaScroll > 0);

        // Open file B in a second tab.
        session.Workbench.Dispatch(new InputEvent.ExternalFileOpened { FilePath = fileB });
        Assert.Equal(2, session.Workbench.Document.Tabs.Count);
        Assert.Equal(1, session.Workbench.Document.ActiveTabIndex);
        Assert.Equal("beta.md", session.Workbench.Document.Tabs[1].Title);

        // Switch back to tab 0 and confirm scroll was preserved.
        session.Workbench.Execute(new DocumentCommand.SelectTab { TabIndex = 0 });
        Assert.Equal(0, session.Workbench.Document.ActiveTabIndex);
        Assert.Equal(alphaScroll, session.Workbench.Preview.ScrollOffsetPx);

        // Switch to tab 1, edit it, and try closing tab.
        session.Workbench.Execute(new DocumentCommand.SelectTab { TabIndex = 1 });
        session.Click(session.Workbench.Layout.EditorRect.X + 30, session.Workbench.Layout.EditorRect.Y + 60);
        session.TypeText("UPDATED ");
        Assert.True(session.Workbench.Document.IsDirty);

        session.Workbench.Execute(new DocumentCommand.CloseTab());
        var unsaved = Assert.IsType<ActiveOverlay.UnsavedChanges>(session.Workbench.Dialogs.Overlay);
        Assert.IsType<PendingUnsavedAction.CloseTab>(unsaved.PendingAction);

        // Confirm Save & Close via Enter key.
        session.PressKey(KeyCode.Enter);
        Assert.IsType<ActiveOverlay.None>(session.Workbench.Dialogs.Overlay);
        Assert.Single(session.Workbench.Document.Tabs);
        Assert.Equal(0, session.Workbench.Document.ActiveTabIndex);
        Assert.Contains("UPDATED", File.ReadAllText(fileB), StringComparison.Ordinal);
    }

    [Fact]
    public void FindAndReplace_SupportsRegex_InvalidRegexGuard_AndUndo()
    {
        using var fixture = new TempWorkspaceFixture();
        string file = fixture.WriteFile("replace.md", "foo-123 and foo-456 and bar-789\n");

        using var session = new WorkbenchTestSession(file, viewMode: ViewMode.SplitHorizontal, showFileTree: false);

        // Open Find & Replace (Ctrl+H).
        session.PressKey(KeyCode.H, KeyModifiers.Control);
        Assert.True(session.Workbench.FindBar.IsOpen);
        Assert.True(session.Workbench.FindBar.IsReplaceOpen);
        Assert.True(session.Workbench.FindBar.IsInputFocused);

        // Invalid regex sets HasInvalidRegex without throwing.
        session.PressKey(KeyCode.R, KeyModifiers.Alt);
        Assert.True(session.Workbench.FindBar.UseRegex);
        session.TypeText("[unclosed");
        Assert.True(session.Workbench.FindBar.HasInvalidRegex);
        Assert.Empty(session.Workbench.FindBar.EditorMatches.Matches);

        // Clear invalid query and type valid regex.
        for (int i = 0; i < "[unclosed".Length; i++)
        {
            session.PressKey(KeyCode.Backspace);
        }

        session.TypeText(@"foo-(\d+)");
        Assert.False(session.Workbench.FindBar.HasInvalidRegex);
        Assert.Equal(2, session.Workbench.FindBar.EditorMatches.Matches.Count);

        // Tab to replace input, type capture group replacement, Replace All (Ctrl+Alt+Enter).
        session.PressKey(KeyCode.Tab);
        Assert.True(session.Workbench.FindBar.IsReplaceFocused);
        session.TypeText("baz-$1");
        session.PressKey(KeyCode.Enter, KeyModifiers.Control | KeyModifiers.Alt);

        string afterReplace = session.Workbench.Editor.Buffer?.Lines[0] ?? string.Empty;
        Assert.Equal("baz-123 and baz-456 and bar-789", afterReplace);

        // Undo restores original text.
        session.Workbench.Execute(new DocumentCommand.Undo());
        string afterUndo = session.Workbench.Editor.Buffer?.Lines[0] ?? string.Empty;
        Assert.Equal("foo-123 and foo-456 and bar-789", afterUndo);
    }

    [Fact]
    public void WorkspaceSearch_FindsMatchesAcrossFiles_AndJumpsToLine()
    {
        using var fixture = new TempWorkspaceFixture();
        fixture.WriteFile("one.md", "# One\n\nNothing here.\n");
        string target = fixture.WriteFile("sub/two.md", "# Two\n\nLine two\nLine three\nUniqueNeedleToken here\n");

        using var session = new WorkbenchTestSession(fixture.RootPath, viewMode: ViewMode.SplitHorizontal, showFileTree: true);

        session.PressKey(KeyCode.F, KeyModifiers.Control | KeyModifiers.Shift);
        var overlay = Assert.IsType<ActiveOverlay.WorkspaceSearch>(session.Workbench.Dialogs.Overlay);
        Assert.Empty(overlay.Matches);

        session.TypeText("UniqueNeedleToken");
        overlay = Assert.IsType<ActiveOverlay.WorkspaceSearch>(session.Workbench.Dialogs.Overlay);
        WorkspaceSearchMatch match = Assert.Single(overlay.Matches);
        Assert.Equal(target, match.FileId.FullPath);
        Assert.Equal(5, match.LineNumber);

        session.PressKey(KeyCode.Enter);
        Assert.IsType<ActiveOverlay.None>(session.Workbench.Dialogs.Overlay);
        Assert.Equal(target, session.Workbench.Document.ActiveFile?.FullPath);
        Assert.Equal(4, session.Workbench.Editor.Cursor.Line);
    }

    [Fact]
    public void DocumentOutline_ListsHeadings_TracksScroll_AndJumpsOnClick()
    {
        using var fixture = new TempWorkspaceFixture();
        string filler = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"Filler paragraph {i}.\n"));
        string file = fixture.WriteFile("outline.md", $"# First Heading\n\n{filler}\n## Second Heading\n\n{filler}\n### Third Heading\n\nEnd.\n");

        using var session = new WorkbenchTestSession(file, viewMode: ViewMode.Preview, showFileTree: true, heightPx: 600);
        Assert.True(session.Workbench.Document.Layout.Headings.Count >= 3);

        // Switch to Outline tab by clicking OutlineTabBounds.
        PaneRect outlineTab = session.Workbench.Workspace.OutlineTabBounds;
        session.Click(outlineTab.X + (outlineTab.Width / 2), outlineTab.Y + (outlineTab.Height / 2));
        Assert.Equal(SidebarTab.Outline, session.Workbench.Workspace.ActiveSidebarTab);
        Assert.Equal(0, session.Workbench.Workspace.ActiveOutlineHeadingIndex);

        // Click the second heading row in the outline panel.
        PaneRect treeRect = session.Workbench.Layout.FileTreeRect;
        int clickX = treeRect.X + 20;
        int clickY = treeRect.Y + session.Workbench.Layout.PaneHeaderHeightPx + 4 + session.Workbench.Layout.CellHeightPx + 4;
        session.Click(clickX, clickY);

        Assert.True(session.Workbench.Preview.ScrollOffsetPx > 0);
        Assert.True(session.Workbench.Workspace.ActiveOutlineHeadingIndex >= 1);
    }

    [Fact]
    public void InteractiveDetailsToggle_HidesAndShowsBodyLines()
    {
        using var fixture = new TempWorkspaceFixture();
        string file = fixture.WriteFile("details.md", "# Doc\n\n<details>\n<summary>Click me</summary>\n\nHidden secret line\n\n</details>\n");

        using var session = new WorkbenchTestSession(file, viewMode: ViewMode.Preview, showFileTree: false);
        Assert.Single(session.Workbench.Document.Layout.DetailsSections);
        var section = session.Workbench.Document.Layout.DetailsSections[0];
        Assert.False(session.Workbench.Preview.IsDetailsExpanded(section.Id));

        int bodyLine = section.BodyStartLineIndex;
        Assert.True(session.Workbench.Preview.IsLineHiddenByCollapsedDetails(bodyLine));

        (int x, int y) = session.GetPreviewPixelPoint(section.SummaryLineIndex, 2);
        session.Click(x, y);

        Assert.True(session.Workbench.Preview.IsDetailsExpanded(section.Id));
        Assert.False(session.Workbench.Preview.IsLineHiddenByCollapsedDetails(bodyLine));
    }

    [Fact]
    public void CollapsedDetails_HidesNestedCodeBlockBoundsAndPreservesOpenDetails()
    {
        using var fixture = new TempWorkspaceFixture();
        string file = fixture.WriteFile(
            "mixed-details.md",
            """
            <details open>
            <summary>Open code</summary>

            ```csharp
            int a = 1;
            ```

            </details>

            <details>
            <summary>Closed code</summary>

            ```csharp
            int b = 2;
            ```

            </details>
            """);

        using var session = new WorkbenchTestSession(file, viewMode: ViewMode.Preview, showFileTree: false);
        Assert.Equal(2, session.Workbench.Document.Layout.DetailsSections.Count);
        Assert.Equal(2, session.Workbench.Document.Layout.CodeBlocks.Count);

        var openSection = session.Workbench.Document.Layout.DetailsSections[0];
        var closedSection = session.Workbench.Document.Layout.DetailsSections[1];
        Assert.True(session.Workbench.Preview.IsDetailsExpanded(openSection.Id));
        Assert.False(session.Workbench.Preview.IsDetailsExpanded(closedSection.Id));

        Assert.NotNull(session.Workbench.Preview.ComputeCodeBlockBounds(session.Workbench.Document.Layout.CodeBlocks[0]));
        Assert.Null(session.Workbench.Preview.ComputeCodeBlockBounds(session.Workbench.Document.Layout.CodeBlocks[1]));
    }

    [Fact]
    public void ClickableTaskCheckbox_TogglesMarkdownSourceBuffer()
    {
        using var fixture = new TempWorkspaceFixture();
        string file = fixture.WriteFile("tasks.md", "# Tasks\n\n- [ ] Buy milk\n- [x] Walk dog\n");

        using var session = new WorkbenchTestSession(file, viewMode: ViewMode.SplitHorizontal, showFileTree: false);
        Assert.True(session.Workbench.Document.Layout.TaskCheckboxes.Count >= 1);
        var first = session.Workbench.Document.Layout.TaskCheckboxes[0];
        Assert.False(first.IsChecked);

        (int x, int y) = session.GetPreviewPixelPoint(first.VisualLineIndex, first.StartColumn);
        session.Click(x + 2, y);

        string updatedLine = session.Workbench.Editor.Buffer?.Lines[first.SourceLine - 1] ?? string.Empty;
        Assert.StartsWith("- [x]", updatedLine, StringComparison.Ordinal);
        Assert.True(session.Workbench.Document.IsDirty);
    }

    [Fact]
    public void SmartMarkdownEditing_ListContinuation_TableTab_AndFormatting()
    {
        using var session = new WorkbenchTestSession(targetPath: null, viewMode: ViewMode.Preview, showFileTree: false);
        session.Workbench.Execute(new DocumentCommand.NewUntitled());

        // Unordered list continuation + empty marker stripping.
        session.TypeText("- alpha");
        session.PressKey(KeyCode.Enter);
        Assert.Equal("- ", session.Workbench.Editor.Buffer?.Lines[1]);

        session.PressKey(KeyCode.Enter);
        Assert.Equal(string.Empty, session.Workbench.Editor.Buffer?.Lines[1]);

        // Ordered list auto-increment.
        session.TypeText("1. first");
        session.PressKey(KeyCode.Enter);
        Assert.Equal("2. ", session.Workbench.Editor.Buffer?.Lines[2]);

        // Table cell Tab navigation and new-row creation.
        session.Workbench.Execute(new DocumentCommand.NewUntitled());
        session.TypeText("| A | B |");
        session.PressKey(KeyCode.Enter);
        session.TypeText("| - | - |");
        session.PressKey(KeyCode.Enter);
        session.TypeText("| 1 | 2 |");
        session.PressKey(KeyCode.Home);
        session.PressKey(KeyCode.Right);
        session.PressKey(KeyCode.Right);
        session.PressKey(KeyCode.Tab);
        Assert.Equal(6, session.Workbench.Editor.Cursor.Column);

        session.PressKey(KeyCode.Tab);
        Assert.Equal(4, session.Workbench.Editor.Buffer?.LineCount);

        // Bold & Italic formatting.
        session.Workbench.Execute(new DocumentCommand.NewUntitled());
        session.TypeText("hello");
        session.PressKey(KeyCode.A, KeyModifiers.Control);
        session.Workbench.Execute(new DocumentCommand.FormatBold());
        Assert.Equal("**hello**", session.Workbench.Editor.Buffer?.Lines[0]);

        session.Workbench.Execute(new DocumentCommand.FormatItalic());
        Assert.Equal("***hello***", session.Workbench.Editor.Buffer?.Lines[0]);
    }

    [Fact]
    public void RealDpiScale_BadgeRendersAtExactLogicalHeight()
    {
        using var fixture = new TempWorkspaceFixture();
        byte[] png = CreateMinimalPng(80, 20);
        File.WriteAllBytes(Path.Combine(fixture.RootPath, "badge.png"), png);
        string file = fixture.WriteFile("readme.md", "Badge: ![badge](badge.png) inline\n");

        var markdownFactory = EscMark.Markdown.MarkdownDocumentFactory.CreateDefault(EscMark.Html.HtmlParserFactory.CreateDefault());
        var wbFactory = EscMark.Workbench.WorkbenchFactory.CreateDefault(
            markdownFactory,
            imageSizeReader: new FixedSizeImageReader(80, 20));
        using var wb = wbFactory.Open(file, EscMark.Workbench.Abstractions.Settings.WorkbenchSettings.Default.With(viewMode: ViewMode.Preview, showFileTree: false), "rider-dark");

        wb.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = 1280,
            HeightPx = 800,
            CellWidthPx = 9,
            CellHeightPx = 20,
            GutterCellWidthPx = 7,
            Heading1CellWidthPx = 14,
            Heading2CellWidthPx = 12,
            Heading3CellWidthPx = 10,
            DpiScale = 1.0f,
        });

        Assert.Single(wb.Document.Layout.InlineImages);
        var inlineAt1x = wb.Preview.ComputeInlineImageBounds(wb.Document.Layout.InlineImages[0]);
        Assert.NotNull(inlineAt1x);
        Assert.Equal(20, inlineAt1x.Rect.Height);

        wb.Dispatch(new InputEvent.ViewportResized
        {
            WidthPx = 1280,
            HeightPx = 800,
            CellWidthPx = 9,
            CellHeightPx = 20,
            GutterCellWidthPx = 7,
            Heading1CellWidthPx = 14,
            Heading2CellWidthPx = 12,
            Heading3CellWidthPx = 10,
            DpiScale = 2.0f,
        });

        var inlineAt2x = wb.Preview.ComputeInlineImageBounds(wb.Document.Layout.InlineImages[0]);
        Assert.NotNull(inlineAt2x);
        Assert.Equal(40, inlineAt2x.Rect.Height);
    }

    private sealed class FixedSizeImageReader : EscMark.Workbench.Abstractions.Platform.IImageSizeReader
    {
        private readonly int _width;
        private readonly int _height;

        public FixedSizeImageReader(int width, int height)
        {
            _width = width;
            _height = height;
        }

        public EscMark.Workbench.Abstractions.Platform.ImageDimensions? TryReadSize(string path)
            => new(_width, _height);
    }

    [Fact]
    public void ExternalEvents_Drop_Open_ImagePaste_AndSystemThemeFollow()
    {
        using var fixture = new TempWorkspaceFixture();
        string doc = fixture.WriteFile("notes.md", "# Notes\n");

        using var session = new WorkbenchTestSession(targetPath: null, viewMode: ViewMode.Preview, showFileTree: false);

        // FilesDropped opens workspace folder and file.
        session.Workbench.Dispatch(new InputEvent.FilesDropped { Paths = [fixture.RootPath, doc] });
        Assert.True(session.Workbench.Workspace.HasWorkspace);
        Assert.Equal(doc, session.Workbench.Document.ActiveFile?.FullPath);

        // ImagePasted writes PNG into assets/ and inserts Markdown link.
        session.Workbench.Execute(new ViewCommand.SetViewMode { Mode = ViewMode.SplitHorizontal });
        byte[] png = CreateMinimalPng(4, 4);
        session.Workbench.Dispatch(new InputEvent.ImagePasted { PngBytes = png });
        string bufferText = session.Workbench.Editor.Buffer?.Lines[0] ?? string.Empty;
        Assert.Contains("![pasted image](assets/pasted-", bufferText, StringComparison.Ordinal);
        string assetsDir = Path.Combine(fixture.RootPath, "assets");
        Assert.True(Directory.Exists(assetsDir));
        Assert.NotEmpty(Directory.GetFiles(assetsDir, "pasted-*.png"));

        // SystemThemeChanged switches light/dark only when FollowSystemTheme is enabled.
        bool initialIsLight = session.Workbench.Appearance.IsLightTheme;
        session.Workbench.Dispatch(new InputEvent.SystemThemeChanged { IsDark = initialIsLight });
        Assert.Equal(initialIsLight, session.Workbench.Appearance.IsLightTheme);

        session.Workbench.Execute(new ViewCommand.ToggleFollowSystemTheme());
        Assert.True(session.Workbench.Appearance.FollowSystemTheme);
        session.Workbench.Dispatch(new InputEvent.SystemThemeChanged { IsDark = initialIsLight });
        Assert.NotEqual(initialIsLight, session.Workbench.Appearance.IsLightTheme);
    }

    private static byte[] CreateMinimalPng(int width, int height)
    {
        // Minimal PNG signature + IHDR chunk sufficient for header-only image dimension readers.
        byte[] bytes = new byte[33];
        ReadOnlySpan<byte> sig = [137, 80, 78, 71, 13, 10, 26, 10];
        sig.CopyTo(bytes);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8, 4), 13);
        bytes[12] = (byte)'I';
        bytes[13] = (byte)'H';
        bytes[14] = (byte)'D';
        bytes[15] = (byte)'R';
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16, 4), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20, 4), height);
        bytes[24] = 8; // bit depth
        bytes[25] = 6; // RGBA
        return bytes;
    }
}
