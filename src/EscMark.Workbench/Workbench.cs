using System.Text.RegularExpressions;
using EscMark.Markdown.Abstractions;
using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Layout.Regions;
using EscMark.Markdown.Abstractions.Parsing;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Platform;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Theming;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Abstractions.Views.Preview;
using EscMark.Workbench.Abstractions.Views.StartPage;
using EscMark.Workbench.Abstractions.Views.Workspace;
using EscMark.Workbench.Commands;
using EscMark.Workbench.Components.Chrome;
using EscMark.Workbench.Components.Dialogs;
using EscMark.Workbench.Components.Finding;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Documents.Tabs;
using EscMark.Workbench.Documents.Wrapping;
using EscMark.Workbench.Input;
using EscMark.Workbench.Input.Keyboard;
using EscMark.Workbench.Input.Keyboard.Editing;
using EscMark.Workbench.Input.Pointer;
using EscMark.Workbench.Layout;
using EscMark.Workbench.Navigation;
using EscMark.Workbench.Panes;
using EscMark.Workbench.Panes.Editor;
using EscMark.Workbench.Panes.Preview;
using EscMark.Workbench.Settings;
using EscMark.Workbench.Theming;
using EscMark.Workbench.Workspace;
using EscMark.Workbench.Workspace.Search;
using EscMark.Workbench.Workspace.Tree;

namespace EscMark.Workbench;

/// <summary>
/// Aggregate root for an open EscMark workbench session, composing the 9 domain aggregates,
/// command dispatcher, input routers, scroll synchronizer, and host effect queue.
/// </summary>
internal sealed class Workbench : IWorkbench
{
    private static readonly TimeSpan RegexReplaceTimeout = TimeSpan.FromMilliseconds(200);

    private readonly IFileSystem _fileSystem;
    private readonly HostEffectQueue _effects = new();
    private readonly NavigationHistory _history = new();
    private readonly WorkbenchCommandDispatcher _commands;
    private readonly KeyboardRouter _keyboard;
    private readonly PointerRouter _pointer;
    private readonly WorkspaceSearcher _workspaceSearcher;
    private readonly MarkdownEditingHelper _editingHelper = new();
    private ViewMode _preferredDocumentViewMode;

    public Workbench(
        string? targetPath,
        WorkbenchSettings settings,
        string? initialThemeName,
        IMarkdownDocumentFactory markdownDocuments,
        IThemeResolver themeResolver,
        IFileSystem fileSystem,
        IDirectoryWatcherFactory watcherFactory,
        IDiagnosticSink diagnostics,
        TimeProvider timeProvider,
        IImageSizeReader imageSizeReader,
        IRemoteImageStore remoteImageStore,
        long maxFileSizeBytes = WorkbenchMetrics.DefaultMaxFileSizeBytes,
        bool deferInitialLayout = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(markdownDocuments);
        ArgumentNullException.ThrowIfNull(themeResolver);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(watcherFactory);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(imageSizeReader);
        ArgumentNullException.ThrowIfNull(remoteImageStore);

        _fileSystem = fileSystem;
        _workspaceSearcher = new WorkspaceSearcher(fileSystem);
        _preferredDocumentViewMode = settings.ViewMode;

        string? fullTargetPath = string.IsNullOrWhiteSpace(targetPath) ? null : Path.GetFullPath(targetPath);
        string? rootDir = ResolveInitialWorkspaceRoot(fullTargetPath, fileSystem);

        Layout = new WorkspaceLayout();
        Layout.SetTreeWidthRatio(settings.TreeWidthRatio);
        Layout.SetSplitRatio(settings.SplitRatio);

        var display = new DisplayPreferences(settings);
        var theme = new ThemePreference(themeResolver, initialThemeName, settings.LastDarkTheme, settings.LastLightTheme);
        Appearance = new WorkbenchAppearance(settings, display, theme);

        Document = new OpenDocument(markdownDocuments, new EditorWrapMap(), timeProvider);
        Editor = new EditorPane(Document, Layout, Appearance, new TableFormatAction(timeProvider), new EditorTableViewport());

        var codeBlocks = new CodeBlockViewport(timeProvider);
        var imageResolver = new PreviewImageResolver(fileSystem, imageSizeReader, remoteImageStore);
        Preview = new PreviewPane(Document, Layout, Appearance, new PreviewLineMetrics(), codeBlocks, new PreviewSelection(codeBlocks), imageResolver, rootDir ?? string.Empty);
        ScrollSync = new ScrollSynchronizer(Editor, Preview, Layout, Document);

        Chrome = new WorkbenchChrome(new ChromeLayoutComposer());
        Layout.BindTopBarControlHitTest(Chrome.HitTestTopBarControl);
        FindBar = new FindBar(new SearchIndex(), Layout, Chrome);
        Dialogs = new DialogOverlay(Layout);

        var fuzzy = new FuzzyPathMatcher(fileSystem, diagnostics);
        var tree = new WorkspaceTree(rootDir, fileSystem, fuzzy, diagnostics);
        var fileOps = new WorkspaceFileOperations(tree, fileSystem, diagnostics);
        var storage = new DocumentStorage(maxFileSizeBytes, fileSystem, diagnostics);
        Workspace = new Workspace.Workspace(tree, fileOps, fuzzy, storage, watcherFactory, Layout);
        Workspace.SyncRecentLists(Appearance.RecentFiles, Appearance.RecentFolders);

        _commands = new WorkbenchCommandDispatcher(this, new ExCommandInterpreter());
        _keyboard = new KeyboardRouter(this, timeProvider, _editingHelper);
        _pointer = new PointerRouter(this);

        InitializeTarget(fullTargetPath, rootDir, settings, fileSystem, deferInitialLayout);
    }

    public Workspace.Workspace Workspace { get; }
    public OpenDocument Document { get; }
    public EditorPane Editor { get; }
    public PreviewPane Preview { get; }
    public FindBar FindBar { get; }
    public DialogOverlay Dialogs { get; }
    public WorkbenchChrome Chrome { get; }
    public WorkbenchAppearance Appearance { get; }
    public WorkspaceLayout Layout { get; }
    public ScrollSynchronizer ScrollSync { get; }

    IWorkspaceView IWorkbench.Workspace => Workspace;
    IOpenDocumentView IWorkbench.Document => Document;
    IEditorPaneView IWorkbench.Editor => Editor;
    IPreviewPaneView IWorkbench.Preview => Preview;
    IFindBarView IWorkbench.FindBar => FindBar;
    IDialogView IWorkbench.Dialogs => Dialogs;
    IChromeView IWorkbench.Chrome => Chrome;
    IAppearanceView IWorkbench.Appearance => Appearance;
    IWorkspaceLayoutView IWorkbench.Layout => Layout;

    public string PlatformBackendName { get; set; } = "Linux";
    public bool IsRepaintRequired { get; set; } = true;
    public bool HasPendingTimer => Document.HasPendingEdit || Preview.HasPendingTimer || Editor.HasPendingTimer;
    public bool IsEditing => Appearance.ViewMode != ViewMode.Preview;
    public bool ShowTopBar => !Appearance.UseNativeWindowFrame || Appearance.ShowMenuBar;
    public int SourceLineCount => Document.Buffer?.LineCount ?? 1;

    public void Dispatch(InputEvent input)
    {
        ArgumentNullException.ThrowIfNull(input);
        switch (input)
        {
            case InputEvent.ViewportResized resized: HandleViewportResized(resized); break;
            case InputEvent.KeyPressed key: _keyboard.HandleKey(key); break;
            case InputEvent.TextEntered text: _keyboard.HandleText(text.Text); break;
            case InputEvent.PasteText paste: _keyboard.HandlePaste(paste.Text); break;
            case InputEvent.PointerDown down: _pointer.HandlePointerDown(down); break;
            case InputEvent.SecondaryPointerDown rightDown: _pointer.HandleSecondaryPointerDown(rightDown); break;
            case InputEvent.MiddlePointerDown middleDown: _pointer.HandleMiddlePointerDown(middleDown); break;
            case InputEvent.PointerMoved moved: _pointer.HandlePointerMoved(moved); break;
            case InputEvent.PointerUp up: _pointer.HandlePointerUp(up); break;
            case InputEvent.MouseWheel wheel: _pointer.HandleWheel(wheel); break;
            case InputEvent.RemoteImagesUpdated: OnRemoteImagesUpdated(); break;
            case InputEvent.FilesDropped dropped: HandleFilesDropped(dropped.Paths); break;
            case InputEvent.ExternalFileOpened opened: OpenExternalFile(opened.FilePath); break;
            case InputEvent.ExternalFolderOpened folder: OpenWorkspaceFolder(folder.FolderPath); break;
            case InputEvent.ExternalSavePathChosen saved: HandleExternalSavePathChosen(saved); break;
            case InputEvent.ImagePasted image: HandleImagePasted(image.PngBytes); break;
            case InputEvent.SystemThemeChanged themeChanged: HandleSystemThemeChanged(themeChanged.IsDark); break;
        }
    }

