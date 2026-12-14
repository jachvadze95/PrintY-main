namespace Accounts.Application.Identity;

/// <summary>The identity provider could not be reached or failed with a server error; the caller may retry later.</summary>
public sealed class IdentityProviderUnavailableException : Exception
{
    public IdentityProviderUnavailableException()
        : base("The identity provider is unavailable.")
    {
    }

    public IdentityProviderUnavailableException(string message)
        : base(message)
    {
    }

    public IdentityProviderUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
