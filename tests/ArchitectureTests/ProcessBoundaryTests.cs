using System.Reflection;
using NetArchTest.Rules;

namespace ArchitectureTests;

/// <summary>
/// Only PrintY.SlicerWorker starts external processes (docs/standards/security.md, "Processes"; ADR 0011). Second
/// check next to build/BannedSymbols.txt, which bans argument strings everywhere.
/// </summary>
public sealed class ProcessBoundaryTests
{
    private const string ProcessNamespaceTypes = "System.Diagnostics.Process";

    public static TheoryData<string> AssembliesThatMustNotStartProcesses =>
    [
        BuildingBlocks.Domain.AssemblyReference.Assembly.GetName().Name!,
        BuildingBlocks.Application.AssemblyReference.Assembly.GetName().Name!,
        BuildingBlocks.Infrastructure.AssemblyReference.Assembly.GetName().Name!,
        Contracts.AssemblyReference.Assembly.GetName().Name!,
        typeof(ServiceDefaults.ServiceDefaultsExtensions).Assembly.GetName().Name!,
    ];

    [Theory]
    [MemberData(nameof(AssembliesThatMustNotStartProcesses))]
    public void Only_the_slicer_worker_depends_on_System_Diagnostics_Process(string assemblyName)
    {
        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .ShouldNot()
            .HaveDependencyOn(ProcessNamespaceTypes)
            .GetResult();

        Assert.True(result.IsSuccessful, "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void The_rule_detects_the_slicer_workers_use_of_Process()
    {
        var types = Types.InAssembly(typeof(PrintY.SlicerWorker.Processes.ProcessRunner).Assembly)
            .That()
            .HaveDependencyOn(ProcessNamespaceTypes)
            .GetTypes();

        Assert.Contains(types, type => type == typeof(PrintY.SlicerWorker.Processes.ProcessRunner));
    }
}