    public void OnRemoteImagesUpdated()
    {
        Preview.RefreshRemoteImages(resetFailures: false);
        IsRepaintRequired = true;
    }

    public void OnRemoteImagesSettingChanged(bool enabled)
    {
        Preview.RefreshRemoteImages(resetFailures: enabled);
        RefreshChrome();
        SetStatus(enabled ? "Remote images: On" : "Remote images: Off");
    }

    public void Tick()
    {
        bool changed = false;
        if (Workspace.ConsumeExternalChange())
        {
            Workspace.Refresh();
            if (Document.ActiveFile is not null && !Document.IsDirty)
            {
                ReloadActiveDocument();
            }

            changed = true;
        }

        if (Document.TryTickPendingRecompile(GetPreviewWrapColumns(), Appearance.UseScaledHeadings))
        {
            OnPreviewLayoutChanged();
            changed = true;
        }

        changed |= Preview.Tick();
        changed |= Editor.Tick();
        if (changed)
        {
            IsRepaintRequired = true;
        }
    }

    public void Execute(WorkbenchCommand command) => _commands.Execute(command);
    public void ExecuteExCommand(string commandLine) => _commands.ExecuteExCommand(commandLine);
    public IReadOnlyList<HostEffect> DrainEffects() => _effects.DrainEffects();
    public void EmitEffect(HostEffect effect) => _effects.Emit(effect);
    public void EmitPersistSettings() => _effects.Emit(new HostEffect.PersistSettings());
    public void Dispose() => Workspace.Dispose();

    public void RequestQuit(bool force)
    {
        if (!force && Document.IsDirty)
        {
            Dialogs.Open(new ActiveOverlay.UnsavedChanges
            {
                DocumentName = GetActiveDocumentDisplayName(),
                PendingAction = new PendingUnsavedAction.Quit(),
                FocusedChoice = UnsavedChangesChoice.Save,
            });
            IsRepaintRequired = true;
            return;
        }

        _effects.Emit(new HostEffect.Quit());
    }

    public void SetStatus(string message) { Chrome.SetStatusMessage(message); IsRepaintRequired = true; }
    public void SetMode(SessionMode mode) { Chrome.SetMode(mode); IsRepaintRequired = true; }
    public void SetFocus(PaneFocus focus) { Chrome.SetFocus(focus); IsRepaintRequired = true; }
    public void CloseMenusAndPopups() { Chrome.CloseMenus(); IsRepaintRequired = true; }

    public void UpdateHover(HoverState hover, PointerCursor cursor)
    {
        bool changed = Chrome.SetHover(hover) || Chrome.CursorShape != cursor;
        Chrome.SetCursorShape(cursor);
        if (changed)
        {
            IsRepaintRequired = true;
        }
    }

    public void EmitWindowTitle()
    {
        string dirty = Document.IsDirty ? "* " : string.Empty;
        string name = Document.HasOpenDocument
            ? (Document.DisplayFilePath.Length > 0 ? Path.GetFileName(Document.DisplayFilePath) : "Untitled.md")
            : "Start";
        _effects.Emit(new HostEffect.SetWindowTitle { Title = $"{dirty}{name} - EscMark" });
    }

    public void SetViewMode(ViewMode mode, bool insertMode)
    {
        Appearance.SetViewMode(mode);
        if (Document.HasOpenDocument)
        {
            _preferredDocumentViewMode = mode;
        }

        Chrome.SetFocus(mode == ViewMode.Preview ? PaneFocus.Preview : PaneFocus.Editor);
        Chrome.SetMode(mode == ViewMode.Preview ? SessionMode.Browse : insertMode ? SessionMode.EditInsert : SessionMode.EditNormal);
        RewrapAndRebuildLayout();
        EmitPersistSettings();
        IsRepaintRequired = true;
    }

    public void EnterEditor(bool insertMode)
    {
        if (!Document.HasOpenDocument)
        {
            return;
        }

        if (Appearance.ViewMode == ViewMode.Preview)
        {
            SetViewMode(_preferredDocumentViewMode == ViewMode.Preview ? ViewMode.SplitHorizontal : _preferredDocumentViewMode, insertMode);
            return;
        }

        Chrome.SetFocus(PaneFocus.Editor);
        Chrome.SetMode(insertMode ? SessionMode.EditInsert : SessionMode.EditNormal);
        IsRepaintRequired = true;
    }

    public void CycleFocus()
    {
        List<PaneFocus> visible = [];
        if (Appearance.ShowFileTree) visible.Add(PaneFocus.FileTree);
        if (Layout.EditorRect.IsVisible) visible.Add(PaneFocus.Editor);
        if (Layout.PreviewRect.IsVisible) visible.Add(PaneFocus.Preview);
        if (visible.Count == 0) return;
        SetFocus(visible[(visible.IndexOf(Chrome.Focus) + 1) % visible.Count]);
    }

    public void ResetSplitRatio()
    {
        Layout.ResetSplitRatio();
        RewrapAndRebuildLayout();
        EmitPersistSettings();
        SetStatus("Split ratio reset");
    }

    public void OnEditorMutated(bool ensureCursorVisible = true)
    {
        Document.NotifyBufferEdited();
        Editor.EnsureWrapUpdated();
        if (ensureCursorVisible)
        {
            Editor.EnsureCursorVisible();
        }
        else
        {
            Editor.ScrollPx = Math.Clamp(Editor.ScrollPx, 0f, Editor.GetMaxScrollPx());
        }

        if (Appearance.SyncScroll)
        {
            ScrollSync.SyncPreviewToEditor();
        }

        SyncOutlineActiveHeading();
        EmitWindowTitle();
        RefreshChrome();
        IsRepaintRequired = true;
    }

    public string? GetInitialDialogDirectory()
    {
        if (Document.ActiveFile is { } active && Path.GetDirectoryName(active.FullPath) is { Length: > 0 } dir)
        {
            return dir;
        }

        return Workspace.HasWorkspace ? Workspace.RootDirectory : null;
    }

    public void OpenWorkspaceFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        string fullPath = Path.GetFullPath(folderPath);
        if (!_fileSystem.DirectoryExists(fullPath))
        {
            SetStatus($"Folder not found: {folderPath}");
            return;
        }

