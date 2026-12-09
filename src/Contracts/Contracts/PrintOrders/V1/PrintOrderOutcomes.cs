namespace Contracts.PrintOrders.V1;

/// <summary>Values of <see cref="PrintOrderCompleted.Outcome"/>. New values may be added within V1.</summary>
public static class PrintOrderOutcomes
{
    public const string Succeeded = nameof(Succeeded);
    public const string PartiallyFailed = nameof(PartiallyFailed);
    public const string Failed = nameof(Failed);
}
