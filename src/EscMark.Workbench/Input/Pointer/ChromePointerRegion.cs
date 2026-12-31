using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Views.Chrome;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Finding;
using EscMark.Workbench.Abstractions.Views.Layout;

namespace EscMark.Workbench.Input.Pointer;

/// <summary>
/// Unified pointer region covering modal dialogs, popups, menus, window controls, status bar buttons, and the Find Bar.
/// </summary>
internal sealed class ChromePointerRegion : IPointerRegion
{
    private readonly Workbench _workbench;

    public ChromePointerRegion(Workbench workbench)
    {
        ArgumentNullException.ThrowIfNull(workbench);
        _workbench = workbench;
    }

    public bool TryPointerDown(InputEvent.PointerDown down, out IActiveDrag? startedDrag)
    {
        startedDrag = null;

        if (_workbench.Dialogs.Overlay is ActiveOverlay.ImageViewer viewer)
        {
            ImageViewerLayout layout = _workbench.Dialogs.ComputeImageViewerLayout(viewer);
            if (layout.HitTestButton(down.X, down.Y) is { } btn)
            {
                HandleImageViewerButton(btn, down.Modifiers.HasFlag(KeyModifiers.Control));
                return true;
            }

            if (!layout.BoxRect.Contains(down.X, down.Y))
            {
                CloseImageViewer();
                return true;
            }

            if (layout.CanvasRect.Contains(down.X, down.Y))
            {
                if (down.ClickCount >= 2)
                {
                    _workbench.ToggleImageViewerFitOrActual(down.X, down.Y);
                    return true;
                }

                _workbench.Chrome.SetCursorShape(PointerCursor.Move);
                startedDrag = new ImagePanDrag(_workbench, down.X, down.Y);
                return true;
            }

            return true;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.About)
        {
            AboutDialogLayout about = _workbench.Dialogs.ComputeAboutLayout();
            if (about.CopyInfoButton.Contains(down.X, down.Y))
            {
                _workbench.CopyAboutInfo();
            }
            else if (about.CloseButton.Contains(down.X, down.Y) || !about.BoxRect.Contains(down.X, down.Y))
            {
                _workbench.Dialogs.Close();
                _workbench.UpdateHover(HoverState.Empty, PointerCursor.Arrow);
                _workbench.RefreshChrome();
                _workbench.IsRepaintRequired = true;
            }

            return true;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.UnsavedChanges unsaved)
        {
            UnsavedDialogLayout dlg = _workbench.Dialogs.ComputeUnsavedLayout();
            if (dlg.HitTestButton(down.X, down.Y) is { } choice)
            {
                _workbench.ResolveUnsavedChanges(unsaved, choice);
            }
            else if (!dlg.BoxRect.Contains(down.X, down.Y))
            {
                _workbench.ResolveUnsavedChanges(unsaved, UnsavedChangesChoice.Cancel);
            }

            return true;
        }

        if (_workbench.Chrome.IsPreviewWidthPopupOpen)
        {
            if (_workbench.Chrome.Composer.HitTestPreviewWidthItem(down.X, down.Y) is { } widthItem)
            {
                _workbench.Execute(widthItem.Entry.Command);
                return true;
            }

            _workbench.CloseMenusAndPopups();
            _workbench.RefreshChrome();
            return true;
        }

        if (_workbench.Chrome.IsAppearancePopupOpen)
        {
            if (_workbench.Chrome.Composer.HitTestAppearancePopupItem(down.X, down.Y) is { } appItem)
            {
                _workbench.Execute(appItem.Entry.Command);
                return true;
            }

            _workbench.CloseMenusAndPopups();
            _workbench.RefreshChrome();
            return true;
        }

        if (_workbench.Chrome.OpenMenuId is { } openMenu)
        {
            if (_workbench.Chrome.Composer.HitTestSubmenuItem(down.X, down.Y) is { } subItem)
            {
                _workbench.Execute(subItem.Entry.Command);
                return true;
            }

            if (_workbench.Chrome.Composer.HitTestDropdownItem(down.X, down.Y) is { } dropItem)
            {
                if (dropItem.Entry.HasSubmenu)
                {
                    _workbench.Chrome.OpenMenu(openMenu, dropItem.Index);
                    _workbench.RefreshChrome();
                    _workbench.IsRepaintRequired = true;
                    return true;
                }

                _workbench.Execute(dropItem.Entry.Command);
                return true;
            }

            if (_workbench.Chrome.Composer.HitTestMenuHeader(down.X, down.Y) is { } headerHit)
            {
                _workbench.Chrome.OpenMenu(headerHit == openMenu ? null : headerHit, null);
                _workbench.RefreshChrome();
                _workbench.IsRepaintRequired = true;
                return true;
            }

            _workbench.CloseMenusAndPopups();
            _workbench.RefreshChrome();
            return true;
        }

        if (_workbench.Chrome.Composer.HitTestWindowButton(down.X, down.Y) is { } winBtn)
        {
            _workbench.Execute(winBtn.Command);
            return true;
        }

        if (_workbench.Chrome.Composer.HitTestMenuHeader(down.X, down.Y) is { } clickedMenu)
        {
            _workbench.Dialogs.Close();
            _workbench.Chrome.OpenMenu(clickedMenu, null);
            _workbench.RefreshChrome();
            _workbench.IsRepaintRequired = true;
            return true;
        }

        if (_workbench.Layout.IsTopBarDraggablePoint(down.X, down.Y) && down.ClickCount >= 2)
        {
            _workbench.EmitEffect(new HostEffect.ToggleMaximizeWindow());
            return true;
        }

        if (_workbench.Chrome.Mode is not (SessionMode.Command or SessionMode.Search)
            && _workbench.Chrome.Composer.HitTestStatusButton(down.X, down.Y) is { } button)
        {
            _workbench.Execute(button.Command);
            return true;
        }

        if (_workbench.Dialogs.Overlay is not ActiveOverlay.None)
        {
            _workbench.Dialogs.Close();
            _workbench.RefreshChrome();
            _workbench.IsRepaintRequired = true;
            return true;
        }

        return TryHandleFindBarDown(down);
    }

