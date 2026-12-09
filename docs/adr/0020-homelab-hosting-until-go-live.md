# 0020. Owner's Linux homelab hosts everything until go-live; PrusaSlicer runs on the host

- Status: Proposed (accepted when the product owner merges the PR that adds it; records the product owner's decisions in the project chat, 2026-12-09)
- Date: 2026-12-09
- Issue: #143
- Amends: [0009](0009-hosting.md) (its "one Linux VPS" host, and its "Images are built in GitHub Actions and pulled from GHCR" clause for the slicer worker); [0014](0014-file-storage-port.md) point 6 (the beta storage root is a Docker volume)

## Context
ADR 0009 put beta on one rented Linux VPS. The product owner decided on 2026-12-09: "before real live phase i will host everything on my homelab machine linux. if and when we go live than we can discuss where to host properly in cloud".

PrusaSlicer is AGPL-3.0. #96 planned a SlicerWorker container image that bundles the PrusaSlicer CLI, and ADR 0009 says images are pulled from GHCR, so pushing that image would distribute an AGPL binary. The product owner decided on the same day: "its not a problem to run that directly on some machine without docker".

Options considered for the slicer: (a) publish an image with PrusaSlicer and meet the AGPL source-offer duties for it; (b) a worker image without PrusaSlicer that mounts the host's binary; (c) install PrusaSlicer on the host and run the worker there as a normal process. (c) is the simplest and distributes nothing.

## Decision
1. Until go-live, every environment beyond a developer's machine (beta included) runs on one machine: the product owner's Linux homelab. Where ADR 0009 says "VPS", read "the homelab host". The rest of 0009 stays: Docker Compose, a reverse proxy with automatic TLS, scripted daily PostgreSQL backups, files on the host's disk per [0014](0014-file-storage-port.md), and images built in GitHub Actions and pulled from GHCR (except the slicer, point 3).
2. Where and how to host after go-live (cloud provider, managed services, Kubernetes) is decided in a new ADR before go-live. Nothing in the code may assume the homelab: hosts, paths and URLs come from configuration.
3. No container image that contains PrusaSlicer (or any other AGPL slicer) is pushed to GHCR or any other registry. On the host, PrusaSlicer is installed directly at a pinned version, and `PrintY.SlicerWorker` runs next to it as a host process (for example a systemd service under its own non-root user), not in Compose. Its PrusaSlicer path comes from configuration.
4. CI may build a SlicerWorker image with PrusaSlicer only to run the real slice test (#96), and must not push it.
5. On the beta host the file-storage root (0014) is a host directory, bind-mounted into the containers that need it and readable and writable by the slicer worker, and it is included in the daily backup. This replaces the Docker volume in 0014 point 6.

## Consequences
- No hosting bill before go-live. The homelab is a single point of failure, on a home network and power supply; this is accepted until go-live, as 0009 accepted it for the VPS.
- Making the homelab reachable from the internet (port forwarding or a tunnel, a DNS name for TLS) and getting images onto it (the host pulls them, or a self-hosted runner deploys) are set in the deployment issue (#146), not here. A GitHub-hosted runner cannot reach a home network without one of these.
- The slicer worker gives up container isolation. The trade-off is no AGPL distribution and no image to maintain. Compensating rules: a dedicated non-root user, `ProcessStartInfo.ArgumentList` only, and a working directory it alone can write. `docs/standards/security.md` still says the slicer runs "inside an isolated worker container" and needs updating by its owner (#2).
- The slicer worker must reach the message bus and the stored files from outside Compose: point 5 covers the files, and RabbitMQ must be reachable from the host.
- Moving to the cloud later is a new ADR; the file-storage port (0014) and configuration-only hosts keep that move small. Running the slicer on a separate machine later works the same way, since the owner's words allow "some machine".