        Workspace.OpenWorkspace(fullPath);
        Appearance.RecordRecentFolder(fullPath);
        Workspace.SyncRecentLists(Appearance.RecentFiles, Appearance.RecentFolders);
        Appearance.Display.ShowFileTree = true;
        Workspace.SetSidebarTab(SidebarTab.Files);
        Chrome.SetFocus(Document.HasOpenDocument ? Chrome.Focus : PaneFocus.FileTree);
        SetStatus($"Opened folder {Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))}");
        RewrapAndRebuildLayout();
        EmitPersistSettings();
        IsRepaintRequired = true;
    }

    public void OpenExternalFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        string fullPath = Path.GetFullPath(filePath);
        if (!_fileSystem.FileExists(fullPath))
        {
            SetStatus($"File not found: {filePath}");
            return;
        }

        if (!Workspace.HasWorkspace)
        {
            string? parent = Path.GetDirectoryName(fullPath);
            if (IsSafeWorkspaceRoot(parent))
            {
                Workspace.OpenWorkspace(parent!);
                Appearance.RecordRecentFolder(parent!);
            }
        }

        OpenFileInternal(new FileEntryId(fullPath), revealInTree: Workspace.HasWorkspace, deferLayout: false, recordHistory: true);
        Appearance.RecordRecentFile(fullPath);
        Workspace.SyncRecentLists(Appearance.RecentFiles, Appearance.RecentFolders);
        EmitPersistSettings();
    }

    public void NewUntitledDocument()
    {
        SaveCurrentTabViewState();
        Document.OpenNewUntitled();
        Preview.ResetScroll();
        Editor.ResetScroll();
        Editor.SyncedSelectionFromPreview = null;
        if (Appearance.ViewMode == ViewMode.Preview)
        {
            Appearance.SetViewMode(ViewMode.SplitHorizontal);
            _preferredDocumentViewMode = ViewMode.SplitHorizontal;
        }

        Chrome.SetFocus(PaneFocus.Editor);
        Chrome.SetMode(SessionMode.EditInsert);
        SetStatus($"Created {Document.DisplayFilePath}");
        EmitWindowTitle();
        RewrapAndRebuildLayout();
        IsRepaintRequired = true;
    }

    public void SelectTab(int index)
    {
        if (index < 0 || index >= Document.TabCount || index == Document.ActiveTabIndex)
        {
            return;
        }

        SaveCurrentTabViewState();
        if (!Document.SelectTab(index))
        {
            return;
        }

        RestoreActiveTabViewState();
        EmitWindowTitle();
        RewrapAndRebuildLayout();
        SyncOutlineActiveHeading();
        IsRepaintRequired = true;
    }

    public void CycleTab(int delta)
    {
        if (Document.TabCount <= 1)
        {
            return;
        }

        int next = ((Document.ActiveTabIndex + delta) % Document.TabCount + Document.TabCount) % Document.TabCount;
        SelectTab(next);
    }

    public void RequestCloseTab(int? tabIndex = null)
    {
        int index = tabIndex ?? Document.ActiveTabIndex;
        if (Document.GetTab(index) is not { } tab)
        {
            return;
        }

        if (tab.IsDirty)
        {
            if (index != Document.ActiveTabIndex)
            {
                SelectTab(index);
            }

            Dialogs.Open(new ActiveOverlay.UnsavedChanges
            {
                DocumentName = tab.DisplayFilePath.Length > 0 ? tab.DisplayFilePath : tab.UntitledName,
                PendingAction = new PendingUnsavedAction.CloseTab { TabIndex = index },
                FocusedChoice = UnsavedChangesChoice.Save,
            });
            IsRepaintRequired = true;
            return;
        }

        CloseTabCore(index);
    }

    private void CloseTabCore(int index)
    {
        bool closingActive = index == Document.ActiveTabIndex;
        if (!closingActive)
        {
            SaveCurrentTabViewState();
        }

        if (!Document.CloseTab(index))
        {
            return;
        }

        if (!Document.HasOpenDocument)
        {
            Preview.ResetScroll();
            Editor.ResetScroll();
            Editor.SyncedSelectionFromPreview = null;
            Appearance.SetViewMode(ViewMode.Preview);
            Chrome.SetFocus(PaneFocus.Preview);
            Chrome.SetMode(SessionMode.Browse);
            Workspace.UpdateActiveOutlineHeading(-1);
        }
        else if (closingActive)
        {
            RestoreActiveTabViewState();
        }

        EmitWindowTitle();
        RewrapAndRebuildLayout();
        IsRepaintRequired = true;
    }

    public void ActivateStartPageAction(StartPageAction action)
    {
        switch (action)
        {
            case StartPageAction.OpenFile:
                _effects.Emit(new HostEffect.RequestOpenFileDialog { InitialDirectory = GetInitialDialogDirectory() });
                break;

            case StartPageAction.OpenFolder:
                _effects.Emit(new HostEffect.RequestOpenFolderDialog { InitialDirectory = GetInitialDialogDirectory() });
                break;

            case StartPageAction.NewUntitled:
                NewUntitledDocument();
                break;
        }
    }

    public void OpenFile(FileEntryId fileId, bool revealInTree = false)
        => OpenFileInternal(fileId, revealInTree, deferLayout: false, recordHistory: true);

    private void OpenFileInternal(FileEntryId fileId, bool revealInTree, bool deferLayout, bool recordHistory = true)
    {
        int existingTab = Document.FindTabIndex(fileId);
        if (existingTab >= 0)
        {
            if (existingTab != Document.ActiveTabIndex)
            {
                if (recordHistory && CaptureCurrentLocation() is { } prevSwitch)
                {
                    _history.Record(prevSwitch);
                }

                SelectTab(existingTab);
            }

            if (revealInTree && Workspace.HasWorkspace)
            {
                Workspace.RevealFile(fileId);
            }

            return;
        }

        NavigationLocation? previousLocation = recordHistory ? CaptureCurrentLocation() : null;
        DocumentLoadResult result = Workspace.LoadDocument(fileId);
        if (result is not DocumentLoadResult.Loaded loaded)
        {
            ReportLoadFailure(result);
            return;
        }

        if (previousLocation is { } prev && prev.FileId != fileId)
        {
            _history.Record(prev);
        }

        SaveCurrentTabViewState();
        string displayPath = FormatDisplayPath(fileId);
        Document.OpenInTab(fileId, loaded.Content, displayPath);
        Preview.ResetScroll();
        Editor.ResetScroll();
        Editor.SyncedSelectionFromPreview = null;

        Appearance.RecordRecentFile(fileId.FullPath);
        Workspace.SyncRecentLists(Appearance.RecentFiles, Appearance.RecentFolders);

        if (revealInTree && Workspace.HasWorkspace)
        {
            Workspace.RevealFile(fileId);
        }

        Chrome.SetFocus(Appearance.ViewMode == ViewMode.Preview ? PaneFocus.Preview : PaneFocus.Editor);
        Chrome.SetMode(IsEditing ? SessionMode.EditNormal : SessionMode.Browse);
        SetStatus($"Opened {displayPath}");
        EmitWindowTitle();
        if (!deferLayout)
        {
            RewrapAndRebuildLayout();
        }
    }

    public void RequestOpenFile(FileEntryId fileId, bool revealInTree = false)
        => OpenFile(fileId, revealInTree);

    public bool SaveActiveDocument()
    {
        if (Document.Buffer is not { } buffer)
        {
            return false;
        }

        if (Document.ActiveFile is not { } fileId)
        {
            SaveAsActiveDocument();
            return false;
        }

        if (Workspace.SaveDocument(fileId, buffer.GetText()) is DocumentSaveResult.Failed failure)
        {
            SetStatus(failure.ErrorMessage);
            return false;
        }

        Document.MarkSaved();
        SetStatus($"Saved {Document.DisplayFilePath}");
        EmitWindowTitle();
        RefreshChrome();
        return true;
    }

    public void SaveAsActiveDocument()
    {
        if (!Document.HasOpenDocument)
        {
            return;
        }

        string suggested = Document.ActiveFile is { } fileId
            ? fileId.FileName
            : (string.IsNullOrWhiteSpace(Document.DisplayFilePath) ? "Untitled.md" : Path.GetFileName(Document.DisplayFilePath));

        _effects.Emit(new HostEffect.RequestSaveFileDialog
        {
            InitialDirectory = GetInitialDialogDirectory(),
            SuggestedFileName = suggested,
            ExportFormat = null,
        });
    }

    public void RequestExport(ExportFormat format)
    {
        if (!Document.HasOpenDocument)
        {
            SetStatus("Open a document before exporting");
            return;
        }

        string baseName = Document.ActiveFile is { } fileId
            ? Path.GetFileNameWithoutExtension(fileId.FileName)
            : Path.GetFileNameWithoutExtension(Document.DisplayFilePath);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "document";
        }

        string ext = format == ExportFormat.Pdf ? ".pdf" : ".html";
        _effects.Emit(new HostEffect.RequestSaveFileDialog
        {
            InitialDirectory = GetInitialDialogDirectory(),
            SuggestedFileName = $"{baseName}{ext}",
            ExportFormat = format,
        });
    }

    public void ReloadActiveDocument()
    {
        if (Document.ActiveFile is not { } fileId)
        {
            return;
        }

        DocumentLoadResult result = Workspace.LoadDocument(fileId);
        if (result is DocumentLoadResult.Loaded loaded)
        {
            Document.Reload(loaded.Content, GetPreviewWrapColumns(), Appearance.UseScaledHeadings);
            OnPreviewLayoutChanged();
            SetStatus($"Reloaded {Document.DisplayFilePath}");
            EmitWindowTitle();
        }
        else
        {
            ReportLoadFailure(result);
        }
    }

    public void HandleViewportResized(InputEvent.ViewportResized resized)
    {
        Layout.Update(
            new LayoutViewportMetrics
            {
                WidthPx = resized.WidthPx,
                HeightPx = resized.HeightPx,
                DpiScale = resized.DpiScale,
                CellWidthPx = resized.CellWidthPx,
                CellHeightPx = resized.CellHeightPx,
                GutterCellWidthPx = resized.GutterCellWidthPx,
                Heading1CellWidthPx = resized.Heading1CellWidthPx,
                Heading2CellWidthPx = resized.Heading2CellWidthPx,
                Heading3CellWidthPx = resized.Heading3CellWidthPx,
            },
            CreateLayoutOptions());
        RewrapAndRebuildLayout();
        IsRepaintRequired = true;
    }

    public int GetPreviewWrapColumns()
    {
        int contentWidth = Layout.GetPreviewContentBounds(Appearance.PreviewWidthPercent, Appearance.ViewMode).ContentWidth;
        int textOffset = Layout.GetTextStartOffsetPx(SourceLineCount, Appearance.ShowLineNumbers);
        int innerWidth = Math.Max(Layout.CellWidthPx * 16, contentWidth - textOffset - Layout.PanePaddingX - Layout.ScrollbarRightInsetPx);
        return Math.Max(16, innerWidth / Math.Max(1, Layout.CellWidthPx));
    }

    public void OnPreviewLayoutChanged()
    {
        Preview.RebuildMetrics();
        if (Layout.EditorRect.IsVisible || Appearance.ViewMode != ViewMode.Preview)
        {
            Editor.EnsureWrapUpdated();
        }

        SyncPreviewSelectionToEditor();
        ClampAllScrolls();
        SyncOutlineActiveHeading();
        if (FindBar.IsOpen || FindBar.IsActive)
        {
            FindBar.Recompute(Document.Layout, Document.Buffer);
        }
    }

    public void SyncOutlineActiveHeading()
    {
        IReadOnlyList<DocumentHeading> headings = Document.Layout.Headings;
        if (!Document.HasOpenDocument || headings.Count == 0)
        {
            Workspace.UpdateActiveOutlineHeading(-1);
            return;
        }

        int topLine = Preview.Metrics.FindLineAtY((int)MathF.Max(0f, Preview.ScrollPx));
        int activeIdx = 0;
        for (int i = 0; i < headings.Count; i++)
        {
            if (headings[i].VisualLineIndex <= topLine)
            {
                activeIdx = i;
            }
            else
            {
                break;
            }
        }

        Workspace.UpdateActiveOutlineHeading(activeIdx);
    }

    public void JumpToOutlineHeading(int headingIndex)
    {
        IReadOnlyList<DocumentHeading> headings = Document.Layout.Headings;
        if (headingIndex < 0 || headingIndex >= headings.Count)
        {
            return;
        }

        if (CaptureCurrentLocation() is { } beforeJump)
        {
            _history.Record(beforeJump);
        }

        int lineIdx = headings[headingIndex].VisualLineIndex;
        Preview.ScrollPx = Math.Max(0f, Preview.Metrics.GetLineTopY(lineIdx));
        Preview.ClampScroll();
        Workspace.UpdateActiveOutlineHeading(headingIndex);
        if (Appearance.SyncScroll)
        {
            ScrollSync.SyncEditorToPreview();
        }

        IsRepaintRequired = true;
    }

    public void ToggleDetailsSection(DetailsSectionId id)
    {
        Preview.ToggleDetails(id);
        IsRepaintRequired = true;
    }

    public void ToggleDiagramSource(DiagramId id)
    {
        Preview.ToggleDiagramSource(id);
        IsRepaintRequired = true;
    }

    public void ToggleTaskCheckbox(TaskCheckboxRegion checkbox)
    {
        ArgumentNullException.ThrowIfNull(checkbox);
        if (Document.Buffer is not { } buffer)
        {
            return;
        }

        int lineIdx = checkbox.SourceLine - 1;
        if (lineIdx < 0 || lineIdx >= buffer.LineCount)
        {
            return;
        }

        string line = buffer.Lines[lineIdx];
        int offset = checkbox.BracketContentOffset;
        if (offset < 0 || offset >= line.Length)
        {
            return;
        }

        char current = line[offset];
        string replacement = current is 'x' or 'X' ? " " : "x";
        buffer.Selection = new TextSelection(
            new TextPosition(lineIdx, offset),
            new TextPosition(lineIdx, offset + 1));
        buffer.Insert(replacement);
        OnEditorMutated(ensureCursorVisible: false);
        Document.FlushPendingRecompile(GetPreviewWrapColumns(), Appearance.UseScaledHeadings);
        OnPreviewLayoutChanged();
        IsRepaintRequired = true;
    }

    public void ApplyMarkdownFormatting(string prefix, string suffix, string placeholder)
    {
        if (Document.Buffer is not { } buffer)
        {
            return;
        }

        if (Appearance.ViewMode == ViewMode.Preview)
        {
            SetViewMode(ViewMode.SplitHorizontal, insertMode: true);
        }

        _editingHelper.WrapSelectionOrPlaceholder(buffer, prefix, suffix, placeholder);
        OnEditorMutated();
    }

    public void InsertMarkdownLink()
    {
        if (Document.Buffer is not { } buffer)
        {
            return;
        }

        if (Appearance.ViewMode == ViewMode.Preview)
        {
            SetViewMode(ViewMode.SplitHorizontal, insertMode: true);
        }

        _editingHelper.InsertLink(buffer);
        OnEditorMutated();
    }

    public void SyncEditorFocusToPreview()
    {
        if (Appearance.SyncScroll)
        {
            ScrollSync.EnsurePreviewShowsEditorCursor();
        }
    }

    public void SyncPreviewSelectionToEditor(bool revealInEditor = false)
    {
        TextSelection? synced = Preview.Selection.ComputeSyncedEditorSelection(
            Document.Buffer,
            Document.HasPendingEdit,
            Document.Layout);
        Editor.SyncedSelectionFromPreview = synced;

        if (revealInEditor && Appearance.SyncScroll && synced is { IsEmpty: false } syncedSelection)
        {
            float? previewRatio = null;
            if (Preview.Selection.Selection is { IsEmpty: false } pSel && Layout.PreviewRect.Height > 0)
            {
                int previewBodyH = Math.Max(1, Layout.PreviewRect.Height - Math.Max(Layout.PaneHeaderHeightPx, Layout.DocumentHeaderHeightPx) - (Layout.PanePaddingY * 2));
                float yInPreview = Preview.Metrics.GetLineTopY(pSel.Active.Line) - Preview.ScrollPx;
                previewRatio = Math.Clamp(yInPreview / previewBodyH, 0.15f, 0.80f);
            }

            ScrollSync.EnsureEditorShowsSourceLine(syncedSelection.Active.Line, previewRatio);
        }
    }

    public void ClampAllScrolls()
    {
        Workspace.ClampScroll();
        Editor.ClampScroll();
        Preview.ClampScroll();
    }

    public void RewrapAndRebuildLayout()
    {
        SyncLayoutContext();
        Layout.Recompute(CreateLayoutOptions());
        RecomputeTabBounds();
        if (Document.HasOpenDocument)
        {
            Document.Rewrap(GetPreviewWrapColumns(), Appearance.UseScaledHeadings);
            OnPreviewLayoutChanged();
        }
        else
        {
            Preview.RebuildMetrics();
            ClampAllScrolls();
        }

        RefreshChrome();
    }

    public void RefreshChrome()
    {
        SyncLayoutContext();
        RecomputeTabBounds();
        Chrome.SetShowTopBar(ShowTopBar);
        Chrome.RebuildSnapshot(new ChromeState
        {
            Geometry = Layout,
            Style = Appearance.Style,
            ViewMode = Appearance.ViewMode,
            ActiveThemeName = Appearance.ActiveThemeName,
            IsLightTheme = Appearance.IsLightTheme,
            PreviewWidthPercent = Appearance.PreviewWidthPercent,
            ShowFileTree = Appearance.ShowFileTree,
            ShowOutline = Appearance.ShowOutline,
            FollowSystemTheme = Appearance.FollowSystemTheme,
            ShowLineNumbers = Appearance.ShowLineNumbers,
            WordWrapEditor = Appearance.EditorWordWrap,
            ScrollEditorTables = Appearance.ScrollEditorTables,
            SyncScrolling = Appearance.SyncScroll,
            ScaledHeadings = Appearance.ScaledHeadingsPreference,
            LoadRemoteImages = Appearance.LoadRemoteImages,
            UseNativeWindowFrame = Appearance.UseNativeWindowFrame,
            HasUnsavedChanges = Document.IsDirty,
            IsFindBarOpen = FindBar.IsOpen,
            IsHelpOpen = Dialogs.Overlay is ActiveOverlay.Help,
            IsLinkPickerOpen = Dialogs.Overlay is ActiveOverlay.LinkPicker,
            RecentFiles = Appearance.RecentFiles,
            IsPreviewWidthPopupOpen = Chrome.IsPreviewWidthPopupOpen,
            IsAppearancePopupOpen = Chrome.IsAppearancePopupOpen,
            OpenMenuId = Chrome.OpenMenuId,
            OpenSubmenuParentIndex = Chrome.OpenSubmenuParentIndex,
        });
    }

    public void ResolveUnsavedChanges(ActiveOverlay.UnsavedChanges dialog, UnsavedChangesChoice choice)
    {
        Dialogs.Close();
        Chrome.SetHover(HoverState.Empty);
        if (choice == UnsavedChangesChoice.Cancel)
        {
            IsRepaintRequired = true;
            return;
        }

        if (choice == UnsavedChangesChoice.Save && !SaveActiveDocument())
        {
            IsRepaintRequired = true;
            return;
        }

        switch (dialog.PendingAction)
        {
            case PendingUnsavedAction.Quit: _effects.Emit(new HostEffect.Quit()); break;
            case PendingUnsavedAction.OpenFile open: OpenFile(open.TargetFile, open.RevealInTree); break;
            case PendingUnsavedAction.NavigateHistory nav: NavigateHistoryCore(nav.Forward); break;
            case PendingUnsavedAction.CloseTab close: CloseTabCore(close.TabIndex); break;
        }
    }

    public void OpenFileFinder()
    {
        Dialogs.Open(new ActiveOverlay.FileFinder { Query = string.Empty, Matches = Workspace.FindFuzzy(string.Empty), SelectedIndex = 0 });
        IsRepaintRequired = true;
    }

    public void OpenLinkPicker()
    {
        Dialogs.Open(new ActiveOverlay.LinkPicker { Query = string.Empty, Matches = FilterLinks(string.Empty), SelectedIndex = 0 });
        IsRepaintRequired = true;
    }

    public void OpenWorkspaceSearch()
    {
        Dialogs.Open(new ActiveOverlay.WorkspaceSearch
        {
            Query = string.Empty,
            MatchCase = false,
            UseRegex = false,
            HasInvalidRegex = false,
            Matches = [],
            SelectedIndex = 0,
        });
        IsRepaintRequired = true;
    }

    public void UpdateWorkspaceSearch(string query, bool matchCase, bool useRegex)
    {
        IReadOnlyList<WorkspaceSearchMatch> matches = _workspaceSearcher.Search(Workspace.Tree, query, matchCase, useRegex);
        Dialogs.UpdateOverlay(new ActiveOverlay.WorkspaceSearch
        {
            Query = query,
            MatchCase = matchCase,
            UseRegex = useRegex,
            HasInvalidRegex = _workspaceSearcher.HasInvalidRegex,
            Matches = matches,
            SelectedIndex = 0,
        });
        IsRepaintRequired = true;
    }

    public void ActivateWorkspaceSearchResult(WorkspaceSearchMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);
        Dialogs.Close();
        OpenFileInternal(match.FileId, revealInTree: true, deferLayout: false, recordHistory: true);

        int zeroBasedLine = Math.Max(0, match.LineNumber - 1);
        int zeroBasedCol = Math.Max(0, match.Column - 1);
        if (Document.Buffer is { } buffer)
        {
            buffer.MoveTo(buffer.ClampPosition(new TextPosition(zeroBasedLine, zeroBasedCol)));
            Editor.EnsureWrapUpdated();
            Editor.EnsureCursorVisible();
            if (Appearance.SyncScroll)
            {
                ScrollSync.SyncPreviewToEditor();
            }
        }

        SetStatus($"Opened {match.RelativePath}:{match.LineNumber}");
        IsRepaintRequired = true;
    }

    public IReadOnlyList<DocumentLink> FilterLinks(string query)
    {
        IReadOnlyList<DocumentLink> all = Document.MarkdownDocument.Links;
        if (string.IsNullOrWhiteSpace(query)) return all;
        return all.Where(l => l.DisplayText.Contains(query, StringComparison.OrdinalIgnoreCase) || l.Url.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public void StartFileAction(FileOperationKind operation, string title, string prompt, string initialText)
    {
        Dialogs.Open(new ActiveOverlay.FileAction { Operation = operation, Title = title, Prompt = prompt, InputText = initialText });
        IsRepaintRequired = true;
    }

    public void ActivateLink(string url, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (url.StartsWith('#'))
        {
            string anchor = url[1..].ToLowerInvariant().Replace(' ', '-');
            for (int i = 0; i < Document.Layout.Lines.Count; i++)
            {
                if (Document.Layout.Lines[i].HeadingLevel <= 0) continue;
                if (Document.Layout.Lines[i].ExtractPlainText().ToLowerInvariant().Replace(' ', '-').Contains(anchor, StringComparison.Ordinal))
                {
                    if (CaptureCurrentLocation() is { } beforeJump)
                    {
                        _history.Record(beforeJump);
                    }

                    Preview.ScrollPx = Preview.Metrics.GetLineTopY(i);
                    Preview.ClampScroll();
                    SyncOutlineActiveHeading();
                    if (Appearance.SyncScroll)
                    {
                        ScrollSync.SyncEditorToPreview();
                    }

                    IsRepaintRequired = true;
                    return;
                }
            }

            SetStatus($"Anchor not found: {url}");
            return;
        }

        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https")
        {
            _effects.Emit(new HostEffect.OpenUrl { Url = url });
            return;
        }

        if (Document.ActiveFile is { } current)
        {
            string resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(current.FullPath) ?? Workspace.RootDirectory, url));
            if (_fileSystem.FileExists(resolved))
            {
                if (openInNewWindow)
                {
                    _effects.Emit(new HostEffect.OpenInNewWindow { FilePath = resolved });
                    SetStatus($"Opened {Path.GetFileName(resolved)} in new window");
                    return;
                }

                RequestOpenFile(new FileEntryId(resolved), revealInTree: Workspace.HasWorkspace);
                return;
            }
        }

        SetStatus($"Link target not found: {url}");
    }

    public void NavigateHistory(bool forward)
    {
        NavigationLocation? next = _history.Peek(forward);
        if (next is not { } target)
        {
            SetStatus(forward ? "No forward history" : "No back history");
            return;
        }

        if (Document.IsDirty && Document.ActiveFile != target.FileId)
        {
            Dialogs.Open(new ActiveOverlay.UnsavedChanges
            {
                DocumentName = GetActiveDocumentDisplayName(),
                PendingAction = new PendingUnsavedAction.NavigateHistory { Forward = forward },
                FocusedChoice = UnsavedChangesChoice.Save,
            });
            IsRepaintRequired = true;
            return;
        }

        NavigateHistoryCore(forward);
    }

    private void NavigateHistoryCore(bool forward)
    {
        NavigationLocation current = CaptureCurrentLocation()
            ?? new NavigationLocation(Document.ActiveFile ?? default, Preview.ScrollPx, Editor.ScrollPx, TextPosition.Zero);

        bool stepped = forward
            ? _history.TryStepForward(current, out NavigationLocation target)
            : _history.TryStepBack(current, out target);
        if (!stepped)
        {
            SetStatus(forward ? "No forward history" : "No back history");
            return;
        }

        if (Document.ActiveFile != target.FileId)
        {
            OpenFileInternal(target.FileId, revealInTree: Workspace.HasWorkspace, deferLayout: false, recordHistory: false);
        }

        if (Document.ActiveFile == target.FileId)
        {
            Preview.ScrollPx = target.PreviewScrollPx;
            Preview.ClampScroll();
            if (Document.Buffer is { } buffer)
            {
                buffer.MoveTo(buffer.ClampPosition(target.CursorPosition));
                Editor.EnsureWrapUpdated();
                Editor.ScrollPx = Math.Clamp(target.EditorScrollPx, 0f, Editor.GetMaxScrollPx());
            }

            SyncOutlineActiveHeading();
            SetStatus(forward ? $"Forward: {Document.DisplayFilePath}" : $"Back: {Document.DisplayFilePath}");
            IsRepaintRequired = true;
        }
    }

    private NavigationLocation? CaptureCurrentLocation()
    {
        if (Document.ActiveFile is not { } activeFile)
        {
            return null;
        }

        TextPosition cursor = Document.Buffer?.Cursor ?? TextPosition.Zero;
        return new NavigationLocation(activeFile, Preview.ScrollPx, Editor.ScrollPx, cursor);
    }

    public void OpenFindBar() { FindBar.Open(focusInput: true); Chrome.SetSearchPromptText(FindBar.Query); IsRepaintRequired = true; }
    public void OpenFindAndReplace() { FindBar.OpenReplace(focusQuery: true); Chrome.SetSearchPromptText(FindBar.Query); IsRepaintRequired = true; }
    public void CloseFindBar() { FindBar.Close(); Chrome.SetSearchPromptText(string.Empty); IsRepaintRequired = true; }
    public void UpdateFindQuery() { FindBar.UpdateQuery(Chrome.SearchPromptText, Document.Layout, Document.Buffer); JumpToCurrentSearchMatch(); IsRepaintRequired = true; }

    public void ReplaceCurrentMatch()
    {
        if (Document.Buffer is not { } buffer || !FindBar.IsOpen || string.IsNullOrEmpty(FindBar.Query))
        {
            return;
        }

        SearchResultSet editorResults = FindBar.EditorMatches;
        SearchMatch? activeMatch = editorResults.ActiveMatch;
        if (activeMatch is not { } match)
        {
            SetStatus("No matches to replace");
            return;
        }

        if (match.Line < 0 || match.Line >= buffer.LineCount)
        {
            return;
        }

        string lineText = buffer.Lines[match.Line];
        int endCol = Math.Min(lineText.Length, match.StartColumn + match.Length);
        string matchedText = lineText[match.StartColumn..endCol];
        string? replacement = ComputeReplacementText(matchedText, FindBar.Query, FindBar.ReplaceText, FindBar.MatchCase, FindBar.UseRegex);
        if (replacement is null)
        {
            SetStatus("Invalid regular expression");
            return;
        }

        buffer.Selection = new TextSelection(
            new TextPosition(match.Line, match.StartColumn),
            new TextPosition(match.Line, endCol));
        buffer.Insert(replacement);
        OnEditorMutated(ensureCursorVisible: true);
        FindBar.Recompute(Document.Layout, Document.Buffer);
        JumpToCurrentSearchMatch();
        SetStatus("Replaced 1 occurrence");
        IsRepaintRequired = true;
    }

    public void ReplaceAllMatches()
    {
        if (Document.Buffer is not { } buffer || !FindBar.IsOpen || string.IsNullOrEmpty(FindBar.Query))
        {
            return;
        }

        SearchResultSet editorResults = FindBar.EditorMatches;
        if (editorResults.Matches.Count == 0)
        {
            SetStatus("No matches to replace");
            return;
        }

        Regex? regex = null;
        if (FindBar.UseRegex)
        {
            try
            {
                RegexOptions opts = RegexOptions.Compiled | (FindBar.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase);
                regex = new Regex(FindBar.Query, opts, RegexReplaceTimeout);
            }
            catch (ArgumentException)
            {
                SetStatus("Invalid regular expression");
                return;
            }
        }

        int count = 0;
        string original = buffer.GetText();
        string updated;
        if (regex is not null)
        {
            try
            {
                updated = regex.Replace(original, _ =>
                {
                    count++;
                    return _.Result(FindBar.ReplaceText);
                });
            }
            catch (RegexMatchTimeoutException)
            {
                SetStatus("Regular expression timed out");
                return;
            }
        }
        else
        {
            StringComparison comp = FindBar.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            updated = ReplaceLiteralAll(original, FindBar.Query, FindBar.ReplaceText, comp, out count);
        }

        if (count == 0 || !buffer.ReplaceDocument(updated))
        {
            SetStatus("No matches to replace");
            return;
        }

        OnEditorMutated(ensureCursorVisible: false);
        FindBar.Recompute(Document.Layout, Document.Buffer);
        SetStatus($"Replaced {count} occurrence{(count == 1 ? string.Empty : "s")}");
        IsRepaintRequired = true;
    }

    public void NavigateSearchMatch(bool forward)
    {
        if ((forward ? FindBar.MoveNext() : FindBar.MovePrevious()) is not null)
        {
            JumpToCurrentSearchMatch();
        }

        IsRepaintRequired = true;
    }

    public void JumpToCurrentSearchMatch()
    {
        SearchTarget target = Chrome.Focus == PaneFocus.Editor ? SearchTarget.Editor : SearchTarget.Preview;
        if (FindBar.Index.GetResults(target).ActiveMatch is not { } match) return;
        if (target == SearchTarget.Preview)
        {
            Preview.ScrollPx = Math.Max(0f, Preview.Metrics.GetLineTopY(match.Line) - (Layout.PreviewRect.Height * 0.35f));
            Preview.ClampScroll();
            SyncOutlineActiveHeading();
            IReadOnlyList<CodeBlockRegion> codeBlocks = Document.Layout.CodeBlocks;
            for (int i = 0; i < codeBlocks.Count; i++)
            {
                if (codeBlocks[i].ContainsVisualLine(match.Line))
                {
                    Preview.CodeBlocks.EnsureColumnVisible(
                        codeBlocks[i],
                        match.StartColumn,
                        Layout,
                        Preview.Metrics,
                        Preview.ScrollPx,
                        Appearance.PreviewWidthPercent,
                        Appearance.ViewMode,
                        SourceLineCount,
                        Appearance.ShowLineNumbers);
                    break;
                }
            }

            if (Appearance.SyncScroll) ScrollSync.SyncEditorToPreview();
        }
        else if (Document.Buffer is { } buffer)
        {
            buffer.MoveTo(new TextPosition(match.Line, match.StartColumn));
            Editor.EnsureCursorVisible();
            if (Appearance.SyncScroll) ScrollSync.SyncPreviewToEditor();
        }
    }

    public void JumpHeading(bool forward)
    {
        int currentLine = Preview.Metrics.FindLineAtY((int)Preview.ScrollPx);
        if (Document.Layout.FindAdjacentHeading(currentLine, forward) is not { } headingLine)
        {
            SetStatus(forward ? "No next heading" : "No previous heading");
            return;
        }

        Preview.ScrollPx = Math.Max(0f, Preview.Metrics.GetLineTopY(headingLine));
        Preview.ClampScroll();
        SyncOutlineActiveHeading();
        if (Appearance.SyncScroll) ScrollSync.SyncEditorToPreview();
        IsRepaintRequired = true;
    }

    public void CopyActiveSelection()
    {
        string text = Chrome.Focus == PaneFocus.Editor && Document.Buffer is { Selection: { IsEmpty: false } } buf
            ? buf.GetSelectedText()
            : Preview.HasSelection ? Preview.Selection.ExtractSelectedText(Document.Layout) : string.Empty;
        if (text.Length > 0) { _effects.Emit(new HostEffect.CopyToClipboard { Text = text }); SetStatus("Copied selection"); }
    }

    public void CopyAboutInfo()
    {
        _effects.Emit(new HostEffect.CopyToClipboard { Text = Dialogs.FormatAboutClipboardInfo(PlatformBackendName) });
        SetStatus("Copied EscMark info");
    }

    public bool OpenImageViewer(PreviewLocalImage target)
    {
        IReadOnlyList<PreviewLocalImage> all = Preview.CollectLocalImages();
        int index = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Region.Id == target.Region.Id)
            {
                index = i;
                break;
            }
        }

        OpenImageViewerEntry(target, index, Math.Max(1, all.Count));
        return true;
    }

    public bool OpenFirstLocalImageViewer()
    {
        IReadOnlyList<PreviewLocalImage> all = Preview.CollectLocalImages();
        if (all.Count == 0)
        {
            SetStatus("No local images in document");
            return false;
        }

        OpenImageViewerEntry(all[0], 0, all.Count);
        return true;
    }

    public void StepImageViewer(int delta)
    {
        if (Dialogs.Overlay is not ActiveOverlay.ImageViewer current)
        {
            return;
        }

        IReadOnlyList<PreviewLocalImage> all = Preview.CollectLocalImages();
        if (all.Count <= 1)
        {
            return;
        }

        int nextIndex = ((current.ImageIndex + delta) % all.Count + all.Count) % all.Count;
        OpenImageViewerEntry(all[nextIndex], nextIndex, all.Count);
    }

    public void ZoomImageViewer(float factor, int? anchorX = null, int? anchorY = null)
    {
        if (Dialogs.ZoomImageViewer(factor, anchorX, anchorY))
        {
            IsRepaintRequired = true;
        }
    }

    public void SetImageViewerActualSize()
    {
        if (Dialogs.SetImageViewerActualSize())
        {
            IsRepaintRequired = true;
        }
    }

    public void FitImageViewer()
    {
        if (Dialogs.FitImageViewer())
        {
            IsRepaintRequired = true;
        }
    }

    public void PanImageViewer(float deltaX, float deltaY)
    {
        if (Dialogs.PanImageViewer(deltaX, deltaY))
        {
            IsRepaintRequired = true;
        }
    }

    public void ToggleImageViewerFitOrActual(int anchorX, int anchorY)
    {
        if (Dialogs.ToggleImageViewerFitOrActual(anchorX, anchorY))
        {
            IsRepaintRequired = true;
        }
    }

    public void OpenActiveImageViewerLink(bool openInNewWindow = false)
    {
        if (Dialogs.Overlay is not ActiveOverlay.ImageViewer { LinkTarget: { Length: > 0 } linkTarget })
        {
            return;
        }

        Dialogs.Close();
        UpdateHover(HoverState.Empty, PointerCursor.Arrow);
        RefreshChrome();
        ActivateLink(linkTarget, openInNewWindow);
    }

    private void OpenImageViewerEntry(PreviewLocalImage entry, int index, int count)
    {
        string fileName = Path.GetFileName(entry.LocalPath);
        Dialogs.Open(new ActiveOverlay.ImageViewer
        {
            LocalPath = entry.LocalPath,
            Title = string.IsNullOrWhiteSpace(fileName) ? entry.Region.Source : fileName,
            AltText = entry.Region.AltText,
            LinkTarget = entry.Region.LinkTarget,
            IntrinsicSize = entry.IntrinsicSize,
            ImageIndex = index,
            ImageCount = count,
            FitToViewport = true,
            Zoom = 1.0f,
            PanX = 0f,
            PanY = 0f,
        });
        UpdateHover(HoverState.Empty, PointerCursor.Move);
        RefreshChrome();
        IsRepaintRequired = true;
    }

    public void FormatTablesInEditor()
    {
        if (Document.Buffer is null) return;
        float savedScroll = Editor.ScrollPx;
        TableFormatResult result = Document.FormatTables(GetPreviewWrapColumns(), Appearance.UseScaledHeadings);
        if (result.Changed)
        {
            Editor.ScrollPx = savedScroll;
            OnEditorMutated(ensureCursorVisible: false);
            SetStatus($"Formatted {result.TablesFormatted} table{(result.TablesFormatted == 1 ? string.Empty : "s")}");
        }
        else SetStatus("All tables already aligned");
    }

    public void FormatSingleEditorTable(EditorTableRegion table)
    {
        if (Document.Buffer is null) return;
        float savedScroll = Editor.ScrollPx;
        TableFormatResult result = Document.FormatTable(table, GetPreviewWrapColumns(), Appearance.UseScaledHeadings);
        if (result.Changed)
        {
            Editor.MarkTableFormatted(table.Id);
            Editor.ScrollPx = savedScroll;
            OnEditorMutated(ensureCursorVisible: false);
            SetStatus("Table formatted");
        }
        else SetStatus("Table already aligned");
    }

    private void HandleFilesDropped(IReadOnlyList<string> paths)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            string raw = paths[i];
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string full = Path.GetFullPath(raw);
            if (_fileSystem.DirectoryExists(full))
            {
                OpenWorkspaceFolder(full);
            }
            else if (_fileSystem.FileExists(full))
            {
                OpenExternalFile(full);
            }
        }
    }

    private void HandleExternalSavePathChosen(InputEvent.ExternalSavePathChosen saved)
    {
        if (string.IsNullOrWhiteSpace(saved.FilePath))
        {
            return;
        }

        if (saved.ExportFormat is { } format)
        {
            string title = Document.ActiveFile is { } id
                ? Path.GetFileNameWithoutExtension(id.FileName)
                : Path.GetFileNameWithoutExtension(Document.DisplayFilePath);
            _effects.Emit(new HostEffect.ExportDocument
            {
                Format = format,
                OutputPath = Path.GetFullPath(saved.FilePath),
                Title = string.IsNullOrWhiteSpace(title) ? "EscMark Document" : title,
                IsDarkTheme = !Appearance.IsLightTheme,
            });
            SetStatus($"Exporting {format}...");
            return;
        }

        if (Document.Buffer is not { } buffer)
        {
            return;
        }

        string fullPath = Path.GetFullPath(saved.FilePath);
        FileEntryId fileId = new(fullPath);
        if (Workspace.SaveDocument(fileId, buffer.GetText()) is DocumentSaveResult.Failed failure)
        {
            SetStatus(failure.ErrorMessage);
            return;
        }

        string displayPath = FormatDisplayPath(fileId);
        Document.AssignSavedFile(fileId, displayPath);
        Appearance.RecordRecentFile(fullPath);
        Workspace.SyncRecentLists(Appearance.RecentFiles, Appearance.RecentFolders);
        if (Workspace.HasWorkspace && PathContainment.IsInsideRoot(Workspace.RootDirectory, fullPath))
        {
            Workspace.Refresh();
        }

        SetStatus($"Saved {displayPath}");
        EmitWindowTitle();
        RefreshChrome();
        EmitPersistSettings();
        IsRepaintRequired = true;
    }

    private void HandleImagePasted(byte[] pngBytes)
    {
        if (!IsEditing || Document.Buffer is not { } buffer)
        {
            return;
        }

        string? baseDir = Document.ActiveFile is { } active
            ? Path.GetDirectoryName(active.FullPath)
            : (Workspace.HasWorkspace ? Workspace.RootDirectory : null);

        if (string.IsNullOrWhiteSpace(baseDir))
        {
            SetStatus("Save document first to paste images");
            return;
        }

        string assetsDir = Path.Combine(baseDir, "assets");
        string fileName = $"pasted-{DateTime.UtcNow:yyyyMMdd-HHmmss}.png";
        string assetPath = Path.Combine(assetsDir, fileName);

        try
        {
            _fileSystem.CreateDirectory(assetsDir);
            _fileSystem.WriteAllBytes(assetPath, pngBytes);
        }
        catch (IOException ex)
        {
            SetStatus($"Failed to save pasted image: {ex.Message}");
            return;
        }
        catch (UnauthorizedAccessException ex)
        {
            SetStatus($"Failed to save pasted image: {ex.Message}");
            return;
        }

        buffer.Insert($"![pasted image](assets/{fileName})");
        OnEditorMutated();
        SetStatus($"Inserted assets/{fileName}");
    }

    private void HandleSystemThemeChanged(bool isDark)
    {
        if (!Appearance.FollowSystemTheme)
        {
            return;
        }

        if (Appearance.IsLightTheme == isDark)
        {
            ColorPalette palette = Appearance.ToggleDarkLight();
            _effects.Emit(new HostEffect.ChangeTheme { Palette = palette });
            RefreshChrome();
            IsRepaintRequired = true;
        }
    }

    private void SaveCurrentTabViewState()
    {
        if (!Document.HasOpenDocument)
        {
            return;
        }

        var (scrollPx, toggledDetails, sourceDiagrams, diagramSizes) = Preview.ExportState();
        Document.SaveActiveTabViewState(
            scrollPx,
            Editor.ScrollPx,
            new TabPreviewState
            {
                ToggledDetails = toggledDetails,
                SourceDiagrams = sourceDiagrams,
                DiagramSizes = diagramSizes,
            });
    }

    private void RestoreActiveTabViewState()
    {
        if (Document.GetTab(Document.ActiveTabIndex) is not { } tab)
        {
            return;
        }

        if (tab.PreviewState is { } ps)
        {
            Preview.RestoreState(tab.PreviewScrollPx, ps.ToggledDetails, ps.SourceDiagrams, ps.DiagramSizes);
        }
        else
        {
            Preview.ResetScroll();
            Preview.ScrollPx = tab.PreviewScrollPx;
        }

        Editor.EnsureWrapUpdated();
        Editor.ScrollPx = tab.EditorScrollPx;
        Editor.ClampScroll();
        Editor.SyncedSelectionFromPreview = null;
    }

    private void RecomputeTabBounds()
    {
        if (!Document.HasOpenDocument)
        {
            Document.RecomputeTabBounds(PaneRect.Empty, Layout.CellWidthPx, Layout.CellHeightPx);
            return;
        }

        PaneRect host = Layout.PreviewRect.IsVisible
            ? Layout.PreviewRect
            : Layout.EditorRect;

        if (!host.IsVisible)
        {
            Document.RecomputeTabBounds(PaneRect.Empty, Layout.CellWidthPx, Layout.CellHeightPx);
            return;
        }

        PaneRect headerRect = new(host.X, host.Y, host.Width, Layout.DocumentHeaderHeightPx);
        Document.RecomputeTabBounds(headerRect, Layout.CellWidthPx, Layout.CellHeightPx);
    }

    private string FormatDisplayPath(FileEntryId fileId)
        => Workspace.HasWorkspace && PathContainment.IsInsideRoot(Workspace.RootDirectory, fileId.FullPath)
            ? Workspace.GetRelativePath(fileId)
            : fileId.FileName;

    private string GetActiveDocumentDisplayName()
        => Document.DisplayFilePath.Length > 0 ? Document.DisplayFilePath : "Untitled.md";

    private void SyncLayoutContext()
        => Layout.SyncContext(
            Appearance.ShowLineNumbers,
            Appearance.PreviewWidthPercent,
            Appearance.ViewMode,
            Document.HasOpenDocument,
            SourceLineCount,
            Appearance.UseNativeWindowFrame);

    private LayoutDisplayOptions CreateLayoutOptions() => new()
    {
        Style = Appearance.Style,
        ShowMenuBar = ShowTopBar,
        ShowFileTree = Appearance.ShowFileTree,
        ViewMode = Appearance.ViewMode,
    };

    private void ReportLoadFailure(DocumentLoadResult result)
    {
        switch (result)
        {
            case DocumentLoadResult.ReadFailed failed: SetStatus(failed.Reason); break;
            case DocumentLoadResult.TooLarge tooLarge: SetStatus($"File too large ({tooLarge.ActualBytes} bytes)"); break;
        }
    }

    private void InitializeTarget(
        string? fullTargetPath,
        string? rootDir,
        WorkbenchSettings settings,
        IFileSystem fileSystem,
        bool deferInitialLayout)
    {
        if (rootDir is not null)
        {
            Workspace.StartWatching();
        }

        if (fullTargetPath is null)
        {
            Appearance.Display.ShowFileTree = false;
            Appearance.Display.ViewMode = ViewMode.Preview;
            Chrome.SetFocus(PaneFocus.Preview);
            Chrome.SetMode(SessionMode.Browse);
            EmitWindowTitle();
            if (!deferInitialLayout)
            {
                RewrapAndRebuildLayout();
            }

            IsRepaintRequired = true;
            return;
        }

        if (fileSystem.FileExists(fullTargetPath))
        {
            Appearance.Display.ShowFileTree = rootDir is not null && settings.ShowFileTree;
            Appearance.Display.ViewMode = settings.ViewMode;
            Chrome.SetFocus(Appearance.ViewMode == ViewMode.Preview ? PaneFocus.Preview : PaneFocus.Editor);
            OpenFileInternal(new FileEntryId(fullTargetPath), revealInTree: rootDir is not null, deferLayout: deferInitialLayout);
        }
        else if (fileSystem.DirectoryExists(fullTargetPath))
        {
            Appearance.RecordRecentFolder(fullTargetPath);
            Workspace.SyncRecentLists(Appearance.RecentFiles, Appearance.RecentFolders);
            Appearance.Display.ShowFileTree = true;
            Appearance.Display.ViewMode = ViewMode.Preview;
            Chrome.SetFocus(PaneFocus.FileTree);
            EmitWindowTitle();
            if (!deferInitialLayout)
            {
                RewrapAndRebuildLayout();
            }
        }
        else
        {
            Appearance.Display.ShowFileTree = false;
            Appearance.Display.ViewMode = ViewMode.Preview;
            Chrome.SetFocus(PaneFocus.Preview);
            EmitWindowTitle();
            if (!deferInitialLayout)
            {
                RewrapAndRebuildLayout();
            }
        }

        EmitPersistSettings();
        IsRepaintRequired = true;
    }

    private static string? ResolveInitialWorkspaceRoot(string? fullTargetPath, IFileSystem fileSystem)
    {
        if (string.IsNullOrWhiteSpace(fullTargetPath))
        {
            return null;
        }

        if (fileSystem.DirectoryExists(fullTargetPath))
        {
            return fullTargetPath;
        }

        if (fileSystem.FileExists(fullTargetPath))
        {
            string? parent = Path.GetDirectoryName(fullTargetPath);
            return IsSafeWorkspaceRoot(parent) ? parent : null;
        }

        return null;
    }

    private static bool IsSafeWorkspaceRoot(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrEmpty(full))
        {
            return false;
        }

        string? root = Path.GetPathRoot(full)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(full, root, StringComparison.Ordinal))
        {
            return false;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.IsNullOrEmpty(home) && string.Equals(full, home, StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    private static string? ComputeReplacementText(
        string matchedText,
        string query,
        string replaceTemplate,
        bool matchCase,
        bool useRegex)
    {
        if (!useRegex)
        {
            return replaceTemplate;
        }

        try
        {
            RegexOptions options = matchCase ? RegexOptions.None : RegexOptions.IgnoreCase;
            Regex regex = new(query, options, RegexReplaceTimeout);
            Match m = regex.Match(matchedText);
            return m.Success ? m.Result(replaceTemplate) : replaceTemplate;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    private static string ReplaceLiteralAll(
        string source,
        string query,
        string replacement,
        StringComparison comparison,
        out int count)
    {
        count = 0;
        int pos = 0;
        int first = source.IndexOf(query, pos, comparison);
        if (first < 0)
        {
            return source;
        }

        System.Text.StringBuilder sb = new(source.Length);
        while (first >= 0)
        {
            sb.Append(source, pos, first - pos);
            sb.Append(replacement);
            count++;
            pos = first + query.Length;
            first = source.IndexOf(query, pos, comparison);
        }

        sb.Append(source, pos, source.Length - pos);
        return sb.ToString();
    }
}
