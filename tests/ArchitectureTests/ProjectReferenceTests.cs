using System.Xml.Linq;

namespace ArchitectureTests;

/// <summary>
/// Production code never references test code (for example <c>BuildingBlocks.Testing</c> and its in-memory token issuer).
/// Read from the project files, because a project reference that no code uses is invisible to NetArchTest.
/// </summary>
public sealed class ProjectReferenceTests
{
    private static readonly string _repositoryRoot = FindRepositoryRoot();
    private static readonly string _srcDirectory = Path.Combine(_repositoryRoot, "src") + Path.DirectorySeparatorChar;
    private static readonly string _testsDirectory = Path.Combine(_repositoryRoot, "tests") + Path.DirectorySeparatorChar;

    [Fact]
    public void Src_projects_are_found()
    {
        var projects = SrcProjects().Select(Path.GetFileName);

        Assert.Contains("BuildingBlocks.Infrastructure.csproj", projects);
    }

    [Fact]
    public void Src_projects_do_not_reference_projects_under_tests()
    {
        var violations = SrcProjects()
            .SelectMany(project => ProjectReferences(project).Select(reference => (project, reference)))
            .Where(pair => pair.reference.StartsWith(_testsDirectory, StringComparison.OrdinalIgnoreCase))
            .Select(pair => $"{Path.GetRelativePath(_repositoryRoot, pair.project)} -> {Path.GetRelativePath(_repositoryRoot, pair.reference)}")
            .ToList();

        Assert.True(violations.Count == 0, "src projects reference test projects:\n" + string.Join('\n', violations));
    }

    private static IEnumerable<string> SrcProjects() =>
        Directory.EnumerateFiles(_srcDirectory, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static IEnumerable<string> ProjectReferences(string projectPath)
    {
        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        return XDocument.Load(projectPath)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .OfType<string>()
            .Select(include => Path.GetFullPath(Path.Combine(
                projectDirectory, include.Replace('\\', Path.DirectorySeparatorChar))));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PrintVerse.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("PrintVerse.slnx not found above the test output directory.");
    }
}
