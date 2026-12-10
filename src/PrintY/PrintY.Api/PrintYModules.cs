using BuildingBlocks.Infrastructure.Hosting;
using Fleet.Infrastructure;
using Jobs.Infrastructure;
using Materials.Infrastructure;

namespace PrintY.Api;

/// <summary>The PrintY modules this host runs (.claude/skills/add-module/SKILL.md, step 5).</summary>
public static class PrintYModules
{
    /// <summary>The PrintY database (ADR 0003), referenced from the AppHost as <c>printy-db</c>.</summary>
    public const string ConnectionName = "printy-db";

    public static IReadOnlyList<IModule> All { get; } = [new FleetModule(), new MaterialsModule(), new JobsModule()];
}
