# API conventions

- Minimal APIs grouped per module: `app.MapGroup("/api/v1/printers").WithTags("Printers")`.
- REST resources, plural nouns, kebab-case: `/api/v1/print-orders/{id}`.
- Verbs: `GET` read, `POST` create or action (`/print-jobs/{id}/pause`), `PUT` full replace, `PATCH` partial, `DELETE` remove.
- Status codes: 200 OK, 201 Created (+ `Location`), 202 Accepted for async work, 204 No Content, 400 validation, 401, 403, 404, 409 conflict, 422 domain rule broken.
- Errors: RFC 9457 ProblemDetails with `type`, `title`, `status`, `detail`, `errors` (validation), and `code` extension equal to the `Error.Code`.
- Pagination: `?page=1&pageSize=20` (max 100), response `{ items, page, pageSize, totalCount }`. Large feeds use cursor `?after=`.
- Every endpoint declares `.RequireAuthorization(policy)` or `.AllowAnonymous()` explicitly.
- Every endpoint has `.WithName()`, `.WithSummary()`, typed `Results<...>` return types, so OpenAPI is complete.
- OpenAPI documents are generated at build; TypeScript clients in `src/Frontend.Shared` are generated from them, never hand-written.
- Idempotency: `POST` that creates payments or orders accepts an `Idempotency-Key` header.
- Dates in ISO 8601 UTC. Enums as strings.
