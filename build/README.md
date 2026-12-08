# build

Shared MSBuild props/targets and custom analyzers that outgrow the root `Directory.Build.props`.
CI scripts live in `.github/workflows`.

- `BannedSymbols.txt`: APIs banned in every project under `src/` and `tests/` (BannedApiAnalyzers, RS0030, which fails the build under `-warnaserror`). Today it bans building a process command line from one string, so external tools are started with `ProcessStartInfo.ArgumentList` only. A project can add stricter rules in its own `BannedSymbols.<Name>.txt` (for example `src/PrintY/PrintY.SlicerWorker/BannedSymbols.Worker.txt`).
