# CI-ONLY slice test image (ADR 0020 points 3 and 4, issue #96). It holds the PrusaSlicer CLI (AGPL-3.0) and is built
# and run by PrintY.SlicerWorker.ContainerTests through Testcontainers, on the test machine's Docker daemon.
# It is never pushed, never tagged for a registry, and never deployed: in deployment PrusaSlicer is installed on the
# host (src/PrintY/PrintY.SlicerWorker/README.md). Do not add a registry login, a push or a deployable entry point.
#
# Context: this folder only (Dockerfile, samples/, profiles/), so no repository file or secret enters the build.
# The worker code is not baked in: the test mounts the build output of PrintY.SlicerWorker.ContainerProbe at /probe.
#
# Updating PrusaSlicer: change PRUSASLICER_URL and PRUSASLICER_SHA256 together, and the host install note in the
# worker README. Prusa ships Linux AppImages on GitHub only up to 2.8.1; newer versions are on Flathub.

# Same .NET runtime image as the PrintY.Api image (tag and digest; Dependabot updates both).
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7

ARG PRUSASLICER_VERSION=2.8.1
ARG PRUSASLICER_URL=https://github.com/prusa3d/PrusaSlicer/releases/download/version_2.8.1/PrusaSlicer-2.8.1%2Blinux-x64-newer-distros-GTK3-202409181416.AppImage
ARG PRUSASLICER_SHA256=565f2f4bd4dbb05904a459d54db1916b6932124709c1d17b5aacfe9f5f2f1b03

USER root

# Shared libraries the PrusaSlicer binary links against (the AppImage bundles the rest). curl is only needed to
# download, and is removed in the same layer.
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates curl libgtk-3-0t64 libwebkit2gtk-4.1-0 libgl1 libglu1-mesa libdbus-1-3 libfontconfig1 libx11-6 \
    && rm -rf /var/lib/apt/lists/*

# Download over HTTPS, verify the pinned SHA-256 (the build fails on a mismatch), then extract the AppImage so no FUSE
# is needed at run time. /opt/prusa-slicer/AppRun is the executable Slicer:ExecutablePath points at.
RUN set -eu \
    && curl -fsSL --proto '=https' --tlsv1.2 -o /tmp/prusa-slicer.AppImage "${PRUSASLICER_URL}" \
    && echo "${PRUSASLICER_SHA256}  /tmp/prusa-slicer.AppImage" | sha256sum --check --strict \
    && chmod +x /tmp/prusa-slicer.AppImage \
    && cd /opt \
    && /tmp/prusa-slicer.AppImage --appimage-extract > /dev/null \
    && mv squashfs-root prusa-slicer \
    && rm /tmp/prusa-slicer.AppImage \
    && apt-get purge -y --auto-remove curl \
    && chmod -R go-w /opt/prusa-slicer

COPY samples/ /opt/slicer-test/samples/
COPY profiles/ /opt/slicer-test/profiles/

# The slice runs as a non-root user with a work root only that user can write.
RUN useradd --uid 10001 --user-group --no-create-home --shell /usr/sbin/nologin slicer \
    && install -d -m 0700 -o slicer -g slicer /work

USER slicer
WORKDIR /work
ENV DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
ENTRYPOINT ["dotnet", "/probe/PrintY.SlicerWorker.ContainerProbe.dll"]
