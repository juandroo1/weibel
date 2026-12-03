using System.Xml.Linq;

namespace Weibel.Architecture.Tests;

/// <summary>Locates the repository root and reads its project and configuration files.</summary>
internal static class Repository
{
    public static DirectoryInfo Root { get; } = FindRoot();

    public static string PathOf(string relativePath) => Path.Combine(Root.FullName, relativePath);

    public static string ReadText(string relativePath) => File.ReadAllText(PathOf(relativePath));

    public static XDocument ReadXml(string relativePath) => XDocument.Load(PathOf(relativePath));

    /// <summary>All project files below src/ and tests/, relative and with forward slashes.</summary>
    public static IReadOnlyList<string> ProjectFiles() =>
        new[] { "samples", "src", "tests" }
            .SelectMany(folder => Directory.EnumerateFiles(PathOf(folder), "*.csproj", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(Root.FullName, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Names of the Weibel projects a project references directly.</summary>
    public static IReadOnlySet<string> ProjectReferences(string projectName) =>
        ReadXml($"src/{projectName}/{projectName}.csproj")
            .Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToHashSet(StringComparer.Ordinal);

    private static DirectoryInfo FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Weibel.slnx")))
            {
                return directory;
            }
        }

        throw new InvalidOperationException("Repository root with Weibel.slnx not found.");
    }
}
