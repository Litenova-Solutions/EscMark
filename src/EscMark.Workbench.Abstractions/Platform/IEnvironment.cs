namespace EscMark.Workbench.Abstractions.Platform;

/// <summary>
/// Abstracts process environment lookups such as user profile paths and environment variables.
/// </summary>
public interface IEnvironment
{
    /// <summary>Returns the current user's profile or home directory path.</summary>
    string GetUserProfileDirectory();

    /// <summary>Returns the value of the named environment variable, or <see langword="null"/> if unset.</summary>
    /// <param name="name">Environment variable name.</param>
    string? GetEnvironmentVariable(string name);
}
