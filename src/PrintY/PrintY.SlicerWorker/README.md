# PrintY.SlicerWorker

Slices a stored model into G-code with the PrusaSlicer CLI. A .NET worker (no inbound HTTP) that runs as a **host process** next to a PrusaSlicer install, not in a container (ADR 0020 point 3). The adapter is `Slicing/PrusaSlicer.cs` behind `ISlicer`; `Processes/ProcessRunner.cs` starts the tool.

## PrusaSlicer on the host

| | |
| --- | --- |
| Pinned version | 2.8.1 (the Linux AppImage `PrusaSlicer-2.8.1+linux-x64-newer-distros-GTK3-202409181416.AppImage`) |
| SHA-256 | `565f2f4bd4dbb05904a459d54db1916b6932124709c1d17b5aacfe9f5f2f1b03` |
| Licence | AGPL-3.0 |
| Source | `https://github.com/prusa3d/PrusaSlicer/releases/download/version_2.8.1/` |

PrusaSlicer is installed directly on the host and **never bundled into an image that is pushed** to GHCR or any registry (ADR 0020 point 3). The only image that contains it is the CI slice-test image, which is built and run by `tests/PrintY/PrintY.SlicerWorker.ContainerTests` on the test machine's Docker daemon and is never pushed or tagged for a registry (ADR 0020 point 4). Nothing in the repository distributes the binary.

