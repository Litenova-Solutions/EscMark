using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Document;
using EscMark.Workbench.Abstractions.Views.Layout;
using EscMark.Workbench.Documents;
using EscMark.Workbench.Input.Keyboard.Editing;

namespace EscMark.Workbench.Input.Keyboard;

/// <summary>
/// Thin keyboard router selecting the active <see cref="IInputMode"/> and dispatching global chords and timed Vim sequences.
/// </summary>
internal sealed class KeyboardRouter
{
    private static readonly TimeSpan ChordTimeout = TimeSpan.FromMilliseconds(500);

    private readonly Workbench _workbench;
    private readonly TimeProvider _timeProvider;
    private readonly IInputMode _fileTreeMode;
    private readonly IInputMode _previewMode;
    private readonly IInputMode _editorNormalMode;
    private readonly IInputMode _editorInsertMode;
    private readonly IInputMode _commandBarMode;
    private readonly IInputMode _findBarMode;
    private readonly IInputMode _filterListMode;
    private readonly IInputMode _helpMode;
    private readonly IInputMode _aboutMode;
    private readonly IInputMode _imageViewerMode;
    private readonly IInputMode _unsavedMode;
    private readonly IInputMode _fileActionMode;
    private readonly IInputMode _workspaceSearchMode;

    private char? _pendingChord;
    private long _pendingChordTimestamp;

