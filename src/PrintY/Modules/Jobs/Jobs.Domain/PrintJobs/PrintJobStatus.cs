namespace Jobs.Domain.PrintJobs;

/// <summary>
/// Where a print job is in its life. Every member name equals the constant of the same name in
/// <c>Contracts.PrintOrders.V1.PrintJobStatuses</c> (ADR 0016): the column and the API carry the name, never the number,
/// so reordering is harmless. A new contract status is added here and there in the same PR. Transitions come with Y3 (#26).
/// </summary>
public enum PrintJobStatus
{
    Queued,
    Slicing,
    Scheduled,
    Printing,
    Paused,
    Printed,
    Failed,
    Cancelled,
}
