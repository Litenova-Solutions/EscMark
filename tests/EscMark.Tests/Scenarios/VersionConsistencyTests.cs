using System.Xml.Linq;
using EscMark.Tests.Fixtures;
using EscMark.Workbench.Abstractions;
using EscMark.Workbench.Abstractions.Commands;
using EscMark.Workbench.Abstractions.Input;
using EscMark.Workbench.Abstractions.Settings;
using EscMark.Workbench.Abstractions.Views.Dialogs;
using EscMark.Workbench.Abstractions.Views.Layout;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class VersionConsistencyTests
{
    public static string ReadDirectoryBuildPropsVersion()
    {
        string propsPath = Path.Combine(RepoPaths.Root, "Directory.Build.props");
        XDocument doc = XDocument.Load(propsPath);
        string? version = doc.Descendants("Version").FirstOrDefault()?.Value.Trim();
        Assert.False(string.IsNullOrWhiteSpace(version), "Directory.Build.props must define a non-empty <Version>.");
        return version;
    }

    [Fact]
    public void AppMetadataAboutDialogAndChangelogMatchDirectoryBuildPropsVersion()
    {
        string expectedVersion = ReadDirectoryBuildPropsVersion();

        // Runtime AppMetadata must resolve from assembly attributes, never a stale fallback.
        Assert.Equal(expectedVersion, AppMetadata.Current.Version);
        Assert.NotEqual("0.0.0-dev", AppMetadata.Current.Version);

        // About dialog Copy Info summary must report the exact same version.
        using var session = new WorkbenchTestSession(RepoPaths.KitchenSinkPath, ViewMode.Preview, showFileTree: false);
        IWorkbench wb = session.Workbench;
        wb.Execute(new DialogCommand.ShowAbout());
        Assert.IsType<ActiveOverlay.About>(wb.Dialogs.Overlay);

        AboutDialogLayout aboutLayout = wb.Dialogs.ComputeAboutLayout();
        PaneRect copyBtn = aboutLayout.CopyInfoButton;
        wb.DrainEffects();
        session.Click(copyBtn.X + (copyBtn.Width / 2), copyBtn.Y + (copyBtn.Height / 2));

        HostEffect.CopyToClipboard? clip = wb.DrainEffects().OfType<HostEffect.CopyToClipboard>().LastOrDefault();
        Assert.NotNull(clip);
        Assert.StartsWith($"EscMark {expectedVersion}\n", clip.Text, StringComparison.Ordinal);

        // For non-prerelease versions, CHANGELOG.md must contain a matching release heading.
        if (!expectedVersion.Contains('-'))
        {
            string changelog = File.ReadAllText(Path.Combine(RepoPaths.Root, "CHANGELOG.md"));
            Assert.Contains($"## [{expectedVersion}]", changelog, StringComparison.Ordinal);
        }
    }
}
