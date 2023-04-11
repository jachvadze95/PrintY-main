using System.Diagnostics;
using PrintY.PrinterManager.Infrastructure.Interfaces;

namespace PrintY.PrinterManager.Infrastructure.Services
{
    public class SlicerService : ISlicerService
    {
        private readonly string _prusaslicerPath;

        public SlicerService(string prusaSlicerPath)
        {
            if (string.IsNullOrWhiteSpace(prusaSlicerPath) || !File.Exists(prusaSlicerPath))
            {
                throw new ArgumentException("Invalid PrusaSlicer path.");
            }

            _prusaslicerPath = prusaSlicerPath;
        }

        public async Task Execute(PrusaSlicerCommand command, CancellationToken cancellationToken = default)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            var commandString = command.BuildCommand();
            await RunSlicer(commandString, cancellationToken);
        }

        private async Task RunSlicer(string command, CancellationToken cancellationToken = default)
        {

            using (Process slicerProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = _prusaslicerPath,
                    Arguments = command,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            })
            {
                slicerProcess.Start();
                string outputLog = await slicerProcess.StandardOutput.ReadToEndAsync(cancellationToken);
                await slicerProcess.WaitForExitAsync(cancellationToken);

                Console.WriteLine(outputLog);
            }
        }
    }

    public class PrusaSlicerCommand
    {
        public string? InputFilePath { get; set; }
        public string? OutputFilePath { get; set; }
        public string? ConfigFilePath { get; set; }
        public string? Action { get; set; }
        public string? TransformOption { get; set; }
        public string? OtherOption { get; set; }

        //TODO Implement All Options 
        public string BuildCommand()
        {
            if (string.IsNullOrEmpty(InputFilePath) || string.IsNullOrEmpty(OutputFilePath) || string.IsNullOrEmpty(ConfigFilePath))
            {
                throw new InvalidOperationException("Input, output, and config file paths must be set.");
            }

            var command = $"--load \"{ConfigFilePath}\" --output \"{OutputFilePath}\"";

            if (!string.IsNullOrEmpty(Action))
            {
                command += $" {Action}";
            }

            if (!string.IsNullOrEmpty(TransformOption))
            {
                command += $" {TransformOption}";
            }

            if (!string.IsNullOrEmpty(OtherOption))
            {
                command += $" {OtherOption}";
            }

            command += $" \"{InputFilePath}\"";
            return command;
        }
    }
}
