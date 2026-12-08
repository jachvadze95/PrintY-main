namespace Contracts.PrintOrders.V1;

/// <summary>Values of <see cref="PrintJobStatusChanged.Status"/>. New values may be added within V1.</summary>
public static class PrintJobStatuses
{
    public const string Queued = nameof(Queued);
    public const string Slicing = nameof(Slicing);
    public const string Scheduled = nameof(Scheduled);
    public const string Printing = nameof(Printing);
    public const string Paused = nameof(Paused);
    public const string Printed = nameof(Printed);
    public const string Failed = nameof(Failed);
    public const string Cancelled = nameof(Cancelled);
}
