# 0012. Wolverine for messaging and handlers, Mapperly for mapping

- Status: Accepted (approved by the product owner in the project thread, 2026-12-08)
- Date: 2026-12-08
- Issue: #1

## Context
Legacy code uses MediatR and AutoMapper, which moved to commercial licences in 2025. MassTransit v9 is also commercial. We need in-process command/query handling with a pipeline, durable messaging between products over RabbitMQ, and a transactional outbox with EF Core + PostgreSQL.

## Decision
- WolverineFx (MIT) for in-process handlers (`IMessageBus.InvokeAsync`), middleware (logging, validation, authorization), RabbitMQ transport, and the EF Core/PostgreSQL transactional outbox and inbox.
- FluentValidation for validators (Wolverine integration).
- Riok.Mapperly (source generated) or hand-written mapping instead of AutoMapper.

## Alternatives
- `Mediator` (source generated, MIT) for in-process + MassTransit for messaging: two libraries, MassTransit licence cost.
- Plain handler interfaces + hand-written outbox: more code to own.

## Consequences
One library covers handlers, pipeline, messaging and outbox. Existing PrinterManager behaviours are ported as Wolverine middleware.
