namespace EscMark.Workbench.Abstractions.Settings;

/// <summary>
/// Loads and persists <see cref="WorkbenchSettings"/> across application sessions.
/// </summary>
public interface ISettingsStore
{
    /// <summary>Resolved path to the persisted settings file.</summary>
    string SettingsFilePath { get; }

    /// <summary>Loads persisted settings, returning <see cref="WorkbenchSettings.Default"/> if absent or unreadable.</summary>
    WorkbenchSettings Load();

    /// <summary>Persists <paramref name="settings"/> to storage.</summary>
    void Save(WorkbenchSettings settings);
}
