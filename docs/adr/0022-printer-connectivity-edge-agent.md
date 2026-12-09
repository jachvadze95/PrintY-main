# 0022. Printer connectivity through an outbound .NET edge agent and printer connectors

- Status: Proposed (accepted when the product owner merges the PR that adds it; records the product owner's decision in the project chat, 2026-12-09)
- Date: 2026-12-09
- Issue: #147 (epic [#29](https://github.com/jachvadze95/PrintY-main/issues/29); agent credentials [#74](https://github.com/jachvadze95/PrintY-main/issues/74))

## Context
PrintY has to drive physical printers at print sites: the platform's own farm first, other owners' sites later (ADR 0007). Sites sit behind home or office routers, so PrintY cannot rely on reaching a printer, or a site, from the internet. Printers speak different local APIs: PrusaLink (Prusa), Moonraker (Klipper), OctoPrint, and Bambu Lab's LAN mode. Vendor clouds (Prusa Connect, Bambu Cloud, paid third-party printer clouds) could hide those differences, but they add an external dependency, cost or both. The product owner owns Prusa printers.

Options considered:
- (a) PrintY calls each printer directly. This needs an inbound port or VPN at every site, and it exposes printer APIs.
- (b) Use vendor or third-party printer clouds. This means a dependency per vendor, possible fees, and job data on someone else's servers.
- (c) Run our own agent at each site. It dials out to PrintY and talks to printers on the local network.

The product owner chose (c) on 2026-12-09. The findings it rests on are summarised in [a comment on #147](https://github.com/jachvadze95/PrintY-main/issues/147#issuecomment-7551537586) (the original research note is a private claude.ai page).

## Decision
1. Each print site runs `PrintY.Agent`, our own .NET edge agent. The agent opens the connection to PrintY: it **dials out** over an authenticated, encrypted connection. A site never opens an inbound port, and PrintY never connects to a site or a printer.
2. The agent authenticates with **per-agent credentials**, as `docs/standards/security.md` requires. The mechanism (for example a Keycloak client per agent, or signed device certificates) and how each agent gets and loses its credentials (registration, rotation, revocation) are decided in #74. The shared `printy-agent` client is only a local bootstrap.
3. Printer credentials (API keys, passwords, access codes) stay on the agent's host, in its local configuration, and never reach PrintY.
4. Inside the agent, printers are reached through adapters behind one port, **`IPrinterConnector`**. There is one adapter per printer API and a fake adapter for tests. Nothing outside an adapter uses a printer's API or SDK directly.
5. Adapters are built in this order:
   1. **PrusaLink**
   2. **Moonraker** (Klipper)
   3. **OctoPrint**
   4. **Bambu Lab LAN mode**, which is **opt-in** and enabled explicitly per printer, never by default.
6. **Excluded:** Prusa Connect, Bambu Cloud, and paid third-party printer clouds. No adapter or dependency on them is added; Bambu is reached only in LAN mode. Changing this needs a new ADR.
7. The transport between agent and PrintY is chosen in the spike, not here. The candidates to check are:
   - a WebSocket over TLS (for example SignalR, which PrintY already uses for real time);
   - a gRPC bidirectional stream over HTTP/2 with TLS;
   - HTTPS long polling as a fallback.

   For each, the spike checks: reconnect and back-off after network loss, credential or token refresh on a long-lived connection, behaviour behind home routers and proxies, how large files such as G-code move, and what runs in the module host kit. Whatever is chosen must keep point 1 (outbound only) and point 2 (per-agent credentials).
8. Tests against real printers wait until the stack runs on the homelab ([#146](https://github.com/jachvadze95/PrintY-main/issues/146), ADR 0020). The first is the PrusaLink spike [#148](https://github.com/jachvadze95/PrintY-main/issues/148). Until then, all agent and connector work is tested against the fake connector.

## Printer protocol facts to verify in #148
These are expectations from vendor documentation, not decisions; the spike (#148, PrusaLink) and the first work on each adapter confirm them.
- **PrusaLink:** local HTTP API; authentication by HTTP digest or an API key, depending on firmware and printer model.
- **Moonraker:** local HTTP and WebSocket (JSON-RPC) API; an API key, or the agent's host listed as a trusted client.
- **OctoPrint:** local REST API; an API key in the `X-Api-Key` header.
- **Bambu Lab LAN mode:** MQTT over TLS with the printer's access code for status and commands, and FTPS for file upload; needs LAN-only mode or developer mode, depending on firmware.

## Consequences
- No port forwarding or VPN at print sites. A site needs only outbound HTTPS, which makes onboarding other owners' sites (ADR 0007) possible without network changes on their side.
- We build and maintain four printer adapters ourselves, and must follow API changes in PrusaLink, Moonraker, OctoPrint and Bambu firmware. In return, there are no per-printer cloud fees and no vendor cloud in the job path.
- The agent is a separately deployed process on hardware we do not control. Its version, its updates and what happens when it is offline need their own design in epic #29. PrintY must treat agent and printer status as possibly stale.
- The platform's own farm on the homelab LAN reaches PrintY locally. Once other owners' sites dial in, the homelab's agent endpoint must be reachable from the internet; that exposure is a question for [#146](https://github.com/jachvadze95/PrintY-main/issues/146) and ADR 0020.
- Bambu LAN mode depends on firmware and on settings the owner of the printer controls, so it may break or need user action. Opt-in keeps that off the default path.
- The `IPrinterConnector` shape (status and telemetry, upload, start, pause, resume, cancel, progress) is confirmed by the #148 spike before the adapters are built.
- Epic #29's scope is updated to this order and these exclusions.