    public bool TrySecondaryPointerDown(InputEvent.SecondaryPointerDown down)
    {
        if (_workbench.Dialogs.Overlay is not ActiveOverlay.None)
        {
            return false;
        }

        if (_workbench.Chrome.Mode is not (SessionMode.Command or SessionMode.Search)
            && _workbench.Chrome.Composer.HitTestStatusButton(down.X, down.Y) is { } statusBtn)
        {
            if (statusBtn.Command is ViewCommand.SetViewMode { Mode: ViewMode.Preview })
            {
                _workbench.Chrome.SetPreviewWidthPopupOpen(!_workbench.Chrome.IsPreviewWidthPopupOpen);
                _workbench.RefreshChrome();
                _workbench.IsRepaintRequired = true;
                return true;
            }

            if (statusBtn.Command is ThemeCommand.ToggleAppearancePopup)
            {
                _workbench.CloseMenusAndPopups();
                _workbench.Execute(new ThemeCommand.ToggleDarkLight());
                return true;
            }
        }

        if (_workbench.Chrome.IsPreviewWidthPopupOpen || _workbench.Chrome.IsAppearancePopupOpen)
        {
            _workbench.CloseMenusAndPopups();
            _workbench.RefreshChrome();
            return true;
        }

        return false;
    }

    public bool TryMiddlePointerDown(InputEvent.MiddlePointerDown down)
    {
        if (_workbench.Dialogs.Overlay is ActiveOverlay.ImageViewer viewer)
        {
            ImageViewerLayout layout = _workbench.Dialogs.ComputeImageViewerLayout(viewer);
            if (layout.HitTestButton(down.X, down.Y) == ImageViewerButton.OpenLink)
            {
                _workbench.OpenActiveImageViewerLink(openInNewWindow: true);
            }

            return true;
        }

        return _workbench.Dialogs.Overlay is not ActiveOverlay.None;
    }

