using Accounts.Infrastructure;
using Billing.Infrastructure;
using BuildingBlocks.Infrastructure.Hosting;
using Catalog.Infrastructure;
using Generation.Infrastructure;
using Marketplace.Infrastructure;
using Orders.Infrastructure;

namespace PrintX.Api;

/// <summary>The PrintX modules this host runs (.claude/skills/add-module/SKILL.md, step 5; src/PrintX/CLAUDE.md).</summary>
public static class PrintXModules
{
    /// <summary>The PrintX database (ADR 0003), referenced from the AppHost as <c>printx-db</c>.</summary>
    public const string ConnectionName = "printx-db";

    public static IReadOnlyList<IModule> All { get; } =
    [
        new AccountsModule(),
        new CatalogModule(),
        new GenerationModule(),
        new MarketplaceModule(),
        new OrdersModule(),
        new BillingModule(),
    ];
}