    /// <summary>Creates a keyboard router bound to <paramref name="workbench"/>.</summary>
    public KeyboardRouter(Workbench workbench, TimeProvider timeProvider, MarkdownEditingHelper editingHelper)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(editingHelper);
        _workbench = workbench;
        _timeProvider = timeProvider;
        _fileTreeMode = new FileTreeMode(workbench, StartChord);
        _previewMode = new PreviewMode(workbench, StartChord);
        _editorNormalMode = new EditorNormalMode(workbench, StartChord);
        _editorInsertMode = new EditorInsertMode(workbench, editingHelper);
        _commandBarMode = new CommandBarMode(workbench);
        _findBarMode = new FindBarMode(workbench);
        _filterListMode = new FilterListModalMode(workbench);
        _helpMode = new HelpModalMode(workbench);
        _aboutMode = new AboutModalMode(workbench);
        _imageViewerMode = new ImageViewerModalMode(workbench);
        _unsavedMode = new UnsavedChangesModalMode(workbench);
        _fileActionMode = new FileActionModalMode(workbench);
        _workspaceSearchMode = new WorkspaceSearchModalMode(workbench);
    }

    /// <summary>Dispatches a key-press event.</summary>
    public void HandleKey(InputEvent.KeyPressed key)
    {
        TextBuffer? buffer = _workbench.Document.Buffer;
        TextPosition beforeCursor = buffer?.Cursor ?? TextPosition.Zero;
        int beforeVersion = buffer?.Version ?? -1;
        float beforeScrollPx = _workbench.Editor.ScrollPx;

        HandleKeyCore(key);
        FollowEditorCursorIfMoved(beforeCursor, beforeVersion, beforeScrollPx);
        _workbench.RefreshChrome();
    }

    private void HandleKeyCore(InputEvent.KeyPressed key)
    {
        if (key.Modifiers.HasFlag(KeyModifiers.Alt) && key.Key == KeyCode.M)
        {
            _workbench.Execute(new ViewCommand.ToggleMenuBar());
            return;
        }

        bool findFocused = _workbench.FindBar.IsOpen && (_workbench.FindBar.IsInputFocused || _workbench.FindBar.IsReplaceFocused);

        if (_workbench.Dialogs.Overlay is ActiveOverlay.None
            && _workbench.Chrome.Mode is not (SessionMode.Command or SessionMode.Search)
            && !findFocused
            && key.Modifiers == KeyModifiers.Alt)
        {
            if (key.Key == KeyCode.Left)
            {
                _workbench.NavigateHistory(forward: false);
                _workbench.RefreshChrome();
                return;
            }

            if (key.Key == KeyCode.Right)
            {
                _workbench.NavigateHistory(forward: true);
                _workbench.RefreshChrome();
                return;
            }
        }

        if (_workbench.Chrome.IsPreviewWidthPopupOpen || _workbench.Chrome.IsAppearancePopupOpen || _workbench.Chrome.OpenMenuId is not null)
        {
            _workbench.CloseMenusAndPopups();
            _workbench.RefreshChrome();
            if (key.Key == KeyCode.Escape)
            {
                return;
            }
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.None
            && _workbench.FindBar.IsOpen
            && !findFocused
            && key.Key == KeyCode.Escape)
        {
            _workbench.CloseFindBar();
            _workbench.RefreshChrome();
            return;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.None
            && _workbench.Chrome.Mode is not (SessionMode.Command or SessionMode.Search)
            && !findFocused
            && HandleGlobalShortcut(key))
        {
            _workbench.RefreshChrome();
            return;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.None
            && _workbench.Chrome.Mode is not (SessionMode.Command or SessionMode.Search or SessionMode.EditInsert)
            && !findFocused
            && TryCompleteChord(key))
        {
            _workbench.RefreshChrome();
            return;
        }

        SelectActiveMode().HandleKey(key);
    }

    /// <summary>Dispatches committed Unicode text input.</summary>
    public void HandleText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        TextBuffer? buffer = _workbench.Document.Buffer;
        TextPosition beforeCursor = buffer?.Cursor ?? TextPosition.Zero;
        int beforeVersion = buffer?.Version ?? -1;
        float beforeScrollPx = _workbench.Editor.ScrollPx;

        SelectActiveMode().HandleText(text);
        FollowEditorCursorIfMoved(beforeCursor, beforeVersion, beforeScrollPx);
    }

    /// <summary>Pastes plain text into the active editor buffer.</summary>
    public void HandlePaste(string text)
    {
        if (string.IsNullOrEmpty(text) || !_workbench.IsEditing || _workbench.Document.Buffer is not { } buffer)
        {
            return;
        }

        TextPosition beforeCursor = buffer.Cursor;
        int beforeVersion = buffer.Version;
        float beforeScrollPx = _workbench.Editor.ScrollPx;
        buffer.Insert(text);
        _workbench.OnEditorMutated();
        FollowEditorCursorIfMoved(beforeCursor, beforeVersion, beforeScrollPx);
    }

    private void FollowEditorCursorIfMoved(TextPosition beforeCursor, int beforeVersion, float beforeScrollPx)
    {
        if (_workbench.Document.Buffer is not { } buffer)
        {
            return;
        }

        if (buffer.Cursor == beforeCursor && buffer.Version == beforeVersion)
        {
            return;
        }

        _workbench.Editor.EnsureWrapUpdated();
        _workbench.Editor.EnsureCursorVisible();
        if (_workbench.Appearance.SyncScroll
            && (buffer.Cursor.Line != beforeCursor.Line || MathF.Abs(_workbench.Editor.ScrollPx - beforeScrollPx) > 0.5f))
        {
            _workbench.ScrollSync.EnsurePreviewShowsEditorCursor();
        }

        _workbench.IsRepaintRequired = true;
    }

    private IInputMode SelectActiveMode() => _workbench.Dialogs.Overlay switch
    {
        ActiveOverlay.Help => _helpMode,
        ActiveOverlay.About => _aboutMode,
        ActiveOverlay.ImageViewer => _imageViewerMode,
        ActiveOverlay.UnsavedChanges => _unsavedMode,
        ActiveOverlay.FileAction => _fileActionMode,
        ActiveOverlay.WorkspaceSearch => _workspaceSearchMode,
        ActiveOverlay.FileFinder or ActiveOverlay.LinkPicker => _filterListMode,
        _ when _workbench.Chrome.Mode is SessionMode.Command or SessionMode.Search => _commandBarMode,
        _ when _workbench.FindBar.IsOpen && (_workbench.FindBar.IsInputFocused || _workbench.FindBar.IsReplaceFocused) => _findBarMode,
        _ when _workbench.Chrome.Mode == SessionMode.EditInsert => _editorInsertMode,
        _ when _workbench.Chrome.Mode == SessionMode.EditNormal && _workbench.Chrome.Focus == PaneFocus.Editor => _editorNormalMode,
        _ when _workbench.Chrome.Focus == PaneFocus.FileTree => _fileTreeMode,
        _ => _previewMode,
    };

    private bool HandleGlobalShortcut(InputEvent.KeyPressed key)
    {
        if (!key.Modifiers.HasFlag(KeyModifiers.Control))
        {
            return false;
        }

        TextBuffer? buffer = _workbench.Document.Buffer;
        bool shift = key.Modifiers.HasFlag(KeyModifiers.Shift);

        switch (key.Key)
        {
            case KeyCode.O when shift:
                _workbench.Execute(new DocumentCommand.OpenFolder());
                return true;

            case KeyCode.O:
                _workbench.Execute(new DocumentCommand.OpenFile());
                return true;

            case KeyCode.N:
                _workbench.Execute(new DocumentCommand.NewUntitled());
                return true;

            case KeyCode.W:
                _workbench.Execute(new DocumentCommand.CloseTab());
                return true;

            case KeyCode.Tab:
                _workbench.Execute(shift ? new DocumentCommand.PreviousTab() : new DocumentCommand.NextTab());
                return true;

            case >= KeyCode.Digit1 and <= KeyCode.Digit9:
                _workbench.Execute(new DocumentCommand.SelectTab { TabIndex = key.Key - KeyCode.Digit1 });
                return true;

            case KeyCode.S when shift:
                _workbench.Execute(new DocumentCommand.SaveAs());
                return true;

            case KeyCode.S:
                _workbench.SaveActiveDocument();
                return true;

            case KeyCode.P:
                _workbench.OpenFileFinder();
                return true;

            case KeyCode.F when shift:
                _workbench.Execute(new ViewCommand.SearchWorkspace());
                return true;

            case KeyCode.F:
                _workbench.OpenFindBar();
                return true;

            case KeyCode.H:
                _workbench.Execute(new ViewCommand.FindAndReplace());
                return true;

            case KeyCode.M when shift:
                _workbench.Execute(new ViewCommand.ToggleOutline());
                return true;

            case KeyCode.B when shift && _workbench.IsEditing:
                _workbench.Execute(new DocumentCommand.FormatBold());
                return true;

            case KeyCode.I when _workbench.IsEditing:
                _workbench.Execute(new DocumentCommand.FormatItalic());
                return true;

            case KeyCode.K when _workbench.IsEditing:
                _workbench.Execute(new DocumentCommand.InsertLink());
                return true;

            case KeyCode.E when _workbench.IsEditing:
                _workbench.Execute(new DocumentCommand.FormatInlineCode());
                return true;

            case KeyCode.C:
                _workbench.CopyActiveSelection();
                return true;

            case KeyCode.X when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null && _workbench.IsEditing:
                string cut = buffer.CutSelectionOrLine();
                if (cut.Length > 0)
                {
                    _workbench.EmitEffect(new HostEffect.CopyToClipboard { Text = cut });
                }

                _workbench.OnEditorMutated();
                return true;

            case KeyCode.D when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null && _workbench.IsEditing:
                buffer.SelectWordAt(buffer.Cursor);
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.V when _workbench.IsEditing:
                if (_workbench.Chrome.Mode != SessionMode.EditInsert)
                {
                    _workbench.SetMode(SessionMode.EditInsert);
                }

                _workbench.EmitEffect(new HostEffect.RequestPaste());
                return true;

            case KeyCode.Z:
                if (buffer?.Undo() == true)
                {
                    _workbench.OnEditorMutated();
                }

                return true;

            case KeyCode.Y:
                if (buffer?.Redo() == true)
                {
                    _workbench.OnEditorMutated();
                }

                return true;

            case KeyCode.A when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null:
                buffer.SelectAll();
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.A when _workbench.Chrome.Focus == PaneFocus.Preview && _workbench.Document.Layout.Lines.Count > 0:
                _workbench.Preview.Selection.SelectAll(_workbench.Document.Layout);
                _workbench.SyncPreviewSelectionToEditor();
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.Left when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null:
                buffer.MoveWordLeft(shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.Right when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null:
                buffer.MoveWordRight(shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.Backspace when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null && _workbench.IsEditing:
                buffer.DeleteWordBackward();
                _workbench.OnEditorMutated();
                return true;

            case KeyCode.Delete when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null && _workbench.IsEditing:
                buffer.DeleteWordForward();
                _workbench.OnEditorMutated();
                return true;

            case KeyCode.Home when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null:
                buffer.MoveTo(TextPosition.Zero, shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.End when _workbench.Chrome.Focus == PaneFocus.Editor && buffer is not null:
                buffer.MoveTo(new TextPosition(buffer.LineCount - 1, buffer.Lines[^1].Length), shift ? SelectionMode.Linear : SelectionMode.None);
                _workbench.Editor.EnsureCursorVisible();
                _workbench.IsRepaintRequired = true;
                return true;

            case KeyCode.L when key.Modifiers.HasFlag(KeyModifiers.Alt):
                _workbench.FormatTablesInEditor();
                return true;

            case KeyCode.T when shift:
                _workbench.Execute(new ThemeCommand.ToggleDarkLight());
                return true;

            case KeyCode.B:
                _workbench.Execute(new ViewCommand.ToggleTree());
                return true;

            case KeyCode.Q:
                _workbench.RequestQuit(force: false);
                return true;

            default:
                return false;
        }
    }

    private bool TryCompleteChord(InputEvent.KeyPressed key)
    {
        if (_pendingChord is not { } first)
        {
            return false;
        }

        _pendingChord = null;
        if (_timeProvider.GetElapsedTime(_pendingChordTimestamp) > ChordTimeout)
        {
            return false;
        }

        switch (first, key.Key)
        {
            case ('g', KeyCode.G):
                if (_workbench.Chrome.Focus == PaneFocus.FileTree)
                {
                    _workbench.Workspace.SelectFirst();
                }
                else if (_workbench.Chrome.Focus == PaneFocus.Editor && _workbench.Document.Buffer is { } buffer)
                {
                    buffer.MoveTo(TextPosition.Zero);
                    _workbench.Editor.ScrollPx = 0f;
                }
                else
                {
                    _workbench.Preview.ScrollPx = 0f;
                }

                _workbench.IsRepaintRequired = true;
                return true;

            case (' ', KeyCode.E):
                _workbench.Execute(new ViewCommand.ToggleTree());
                return true;

            case (' ', KeyCode.P):
                ViewMode nextSplit = _workbench.Appearance.ViewMode is ViewMode.SplitHorizontal or ViewMode.SplitVertical
                    ? ViewMode.Editor
                    : ViewMode.SplitHorizontal;
                _workbench.SetViewMode(nextSplit, insertMode: _workbench.Chrome.Mode == SessionMode.EditInsert);
                return true;

            case (' ', KeyCode.S):
                if (_workbench.Appearance.ViewMode is ViewMode.SplitHorizontal or ViewMode.SplitVertical)
                {
                    _workbench.SetViewMode(
                        _workbench.Appearance.ViewMode == ViewMode.SplitHorizontal ? ViewMode.SplitVertical : ViewMode.SplitHorizontal,
                        insertMode: _workbench.Chrome.Mode == SessionMode.EditInsert);
                }

                return true;

            case ('f', KeyCode.F):
                _workbench.OpenFileFinder();
                return true;

            case ('d', KeyCode.D) when _workbench.Chrome.Mode == SessionMode.EditNormal && _workbench.Document.Buffer is { } buffer:
                buffer.DeleteCurrentLine();
                _workbench.OnEditorMutated();
                return true;

            default:
                return false;
        }
    }

    private void StartChord(char prefix)
    {
        _pendingChord = prefix;
        _pendingChordTimestamp = _timeProvider.GetTimestamp();
    }
}
