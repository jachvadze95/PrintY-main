using BuildingBlocks.Infrastructure.Hosting;

namespace PrintX.Api;

/// <summary>The PrintX modules this host runs (.claude/skills/add-module/SKILL.md, step 5). The first modules arrive in #89.</summary>
public static class PrintXModules
{
    /// <summary>The PrintX database (ADR 0003), referenced from the AppHost as <c>printx-db</c>.</summary>
    public const string ConnectionName = "printx-db";

    public static IReadOnlyList<IModule> All { get; } = [];
}
