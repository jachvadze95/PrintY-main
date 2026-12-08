namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Marks a message that only an authenticated caller may send. With roles, the caller needs at least one
/// of them (roles from ADR 0004). Resource ownership is still checked in the handler (docs/standards/security.md).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class RequiresAuthorizationAttribute(params string[] roles) : Attribute
{
    public IReadOnlyList<string> Roles { get; } = roles;
}
