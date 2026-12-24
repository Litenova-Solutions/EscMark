using EscMark.Workbench.Abstractions.Platform;

namespace EscMark.Workbench.Platform;

/// <summary>
/// Default <see cref="IEnvironment"/> implementation reading from the current process environment.
/// </summary>
internal sealed class LocalEnvironment : IEnvironment
{
    /// <summary>Shared local environment instance for composition roots.</summary>
    internal static LocalEnvironment Default { get; } = new();

    /// <inheritdoc/>
    public string GetUserProfileDirectory()
        => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <inheritdoc/>
    public string? GetEnvironmentVariable(string name)
        => Environment.GetEnvironmentVariable(name);
}
