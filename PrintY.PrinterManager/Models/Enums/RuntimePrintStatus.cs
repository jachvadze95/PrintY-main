namespace PrintY.PrinterManager.Models.Enums
{
    public enum RuntimePrintStatus
    {
        Idle = 0,
        Pending,
        Printing,
        Paused,
        Finished,
        Failed
    }
}
