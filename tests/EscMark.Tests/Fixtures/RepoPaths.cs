namespace EscMark.Tests.Fixtures;

internal static class RepoPaths
{
    public static string Root { get; } = FindRepositoryRoot();

    public static string KitchenSinkPath => Path.Combine(Root, "samples", "kitchen-sink.md");

    public static string ReadmePath => Path.Combine(Root, "README.md");

    public static string GoldensDirectory => Path.Combine(Root, "tests", "EscMark.Tests", "Goldens");

    public static string VisualArtifactsDirectory => Path.Combine(Root, "tests", "EscMark.Tests", "TestArtifacts");

    public static string? FindPublishedBinary()
    {
        string? envOverride = Environment.GetEnvironmentVariable("ESCMARK_TEST_BINARY");
        if (!string.IsNullOrWhiteSpace(envOverride) && File.Exists(envOverride))
        {
            return envOverride;
        }

        string[] candidates =
        [
            Path.Combine(Root, "publish", "linux-x64", "escmark"),
            Path.Combine(Root, "publish", "linux-arm64", "escmark"),
            Path.Combine(Root, "src", "EscMark.Linux", "bin", "Release", "net11.0", "linux-x64", "publish", "escmark"),
            Path.Combine(Root, "src", "EscMark.Linux", "bin", "Release", "net11.0", "escmark"),
        ];

        for (int i = 0; i < candidates.Length; i++)
        {
            if (File.Exists(candidates[i]))
            {
                return candidates[i];
            }
        }

        return null;
    }

    private static string FindRepositoryRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "EscMark.slnx")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new DirectoryNotFoundException("Unable to locate EscMark.slnx from test assembly directory.");
    }
}
