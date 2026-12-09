# 0008. Stripe for payments

- Status: Accepted; provider choice reopened 2026-12-09 by [0021](0021-payments-provider-open-georgia-first.md)
- Date: 2026-12-08
- Issue: #1

## Context
PrintX sells models, AI credits and prints, and pays creators.

## Decision
Stripe: Checkout for purchases and subscriptions, Connect for creator payouts, webhooks into the Billing module. Payments sit behind a `IPaymentGateway` port. If Stripe is not available in the target market, a new ADR picks the alternative; only the adapter changes.

## Consequences
No card data touches our servers. Billing must be idempotent on webhook retries.