    public bool TryResolveHover(int x, int y, out HoverState hover, out PointerCursor cursor)
    {
        if (_workbench.Dialogs.Overlay is ActiveOverlay.ImageViewer viewer)
        {
            ImageViewerLayout layout = _workbench.Dialogs.ComputeImageViewerLayout(viewer);
            ImageViewerButton? btn = layout.HitTestButton(x, y);
            cursor = btn is not null
                ? PointerCursor.Hand
                : layout.CanvasRect.Contains(x, y)
                    ? PointerCursor.Move
                    : PointerCursor.Arrow;
            hover = new HoverState { ImageViewerButton = btn };
            return true;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.About)
        {
            AboutDialogButton? btn = _workbench.Dialogs.ComputeAboutLayout().HitTestButton(x, y);
            cursor = btn is not null ? PointerCursor.Hand : PointerCursor.Arrow;
            hover = new HoverState { AboutButton = btn };
            return true;
        }

        if (_workbench.Dialogs.Overlay is ActiveOverlay.UnsavedChanges)
        {
            UnsavedChangesChoice? btn = _workbench.Dialogs.ComputeUnsavedLayout().HitTestButton(x, y);
            cursor = btn is not null ? PointerCursor.Hand : PointerCursor.Arrow;
            hover = new HoverState { UnsavedChoice = btn };
            return true;
        }

        MenuId? nextMenu = _workbench.Chrome.Composer.HitTestMenuHeader(x, y);
        PopupItem? nextDrop = _workbench.Chrome.OpenMenuId is not null ? _workbench.Chrome.Composer.HitTestDropdownItem(x, y) : null;
        PopupItem? nextSub = _workbench.Chrome.OpenMenuId is not null ? _workbench.Chrome.Composer.HitTestSubmenuItem(x, y) : null;
        PopupItem? nextWidth = _workbench.Chrome.IsPreviewWidthPopupOpen ? _workbench.Chrome.Composer.HitTestPreviewWidthItem(x, y) : null;
        PopupItem? nextApp = _workbench.Chrome.IsAppearancePopupOpen ? _workbench.Chrome.Composer.HitTestAppearancePopupItem(x, y) : null;
        ChromeButton? nextWinBtn = _workbench.Chrome.Composer.HitTestWindowButton(x, y);
        ChromeButton? nextBtn = _workbench.Chrome.Mode is not (SessionMode.Command or SessionMode.Search)
            ? _workbench.Chrome.Composer.HitTestStatusButton(x, y)
            : null;

        if (_workbench.Chrome.OpenMenuId is not null && nextMenu is { } switchMenu && switchMenu != _workbench.Chrome.OpenMenuId)
        {
            _workbench.Chrome.OpenMenu(switchMenu, null);
            nextDrop = null;
            nextSub = null;
            _workbench.RefreshChrome();
            _workbench.IsRepaintRequired = true;
        }

        if (_workbench.Chrome.OpenMenuId is { } activeMenu && nextDrop is not null)
        {
            int? desiredSubParent = nextDrop.Entry.HasSubmenu ? nextDrop.Index : null;
            if (desiredSubParent != _workbench.Chrome.OpenSubmenuParentIndex)
            {
                _workbench.Chrome.OpenMenu(activeMenu, desiredSubParent);
                nextSub = null;
                _workbench.RefreshChrome();
                _workbench.IsRepaintRequired = true;
            }
        }

        if (_workbench.FindBar.IsOpen)
        {
            FindBarLayout fb = _workbench.FindBar.ComputeLayout(_workbench.Layout, _workbench.Chrome.Focus, _workbench.Layout.DocumentHeaderHeightPx);
            if (fb.IsVisible && fb.BoxRect.Contains(x, y))
            {
                FindBarControl? ctrl = fb.HitTestControl(x, y);
                cursor = ctrl is FindBarControl.ReplaceInput
                    ? PointerCursor.TextBeam
                    : ctrl is not null
                        ? PointerCursor.Hand
                        : fb.InputRect.Contains(x, y)
                            ? PointerCursor.TextBeam
                            : PointerCursor.Arrow;
                hover = new HoverState { FindBarControl = ctrl };
                return true;
            }
        }

        if (nextMenu is not null || nextDrop is not null || nextSub is not null || nextWidth is not null || nextApp is not null || nextWinBtn is not null || nextBtn is not null)
        {
            hover = new HoverState
            {
                MenuId = nextMenu,
                DropdownItemIndex = nextDrop?.Index,
                SubmenuItemIndex = nextSub?.Index,
                PreviewWidthItemIndex = nextWidth?.Index,
                AppearancePopupItemIndex = nextApp?.Index,
                Button = nextBtn,
                WindowButton = nextWinBtn,
            };
            cursor = PointerCursor.Hand;
            return true;
        }

        hover = HoverState.Empty;
        cursor = PointerCursor.Arrow;
        return false;
    }

