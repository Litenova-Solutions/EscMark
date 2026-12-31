using EscMark.Linux.Abstractions;
using EscMark.Workbench.Abstractions.Input;

namespace EscMark.Linux.Windowing;

/// <summary>
/// Executes drained <see cref="HostEffect"/> commands against an <see cref="IWindowHost"/> with zero raw delegate callbacks.
/// </summary>
internal sealed class HostEffectExecutor : IHostEffectExecutor
{
    /// <inheritdoc />
    public bool Execute(IReadOnlyList<HostEffect> effects, IWindowHost host)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(host);

        bool shouldQuit = false;
        for (int i = 0; i < effects.Count; i++)
        {
            switch (effects[i])
            {
                case HostEffect.Quit:
                    shouldQuit = true;
                    break;

                case HostEffect.SetWindowTitle title:
                    host.SetTitle(title.Title);
                    break;

                case HostEffect.CopyToClipboard copy:
                    host.SetClipboardText(copy.Text);
                    break;

                case HostEffect.RequestPaste:
                    string? text = host.GetClipboardText();
                    if (!string.IsNullOrEmpty(text))
                    {
                        host.DispatchPaste(text);
                    }
                    else
                    {
                        byte[]? pngBytes = host.GetClipboardPng();
                        if (pngBytes is { Length: > 0 })
                        {
                            host.DispatchImagePaste(pngBytes);
                        }
                    }

                    break;

                case HostEffect.OpenUrl openUrl:
                    host.OpenExternalUrl(openUrl.Url);
                    break;

                case HostEffect.OpenInNewWindow openNewWindow:
                    host.OpenFileInNewWindow(openNewWindow.FilePath);
                    break;

                case HostEffect.ChangeTheme themeChange:
                    host.SetPalette(themeChange.Palette);
                    break;

                case HostEffect.AdjustZoom zoom:
                    if (zoom.DeltaPoints == 0)
                    {
                        host.ResetFontSize();
                    }
                    else
                    {
                        host.AdjustFontSize(zoom.DeltaPoints);
                    }

                    break;

                case HostEffect.MinimizeWindow:
                    host.Minimize();
                    break;

                case HostEffect.ToggleMaximizeWindow:
                    host.ToggleMaximize();
                    break;

                case HostEffect.SetNativeWindowFrame nativeFrame:
                    host.SetNativeWindowFrame(nativeFrame.UseNativeFrame);
                    break;

                case HostEffect.PersistSettings:
                    host.PersistSettings();
                    break;

                case HostEffect.RequestOpenFileDialog openFile:
                    host.RequestOpenFileDialog(openFile.InitialDirectory);
                    break;

                case HostEffect.RequestOpenFolderDialog openFolder:
                    host.RequestOpenFolderDialog(openFolder.InitialDirectory);
                    break;

                case HostEffect.RequestSaveFileDialog saveFile:
                    host.RequestSaveFileDialog(saveFile.InitialDirectory, saveFile.SuggestedFileName, saveFile.ExportFormat);
                    break;

                case HostEffect.ExportDocument export:
                    host.ExportDocument(export.Format, export.OutputPath, export.Title, export.IsDarkTheme);
                    break;
            }
        }

        return !shouldQuit;
    }
}
