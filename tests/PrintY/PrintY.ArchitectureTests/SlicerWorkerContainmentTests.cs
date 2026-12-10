using System.Reflection;
using NetArchTest.Rules;

namespace PrintY.ArchitectureTests;

/// <summary>
/// Containment of the slicer's child processes (#201, architect's note): native calls live in one place, and only the
/// process adapter starts or inspects processes, because the Linux sweep kills every child of the worker.
/// </summary>
public sealed class SlicerWorkerContainmentTests
{
    private const string Processes = "PrintY.SlicerWorker.Processes";
    private const string Native = "PrintY.SlicerWorker.Processes.Native";
    private const BindingFlags AllMethods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    [Fact]
    public void Only_the_Native_namespace_declares_native_methods()
    {
        var violations = PInvokeTypes().Where(type => type.Namespace != Native).Select(type => type.FullName);

        Assert.Empty(violations);
    }

    [Fact]
    public void The_native_rule_finds_the_declared_native_methods()
    {
        var types = PInvokeTypes().Select(type => type.FullName).ToList();

        Assert.Contains("PrintY.SlicerWorker.Processes.Native.LinuxNative", types);
        Assert.Contains("PrintY.SlicerWorker.Processes.Native.WindowsNative", types);
    }

    [Fact]
    public void Only_the_Processes_namespace_depends_on_System_Diagnostics_Process()
    {
        var result = Types.InAssembly(SourceTree.Load("PrintY.SlicerWorker"))
            .That().DoNotResideInNamespaceStartingWith(Processes)
            .ShouldNot().HaveDependencyOn("System.Diagnostics.Process")
            .GetResult();

        Assert.True(result.IsSuccessful, SourceTree.Describe(result));
    }

    private static IEnumerable<Type> PInvokeTypes() =>
        SourceTree.Load("PrintY.SlicerWorker").GetTypes()
            .Where(type => type.GetMethods(AllMethods).Any(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl)));
}
