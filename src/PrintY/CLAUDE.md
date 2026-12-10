# PrintY

3D printing administration. Receives print orders from PrintX and runs them on physical printers. Phase 2 (epics Y1-Y8); in Phase 0 only the skeleton and ported domain (F-09, F-10).

## Modules

| Module | Owns | Key aggregates |
| --- | --- | --- |
| Fleet | Organizations, sites, printers, capabilities, pools and access (ADR 0007) | Organization, Site, Printer, PrinterPool |
| Materials | Filament types, spools, stock, usage | Filament, Spool |
| Jobs | Print job lifecycle: start, pause, resume, cancel, restart, finish, continue with updated model or filament | PrintJob |
| Scheduling | Assign accepted orders' parts to printers | Schedule, Assignment |
| Slicing | Slice profiles, slice requests, G-code | SliceProfile, SliceResult |
| Reporting | Dashboard, failure/full reports, costs | read models |
| Labels | QR codes for spools, jobs, parcels | Label |

## Processes

- `PrintY.Api`: hosts all modules.
- `PrintY.SlicerWorker`: runs as a host process next to an installed PrusaSlicer (OrcaSlicer may come later as a second `ISlicer` adapter, same rule), not in a published image (ADR 0020); starts the slicer CLI with `ArgumentList` only.
- `PrintY.Agent`: runs on each site, connects outbound to PrintY, drives printers via OctoPrint, Moonraker/Klipper, PrusaLink, Bambu LAN.
- `PrintY.Admin`: Vue 3 SPA for operators.

## Legacy to port

The legacy `PrintY.PrinterManager` (Printer, Filament, PrintJob, add commands, `SlicerService`) was ported in F-09 and F-10 and deleted in #228; it is in git history. Its `Todo.txt` (repo root `PrintY.PrinterManager/Todo.txt`) lists the planned features, now epics Y1-Y7, and stays until #14.

## Roles

`operator` (run jobs, manage spools on their sites), `printy-admin` (all; the realm role, not the `printy-admin` client). Edge agents authenticate with `printy-agent` client credentials.
