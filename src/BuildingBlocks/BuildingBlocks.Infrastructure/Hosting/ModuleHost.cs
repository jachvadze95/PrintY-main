using System.Reflection;
using BuildingBlocks.Infrastructure.Messaging;

namespace BuildingBlocks.Infrastructure.Hosting;

/// <summary>What differs between the product API hosts; everything else is <see cref="ModuleHostExtensions"/>.</summary>
/// <param name="Audience">The API's Keycloak audience (<c>KeycloakAudiences</c>).</param>
/// <param name="ConnectionName">The product database's connection string name, for example <c>printy-db</c>.</param>
/// <param name="HostAssembly">The host's own assembly, added to the module pipeline.</param>
/// <param name="Modules">The host's module list.</param>
/// <param name="IntegrationEvents">
/// The <c>src/Contracts</c> events the host carries (<c>AddIntegrationEvents</c>): their Wolverine names and
/// <c>IntegrationJson</c>. Each product host passes every <c>IIntegrationEvent</c> in Contracts.
/// </param>
/// <param name="Broker">
/// The host's side of the RabbitMQ topology (ADR 0016), which carries its <paramref name="IntegrationEvents"/> between
/// the products. Needs the <c>rabbitmq</c> connection string. Without it, events stay on local queues.
/// </param>
public sealed record ModuleHost(
    string Audience,
    string ConnectionName,
    Assembly HostAssembly,
    IReadOnlyList<IModule> Modules,
    IReadOnlyList<Type>? IntegrationEvents = null,
    IntegrationEventBroker? Broker = null);

/// <summary>The module list a built host was configured with, registered in DI for the host guard test.</summary>
public sealed class ModuleCatalog(IReadOnlyList<IModule> modules)
{
    public IReadOnlyList<IModule> Modules { get; } = modules;
}
