using BuildingBlocks.Infrastructure.Hosting;

namespace PrintY.Api;

/// <summary>The PrintY modules this host runs (.claude/skills/add-module/SKILL.md, step 5). Fleet arrives in #83.</summary>
public static class PrintYModules
{
    /// <summary>The PrintY database (ADR 0003), referenced from the AppHost as <c>printy-db</c>.</summary>
    public const string ConnectionName = "printy-db";

    public static IReadOnlyList<IModule> All { get; } = [];
}
