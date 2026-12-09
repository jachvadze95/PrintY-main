# 0009. Single VPS with Docker Compose for beta

- Status: Accepted; storage clause amended by [0014](0014-file-storage-port.md); amended 2026-12-09 by [0020](0020-homelab-hosting-until-go-live.md): the beta host is the product owner's Linux homelab until go-live, and no image containing PrusaSlicer is pushed
- Date: 2026-12-08
- Issue: #1

## Context
Beta needs low cost and simple operations. Aspire is used locally.

## Decision
Beta runs on one Linux VPS with Docker Compose generated from the Aspire model (or maintained in `deploy/`), a reverse proxy with automatic TLS, managed or scripted daily PostgreSQL backups, and S3-compatible storage. Images are built in GitHub Actions and pulled from GHCR. Kubernetes is reconsidered after beta.

## Consequences
Single point of failure accepted for beta. Deploy is one workflow run.