    private bool TryHandleFindBarDown(InputEvent.PointerDown down)
    {
        if (!_workbench.FindBar.IsOpen)
        {
            return false;
        }

        FindBarLayout fb = _workbench.FindBar.ComputeLayout(_workbench.Layout, _workbench.Chrome.Focus, _workbench.Layout.DocumentHeaderHeightPx);
        if (fb.IsVisible && fb.BoxRect.Contains(down.X, down.Y))
        {
            switch (fb.HitTestControl(down.X, down.Y))
            {
                case FindBarControl.Close:
                    _workbench.CloseFindBar();
                    break;

                case FindBarControl.CaseToggle:
                    _workbench.FindBar.ToggleMatchCase(_workbench.Document.Layout, _workbench.Document.Buffer);
                    _workbench.JumpToCurrentSearchMatch();
                    _workbench.FindBar.SetInputFocused(true);
                    break;

                case FindBarControl.Regex:
                    _workbench.FindBar.ToggleUseRegex(_workbench.Document.Layout, _workbench.Document.Buffer);
                    _workbench.JumpToCurrentSearchMatch();
                    _workbench.FindBar.SetInputFocused(true);
                    break;

                case FindBarControl.ReplaceToggle:
                    _workbench.FindBar.ToggleReplace();
                    if (_workbench.FindBar.IsReplaceOpen)
                    {
                        _workbench.FindBar.SetReplaceFocused(true);
                    }
                    else
                    {
                        _workbench.FindBar.SetInputFocused(true);
                    }

                    break;

                case FindBarControl.ReplaceInput:
                    _workbench.FindBar.SetReplaceFocused(true);
                    break;

                case FindBarControl.ReplaceOne:
                    _workbench.ReplaceCurrentMatch();
                    _workbench.FindBar.SetReplaceFocused(true);
                    break;

                case FindBarControl.ReplaceAll:
                    _workbench.ReplaceAllMatches();
                    _workbench.FindBar.SetReplaceFocused(true);
                    break;

                case FindBarControl.Previous:
                    _workbench.NavigateSearchMatch(forward: false);
                    _workbench.FindBar.SetInputFocused(true);
                    break;

                case FindBarControl.Next:
                    _workbench.NavigateSearchMatch(forward: true);
                    _workbench.FindBar.SetInputFocused(true);
                    break;

                default:
                    _workbench.FindBar.SetInputFocused(true);
                    break;
            }

            _workbench.RefreshChrome();
            _workbench.IsRepaintRequired = true;
            return true;
        }

        if (_workbench.FindBar.IsInputFocused || _workbench.FindBar.IsReplaceFocused)
        {
            _workbench.FindBar.SetInputFocused(false);
            _workbench.FindBar.SetReplaceFocused(false);
            _workbench.IsRepaintRequired = true;
        }

        return false;
    }

    private void HandleImageViewerButton(ImageViewerButton button, bool openInNewWindow)
    {
        switch (button)
        {
            case ImageViewerButton.Previous:
                _workbench.StepImageViewer(-1);
                break;

            case ImageViewerButton.Next:
                _workbench.StepImageViewer(1);
                break;

            case ImageViewerButton.ZoomOut:
                _workbench.ZoomImageViewer(0.8f);
                break;

            case ImageViewerButton.ZoomIn:
                _workbench.ZoomImageViewer(1.25f);
                break;

            case ImageViewerButton.Fit:
                _workbench.FitImageViewer();
                break;

            case ImageViewerButton.ActualSize:
                _workbench.SetImageViewerActualSize();
                break;

            case ImageViewerButton.OpenLink:
                _workbench.OpenActiveImageViewerLink(openInNewWindow);
                break;

            case ImageViewerButton.Close:
                CloseImageViewer();
                break;
        }
    }

    private void CloseImageViewer()
    {
        _workbench.Dialogs.Close();
        _workbench.UpdateHover(HoverState.Empty, PointerCursor.Arrow);
        _workbench.RefreshChrome();
        _workbench.IsRepaintRequired = true;
    }
}
