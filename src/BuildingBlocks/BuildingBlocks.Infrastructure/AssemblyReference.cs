using System.Reflection;

namespace BuildingBlocks.Infrastructure;

/// <summary>Stable handle to this assembly for DI scanning and architecture tests.</summary>
public static class AssemblyReference
{
    public static Assembly Assembly { get; } = typeof(AssemblyReference).Assembly;
}
