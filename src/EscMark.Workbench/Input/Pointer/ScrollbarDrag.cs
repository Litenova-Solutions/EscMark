using EscMark.Markdown.Abstractions.Layout;
using EscMark.Markdown.Abstractions.Tables;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>Drag strategy for vertical pane scrollbars, horizontal code-block scrollbars, and horizontal editor table scrollbars.</summary>
internal sealed class ScrollbarDrag : IActiveDrag
{
    private readonly Workbench _workbench;
    private readonly PaneFocus? _pane;
    private readonly CodeBlockId? _codeBlockId;
    private readonly EditorTableId? _editorTableId;

    private ScrollbarDrag(Workbench workbench, PaneFocus? pane, CodeBlockId? codeBlockId, EditorTableId? editorTableId)
    {
        _workbench = workbench;
        _pane = pane;
        _codeBlockId = codeBlockId;
        _editorTableId = editorTableId;
    }

    public static ScrollbarDrag Vertical(Workbench workbench, PaneFocus pane) => new(workbench, pane, null, null);

    public static ScrollbarDrag CodeBlock(Workbench workbench, CodeBlockId blockId) => new(workbench, null, blockId, null);

    public static ScrollbarDrag EditorTable(Workbench workbench, EditorTableId tableId) => new(workbench, null, null, tableId);

    public void OnMove(int x, int y)
    {
        if (_codeBlockId is { } blockId)
        {
            if (_workbench.Document.Layout.FindCodeBlock(blockId) is { } block
                && _workbench.Preview.UpdateCodeBlockScrollbarDrag(block, x))
            {
                _workbench.IsRepaintRequired = true;
            }

            _workbench.Chrome.SetCursorShape(PointerCursor.Arrow);
            return;
        }

        if (_editorTableId is { } tableId)
        {
            if (_workbench.Editor.FindTable(tableId) is { } table
                && _workbench.Editor.UpdateTableScrollbarDrag(table, x))
            {
                _workbench.IsRepaintRequired = true;
            }

            _workbench.Chrome.SetCursorShape(PointerCursor.Arrow);
            return;
        }

        bool moved = _pane switch
        {
            PaneFocus.Preview => _workbench.Preview.UpdateScrollbarDrag(y),
            PaneFocus.Editor => _workbench.Editor.UpdateScrollbarDrag(y),
            PaneFocus.FileTree => _workbench.Workspace.UpdateScrollbarDrag(y),
            _ => false,
        };

        if (moved)
        {
            if (_pane == PaneFocus.Editor && _workbench.Appearance.SyncScroll)
            {
                _workbench.ScrollSync.SyncPreviewToEditor();
            }
            else if (_pane == PaneFocus.Preview && _workbench.Appearance.SyncScroll)
            {
                _workbench.ScrollSync.SyncEditorToPreview();
            }

            _workbench.Chrome.SetCursorShape(PointerCursor.Arrow);
            _workbench.IsRepaintRequired = true;
        }
    }

    public void OnUp(int x, int y)
    {
        if (_codeBlockId is not null)
        {
            _workbench.Preview.CodeBlocks.EndScrollbarDrag();
        }
        else if (_editorTableId is not null)
        {
            _workbench.Editor.EndTableScrollbarDrag();
        }
        else
        {
            switch (_pane)
            {
                case PaneFocus.Preview: _workbench.Preview.EndScrollbarDrag(); break;
                case PaneFocus.Editor: _workbench.Editor.EndScrollbarDrag(); break;
                case PaneFocus.FileTree: _workbench.Workspace.EndScrollbarDrag(); break;
            }
        }

        _workbench.IsRepaintRequired = true;
    }
}
