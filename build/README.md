# build

Shared MSBuild props/targets and custom analyzers that outgrow the root `Directory.Build.props`.
CI scripts live in `.github/workflows`.

- `BannedSymbols.txt`: APIs banned in every project under `src/` and `tests/` (BannedApiAnalyzers, RS0030, which fails the build under `-warnaserror`). Today it bans every API that starts a process from one command-line string (`ProcessStartInfo.Arguments`, `ProcessStartInfo(string, string)`, `Process.Start(string, string)`, the five-parameter `Process.Start` with an `arguments` string, and `Microsoft.VisualBasic.Interaction.Shell`), so external tools are started with `ProcessStartInfo.ArgumentList` only. When adding a line, prove it fires with a throwaway probe: a symbol ID that matches nothing is silently ignored. A project can add stricter rules in its own `BannedSymbols.<Name>.txt` (for example `src/PrintY/PrintY.SlicerWorker/BannedSymbols.Worker.txt`).
