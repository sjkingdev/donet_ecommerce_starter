# Hovian

Demo shop: React + Vite, TanStack Router and Query, SASS (BEM), ASP.NET Core 10, Dapper, MySQL, JWT, BCrypt, Stripe and PayPal.

## Run it

Needs the .NET 10 SDK, Node 20.19+ (22.12+ on Node 22) and MySQL running locally
(root, empty password). The API creates `dotnet_hovian_db`, its tables and
about 100 demo products (internet needed for the first start).

    cd server
    dotnet run

In a second terminal:

    cd client
    npm install
    npm run dev

Open http://localhost:5175.

Development admin login: `admin@hovian.test` / `HovianAdmin123!`
(set in `server/appsettings.Development.json`).

## Payments

Without keys, checkout offers a demo payment (Development only).
Add test keys from the `server` folder, then restart the API:

    dotnet user-secrets set "Stripe:SecretKey" "sk_test_..."
    dotnet user-secrets set "PayPal:ClientId" "..."
    dotnet user-secrets set "PayPal:ClientSecret" "..."

Both use redirect checkout, so the React app needs no keys or `.env` file.
Stripe's test card is 4242 4242 4242 4242 with any future date and CVC.
For PayPal, pay with a sandbox personal account from the PayPal developer dashboard.

Stripe webhook (optional locally, needed live), using the Stripe CLI:

    stripe listen --forward-to localhost:4200/api/webhooks/stripe
    dotnet user-secrets set "Stripe:WebhookSecret" "whsec_..."

## Before selling for real

- Stock is reduced on payment, not reserved at checkout, so two buyers can pay for the last item.
- There is no refund, cancellation or confirmation email, and no VAT handling.
- There is no PayPal webhook. Check PayPal for payments that have no paid order.
- Use your own products and images, a proper admin password, HTTPS, live keys held as
  environment variables, and add privacy, returns and terms pages.