Version note: Prusa publishes Linux AppImages on GitHub only up to 2.8.1; from 2.9.0 on, Flathub is the official Linux channel (the 2.9.x release notes say so). 2.8.1 predates the security fixes in 2.9.7 ([release notes](https://github.com/prusa3d/PrusaSlicer/releases/tag/version_2.9.7): an out-of-bounds write when loading a 3MF, and vulnerabilities in libbgcode). Because of that, the worker accepts only `.stl` models (`SliceRequestValidator.InputExtensions`, owner decision on #227): 3MF and OBJ input never reaches the 2.8.1 parsers. Moving to a patched 2.9.x from Flathub and re-enabling 3MF and OBJ is #230, which will change the install steps below. See the threat model.

### Install on a Linux host

1. Install the shared libraries the binary links against (Ubuntu 24.04 names): `libgtk-3-0t64 libwebkit2gtk-4.1-0 libgl1 libglu1-mesa libdbus-1-3 libfontconfig1 libx11-6`. No display or FUSE is needed to slice.
2. Download the AppImage over HTTPS and check it against the SHA-256 above before running anything:
   `echo "<sha256>  <file>.AppImage" | sha256sum --check --strict`
3. Extract it and put it where only root can write: `chmod +x <file>.AppImage && ./<file>.AppImage --appimage-extract && sudo mv squashfs-root /opt/prusa-slicer-2.8.1 && sudo chown -R root:root /opt/prusa-slicer-2.8.1`.
4. The executable is `/opt/prusa-slicer-2.8.1/AppRun`. It sets the library path and starts `usr/bin/prusa-slicer`.

### How the worker finds it

Only configuration, never a path in code. `appsettings.json`, environment variables (`Slicer__ExecutablePath`) or the service's environment file set:

| Setting | Meaning |
| --- | --- |
| `Slicer:ExecutablePath` | Absolute path of the extracted `AppRun` (above). |
| `Slicer:ProfileDirectory` | Absolute folder whose top-level `*.ini` files are the allowed profiles; a request can only name one of them. |
| `Slicer:WorkRoot` | Absolute folder for per-job working folders. Must not be a filesystem root. Job folders left by a crash are deleted at start. |

All three must be absolute and exist; the worker refuses to start otherwise (`SlicerOptionsValidator`). Limits (`Timeout`, `MaxInputBytes`, `MaxOutputBytes`, `MaxCapturedChars`) have defaults in `appsettings.json`. The systemd unit, the service user and the real paths on the homelab are #146.

### Updating the pinned version

Change all of these together, and run the slice test:

1. `PRUSASLICER_URL` and `PRUSASLICER_SHA256` in `tests/PrintY/PrintY.SlicerWorker.ContainerTests/Image/Dockerfile`.
2. The version, file name and SHA-256 in the table above, and the install steps on the host (a new directory next to the old one, then point `Slicer:ExecutablePath` at it).

Get the SHA-256 by downloading the file once over HTTPS and hashing it; do not copy a checksum from the same page that serves the download without comparing it with the release's own digest, where GitHub shows one.

## Threat model

The model file and the profile name come from a user through the API; the slicer parses the model. What the worker does about it:

- **No shell, fixed arguments.** `ProcessStartInfo.ArgumentList` only; the argument shape is fixed (`PrusaSlicer.BuildArguments`). Nothing from the request reaches the disk or the arguments except a validated file extension, and the profile path comes from the allow-list.
- **Cleared environment, bounded run.** The child gets only `PATH`, `HOME` (its job folder) and `LANG`; a timeout kills the whole tree; stdout and stderr are capped.
- **Own job folder per job**, named by a generated GUID, deleted afterwards, also on failure. Only GUID-named folders are ever purged, and a link (symlink, junction, any reparse point) is left in place and never followed.
- **Output is checked.** An output path that is a link is refused, the size is capped, and the read stops at the checked length. `tests/PrintY/PrintY.SlicerWorker.ContainerTests` covers the link cases on Linux, where they cannot be skipped.
- **Hard links are not detected by the adapter.** A hard link inside a job folder looks like an ordinary file. The defence is the host setup, not the code: the worker runs as a dedicated non-root user, and the work root is writable only by that user, so no other user or process can plant a hard link in it. Do not point `Slicer:WorkRoot` at a shared or world-writable folder, and do not share it with another service.
- **Old PrusaSlicer, STL only (#227).** The pinned 2.8.1 lacks the 2.9.7 fixes for 3MF loading (out-of-bounds write) and binary G-code (libbgcode). The worker therefore accepts only STL, so an uploaded model reaches only the STL parser, which those fixes did not touch; the worker writes G-code but never reads uploaded G-code. The remaining risk is an unknown bug in the 2.8.1 STL parser, limited by the non-root user and the work root. #230 moves to a patched 2.9.x and re-enables 3MF and OBJ.
- **Contained children (#201).** Nothing a slicer run starts outlives the run, on every path (exit, failure, timeout, cancellation, exception). Linux (deployment, CI): the worker is a child subreaper (`prctl(PR_SET_CHILD_SUBREAPER)`, fails startup if refused), so orphans, even when their parent exits first (the test covers a grandchild whose parent is gone), reparent to it; after each run it kills and reaps its direct children until none are left (bounded rounds and time, `waitpid(pid)` per child, never `-1`). Windows (dev machines only): one Job Object per run with `KILL_ON_JOB_CLOSE` and no breakaway, terminated after the run. Known Windows gap: between `Process.Start` and the job assignment the child runs outside the job (.NET 10 cannot start suspended). Runs are serialised, one slicer at a time per worker process. Other OSes fail at startup. Native calls live only in `Processes/Native`; an architecture test enforces it.
- **No container isolation in deployment** (ADR 0020). The compensating rules are the non-root user, the argument list, the work root only that user writes, and a root-owned, read-only PrusaSlicer install.

## The slice test

`tests/PrintY/PrintY.SlicerWorker.ContainerTests` builds `Image/Dockerfile` (Ubuntu noble .NET runtime image at a pinned tag and digest, PrusaSlicer checked against the SHA-256, extracted, a non-root `slicer` user with a private work root) and runs `tests/PrintY/PrintY.SlicerWorker.ContainerProbe` in it, one scenario per container: a real slice of `samples/cube-20mm.stl` with `profiles/test-profile.ini`, a symlinked output being refused, and the stale-folder purge leaving a symlink and its target alone. It needs a Linux Docker daemon, like the PostgreSQL tests, and runs in the normal test run. The first image build takes a couple of minutes.
