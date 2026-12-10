# Testing standards

| Level | Tool | Required for |
| --- | --- | --- |
| Unit | xUnit v3 | Every domain rule and handler branch |
| Integration | xUnit + WebApplicationFactory + Testcontainers (PostgreSQL, RabbitMQ) | Every endpoint: at least the happy path and one failure |
| Architecture | NetArchTest | Module boundaries and dependency direction (one suite per product) |
| Contract | Committed JSON snapshot + frozen samples, including a `.nulls` sample per event with nullable properties (ADR 0016, ADR 0018) | Every event in `src/Contracts` |
| Frontend unit | Vitest + Vue Test Utils | Composables and non-trivial components |
| E2E | Playwright | Critical journeys (sign up, upload, generate, order, job reaches printer) |

Rules:
- Tests live in `tests/` mirroring `src/`: `tests/PrintY/Modules/Fleet/Fleet.UnitTests`.
- Test names: `Method_State_ExpectedResult` or a sentence (`Adding_a_printer_with_duplicate_serial_fails`).
- Arrange-Act-Assert, one behaviour per test. No logic (loops, ifs) in tests.
- No mocks of what we own inside a module; use fakes for ports to external systems.
- Real PostgreSQL via Testcontainers, never the EF in-memory provider.
- Tests must be deterministic: inject `TimeProvider`, no `Thread.Sleep`, no real network.
- Coverage is reported in CI, not gated. A behaviour change without a test is rejected in review.
- A bug fix starts with a failing test that reproduces it.
