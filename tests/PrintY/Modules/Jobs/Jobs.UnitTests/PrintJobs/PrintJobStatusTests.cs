using Jobs.Domain.PrintJobs;

namespace Jobs.UnitTests.PrintJobs;

public sealed class PrintJobStatusTests
{
    /// <summary>
    /// The names equal the constants of <c>Contracts.PrintOrders.V1.PrintJobStatuses</c> (ADR 0016); the status is stored and
    /// returned by name. A new contract status is added to the enum, to this list and to the contract in the same PR.
    /// </summary>
    [Fact]
    public void The_names_are_the_ones_of_the_print_order_contract()
    {
        Assert.Equal(
            ["Queued", "Slicing", "Scheduled", "Printing", "Paused", "Printed", "Failed", "Cancelled"],
            Enum.GetNames<PrintJobStatus>());
    }

    [Fact]
    public void A_status_name_fits_the_column()
    {
        Assert.All(Enum.GetNames<PrintJobStatus>(), name => Assert.True(name.Length <= 16));
    }
}
