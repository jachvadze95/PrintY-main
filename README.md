# PrintVerse: PrintX + PrintY

Monorepo for two products:

- **PrintX**: create (AI or manual), upload, organise, sell and buy 3D models, and order prints.
- **PrintY**: administer 3D printing fleets: printers, materials, jobs, scheduling, slicing, reports.

Start with [CLAUDE.md](CLAUDE.md) and [docs/architecture/overview.md](docs/architecture/overview.md).
Decisions are in [docs/adr](docs/adr/README.md), rules in [docs/standards](docs/standards).

## Build and test

Requires the .NET 10 SDK (pinned in `global.json`).

```bash
dotnet build PrintVerse.slnx -warnaserror
dotnet format PrintVerse.slnx --verify-no-changes
dotnet test --solution PrintVerse.slnx
```

Shared settings: `Directory.Build.props` (compiler and analyzers), `Directory.Packages.props` (package versions), `.editorconfig` (style).

Root folders `Identity/` and `PrintY.*` (with `PrintY.sln`) are legacy code kept for reference until F-14.
