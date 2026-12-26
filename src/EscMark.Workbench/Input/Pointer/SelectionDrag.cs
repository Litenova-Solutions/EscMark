using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Document;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>Drag strategy for editor linear/box selections and preview text selections (with link click on non-drag release).</summary>
internal sealed class SelectionDrag : IActiveDrag
{
    private readonly Workbench _workbench;
    private readonly SelectionKind _kind;
    private readonly Func<int, int, TextPosition> _hitTest;
    private readonly Func<int, int, string?>? _hitTestPreviewLink;
    private readonly int _downX;
    private readonly int _downY;
    private readonly bool _openLinkInNewWindow;
    private bool _moved;

    private SelectionDrag(
        Workbench workbench,
        SelectionKind kind,
        int downX,
        int downY,
        Func<int, int, TextPosition> hitTest,
        Func<int, int, string?>? hitTestPreviewLink = null,
        bool openLinkInNewWindow = false)
    {
        _workbench = workbench;
        _kind = kind;
        _downX = downX;
        _downY = downY;
        _hitTest = hitTest;
        _hitTestPreviewLink = hitTestPreviewLink;
        _openLinkInNewWindow = openLinkInNewWindow;
    }

    public static SelectionDrag EditorLinear(Workbench workbench, int x, int y, Func<int, int, TextPosition> hitTest)
        => new(workbench, SelectionKind.EditorLinear, x, y, hitTest);

    public static SelectionDrag EditorBox(Workbench workbench, int x, int y, Func<int, int, TextPosition> hitTest)
        => new(workbench, SelectionKind.EditorBox, x, y, hitTest);

    public static SelectionDrag Preview(
        Workbench workbench,
        int x,
        int y,
        Func<int, int, TextPosition> hitTest,
        Func<int, int, string?> hitTestPreviewLink,
        bool openLinkInNewWindow = false)
        => new(workbench, SelectionKind.Preview, x, y, hitTest, hitTestPreviewLink, openLinkInNewWindow);

    public void OnMove(int x, int y)
    {
        if (Math.Abs(x - _downX) > 3 || Math.Abs(y - _downY) > 3)
        {
            _moved = true;
        }

        if (_kind == SelectionKind.Preview)
        {
            if (_workbench.Preview.Selection.Selection is { } prevSel)
            {
                TextPosition active = _hitTest(x, y);
                if (active != prevSel.Active)
                {
                    _workbench.Preview.Selection.Selection = prevSel with { Active = active };
                    _workbench.SyncPreviewSelectionToEditor(revealInEditor: true);
                    _workbench.IsRepaintRequired = true;
                }
            }

            return;
        }

        if (_workbench.Document.Buffer is { } buffer)
        {
            TextPosition active = _hitTest(x, y);
            SelectionMode mode = _kind == SelectionKind.EditorBox ? SelectionMode.Box : SelectionMode.Linear;
            buffer.MoveTo(active, mode);
            _workbench.Editor.EnsureCursorVisible();
            _workbench.SyncEditorFocusToPreview();
            _workbench.Chrome.SetCursorShape(PointerCursor.TextBeam);
            _workbench.IsRepaintRequired = true;
        }
    }

    public void OnUp(int x, int y)
    {
        if (_kind == SelectionKind.Preview && !_moved && _workbench.Layout.PreviewRect.Contains(x, y))
        {
            _workbench.Preview.Selection.Clear();
            _workbench.SyncPreviewSelectionToEditor();
            if (_hitTestPreviewLink?.Invoke(x, y) is { } link)
            {
                _workbench.ActivateLink(link, _openLinkInNewWindow);
            }

            _workbench.IsRepaintRequired = true;
        }
    }

    private enum SelectionKind : byte
    {
        Preview,
        EditorLinear,
        EditorBox,
    }
}
