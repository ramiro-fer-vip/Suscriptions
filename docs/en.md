# Subscriptions — User guide (English)

Desktop app for Windows 11 to track subscriptions, payment or renewal dates, card expiry, and alerts. Version **1.0.7**.

## Overview

The full card number is never stored—only brand, bank, last 4 digits, and expiry. Data stays on your PC (`%LocalAppData%\Suscripciones\`).

The date you see in the list is **not always an end date**:

- With **automatic renewal** it is the **next payment / renewal** date (for example, next month on a monthly plan).
- With **renewal stopped** it is when the subscription **ends**.
- **Lifetime** has no payment schedule and no expiry.

## Screens

### Subscriptions

Main list with summary (**next month** spend split by billing cycle, active items, next payment), search, status filters, and a **filter by card**.

Each row shows image or initial, plan, billing cycle, renewal, card, account, promotions/benefits, current-period price, and days left.

Quick actions:

- Open configured website(s)
- Pause / resume automatic renewal
- Edit or delete

### Statistics

Top: monthly spend (previous month by name, next month, and average). Bottom: past annual spend (previous month if any, plus year total). Right: upcoming annual payments grouped by charge month.

### Cards

Payment methods (Visa, Mastercard, Diners, American Express, or brands you add), with an optional image (croppable like subscriptions). Link them to subscriptions and get alerts before they expire. You can also set a **start date**: the alert is placed 11 months later (editable) and can include an optional message.

### Certificates

Expiry date, alert (like subscriptions), and an optional image.

### Alerts

- **Upcoming due dates**: payments/renewals, card expiries, card start reminders, and certificate expiries.
- **History**: alerts already shown.
- **Check now**: runs a check immediately.

### Attention

Separate screen for what needs a look now:

- subscriptions, cards, or certificates **with active alerts**, or
- within **3 days** of the next payment, expiry, or card start reminder, **even if no alerts were configured**.

### Settings

Default alert lead time and hour, card alerts, available brands, **appearance** (system light/dark, Midnight Blue, Emerald, Electric Blue, Electric Orange, Amethyst, or custom themes), currency, start with Windows, stay in background when closing, and open the data folder.

**Export / import:** under Data you can save a **ZIP** backup (data + images) or **JSON** (data only, same format as `data.json`). Importing **replaces** current subscriptions, cards, alerts, and settings.

## Language

Flag at the top right:

1. **Automatic** — Windows UI language (English if unsupported).
2. Español, English, Italiano, Deutsch, Français.

The change is instant and saved. It also updates the tray, notifications, dialogs, and date/number formats.

## Adding or editing a subscription

### Service

- **Subscribed to**: service name (required).
- **Subscribed through**: App Store, website, etc.
- **Username or email**: account used on the service.
- **Image**: optional; when choosing it (or **Adjust region**) drag to pick the frame region and zoom **50%–250%** (zoom out shrinks the subject; zoom in shows more detail).
- **Websites**: one or more URLs (with a label). Open them from the main list with the link icon.

### Plan

Plan type (Pro, Premium…), original features, and benefits (tokens, credits, money, or other).

### Subscription type

| Type | Behaviour |
| --- | --- |
| **Paid** | Normal recurring billing. |
| **Free** | No charge, or free periods before billing starts. |
| **Lifetime** | One-time payment; no renewal or expiry date. |
| **Undefined** | Payment type not set yet. |

### Billing and dates

- Price, currency, and cycle (weekly, biweekly, monthly, bimonthly, quarterly, semiannual, annual, or custom).
- **Subscription (start) date**.
- **Due / next payment date**: **disabled and calculated automatically** by default (start + cycle). Tick “set manually” only if you want to fix it yourself.
- **Renewal**: automatic or stopped (not used for Lifetime).
- **Payment card**: optional.

Charges on the 31st are computed from an anchor date: after a short month they may land on the 28th, then return to the 31st when the month allows it.

### Promotions

You can add several. Types:

1. **% Discount** — percentage, duration, and whether the subscription price is the **current (discounted)** or **final** amount
2. **Free time** — from the start or after the first payment; duration or a specific pay-from date
3. **Plan upgrade** — plan during the promo (e.g. Pro) and plan afterwards (e.g. Basic), with duration

When it ends, the **normal rate/plan** returns. List, tooltips, **Alerts**, and **Attention** show current vs later price/plan.

### Subscription alerts

- Use the global default (7 days before by default)
- Custom days (`7, 3, 1`; `0` = same day)
- A specific date before payment
- Custom time
- Turn off date alerts
- **Alert me if the amount or payment method changes** (stores a reference for date, amount, and card)

## Cards

Create/edit: optional image, brand, last 4 digits, bank, credit/debit, expiry month/year, start date with an 11-month alert (optional message), and expiry alert lead days.

## Certificates

Name, issuer, expiry date, alert, and optional image.

## Background

- Closing the window (if enabled) keeps the app in the **tray icon**.
- Click the icon to open. Menu: open, add, check alerts, exit.
- Can **start with Windows** in the background.
- Single instance: launching again focuses the existing window.

Alerts appear as tray balloons. Checks run about every 30 seconds and when the PC resumes.

## Where data is stored

`%LocalAppData%\Suscripciones\`

- `data.json` (+ `.bak`)
- `images\`
- `error.log` only after an unexpected error

Use `SUSCRIPCIONES_DATA` to point to another folder.

## Quick tips

1. Monthly plan with automatic renewal → the date is the **next charge**, not “when it ends”.
2. Lifetime → no renewal alerts.
3. Promo or free months → set them under **Promotions**; when they end, the normal rate/plan returns.
4. Use **Attention** as your urgent checklist.
5. Change language with the flag; no restart needed.
