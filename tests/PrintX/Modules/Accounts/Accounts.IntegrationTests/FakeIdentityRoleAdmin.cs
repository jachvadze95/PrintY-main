using System.Collections.Concurrent;
using Accounts.Application.Identity;
using Accounts.Domain;
using BuildingBlocks.Domain.Results;

namespace Accounts.IntegrationTests;

/// <summary>In-memory <see cref="IIdentityRoleAdmin"/>: remembers the roles it gave, can be told to fail.</summary>
public sealed class FakeIdentityRoleAdmin : IIdentityRoleAdmin
{
    private readonly ConcurrentDictionary<(string Subject, string Role), int> _assigned = new();
    private readonly ConcurrentDictionary<string, bool> _unknownUsers = new();

    private readonly ConcurrentDictionary<string, bool> _outageUsers = new();

    /// <summary>Makes every call for the user throw as an unreachable identity provider does. Per user: tests run in parallel.</summary>
    public void FailFor(Guid subject) => _outageUsers[subject.ToString()] = true;

    /// <summary>How many calls gave the role to the user (a repeat is a call too).</summary>
    public int Calls(Guid subject, string role) => _assigned.GetValueOrDefault((subject.ToString(), role));

    public bool Has(Guid subject, string role) => Calls(subject, role) > 0;

    public void ForgetUser(Guid subject) => _unknownUsers[subject.ToString()] = true;

    public Task<Result> AssignRealmRoleAsync(string subject, string role, CancellationToken cancellationToken)
    {
        if (_outageUsers.ContainsKey(subject))
        {
            throw new IdentityProviderUnavailableException();
        }

        if (_unknownUsers.ContainsKey(subject))
        {
            return Task.FromResult<Result>(AccountsErrors.UserNotFound);
        }

        _assigned.AddOrUpdate((subject, role), 1, (_, count) => count + 1);
        return Task.FromResult(Result.Success());
    }
}
