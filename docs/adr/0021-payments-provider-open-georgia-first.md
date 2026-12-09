# 0021. Payment provider stays open; Georgia is the launch market

- Status: Proposed (accepted when the product owner merges the PR that adds it; records the product owner's decision in the project chat, 2026-12-09)
- Date: 2026-12-09
- Issue: #143
- Amends: [0008](0008-payments.md) (its choice of Stripe as the provider, which was conditional on the market)

## Context
ADR 0008 chose Stripe and left the market to confirm. The product owner decided on 2026-12-09: "the main starting market will be georgia, so georgian bank itegrations are improtant at start but if stripe will provide those and more without any exra fees than why not, starting market is georgia but product should be able to go beyong one country". Later the same day: "ok, i think georgian banks can also take any kind of via and mastercard payment so it could be working unviersally".

## Decision
1. Georgia is the launch market. The product must work beyond one country.
2. Direction, not a choice: the first path is a Georgian bank payment gateway (for example TBC Bank or Bank of Georgia). The owner expects these gateways to accept Visa and Mastercard from any country, so they could also serve customers outside Georgia. Stripe stays an option. The concrete provider is chosen later in a new ADR, which must check: whether the gateway really accepts foreign Visa and Mastercard cards; whether Stripe onboards a Georgia-registered business, and at what fees; local payment methods; and payouts to creators.
3. Payments stay behind the `IPaymentGateway` port from 0008, with a fake adapter for tests. No module outside the payment adapter uses a provider SDK or provider-specific types. Using more than one provider (for example a local one in Georgia and another elsewhere) must stay possible.
4. Nothing assumes one country: amounts use the `Money` value object with an ISO currency code (GEL at launch, others allowed), and country, currency, tax and language are data or configuration, not constants.

## Consequences
- Billing work can start against the port and the fake before the provider is chosen.
- Stripe-specific terms in other docs (for example "Checkout", "Connect", "Stripe" in the architecture overview) describe an option, not a decision.
- The provider ADR is needed before the first real payment in PrintX beta.
