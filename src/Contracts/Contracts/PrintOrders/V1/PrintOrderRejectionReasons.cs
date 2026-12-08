namespace Contracts.PrintOrders.V1;

/// <summary>Values of <see cref="PrintOrderRejected.ReasonCode"/>. New values may be added within V1.</summary>
public static class PrintOrderRejectionReasons
{
    public const string QuoteNotFound = nameof(QuoteNotFound);
    /// <summary>The quote had already expired at <see cref="PrintOrderSubmitted.SubmittedAt"/>. A quote valid then is honoured.</summary>
    public const string QuoteExpired = nameof(QuoteExpired);
    public const string PoolAccessDenied = nameof(PoolAccessDenied);
    public const string FileUnavailable = nameof(FileUnavailable);
    public const string FileHashMismatch = nameof(FileHashMismatch);
    public const string FileUnprintable = nameof(FileUnprintable);
    public const string MaterialUnavailable = nameof(MaterialUnavailable);
    public const string CapacityUnavailable = nameof(CapacityUnavailable);
}
