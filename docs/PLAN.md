# Pesticide Weather App — Plan

## Purpose

Tell a pesticide applicator, for the place they are standing or a field they pick, whether the weather is suitable for spraying right now and when the next suitable window is.

The app is a decision aid. The product label and state regulations always take precedence, and the app says so on screen.

## Scope

| Version | Area served | Weather data |
| --- | --- | --- |
| 0.1 | United States only | National Weather Service (api.weather.gov) |
| Future | United States, with denser local coverage | NWS plus state Mesonet networks, added state by state **only after each network grants permission** |

Version 0.1 covers the 50 states and the territories NWS serves. A location outside NWS coverage shows a clear "outside the area served" message instead of an error.

## Platform

.NET MAUI, one codebase.

- Version 0.1 ships on Windows (MSIX sideload, see [windows-sideload-publishing.md](windows-sideload-publishing.md)).
- Android and iOS follow. The platform folders already exist; the project currently targets only `net11.0-windows10.0.19041.0`, so the mobile target frameworks must be added back and tested.
- All spraying logic stays out of the MAUI project so it is shared and unit-tested without a device.

### Solution layout (already in place)

| Project | Role |
| --- | --- |
| `PesticideWeatherApp.Domain` | Records: conditions, forecast points, alerts, coordinates |
| `PesticideWeatherApp.Application` | Interfaces and rules: dashboard service, spray rules, thresholds |
| `PesticideWeatherApp.Infrastructure` | NWS client, weather graphics |
| `PesticideWeatherApp.App` | MAUI UI, view models, device location |
| `PesticideWeatherApp.Tests` | xUnit tests, NWS fixtures, live weather.gov verification |

## Weather set for spraying conditions

Everything on the dashboard is framed around one question: can I spray?

### Spray verdict

A single status at the top of the screen, computed from the factors below:

- **Go** — every factor is inside its range.
- **Caution** — at least one factor is marginal.
- **No-go** — at least one factor is outside its limit.

The verdict lists the factors that caused it, worst first.

### Factors and default thresholds

Defaults are general extension-service guidance. The user can change each one to match the product label.

| Factor | Go | Caution | No-go | Why it matters |
| --- | --- | --- | --- | --- |
| Sustained wind | 3–10 mph | 10–15 mph | under 3 mph or over 15 mph | High wind carries drift; near-calm air often means an inversion |
| Wind gusts | under 15 mph | 15–20 mph | over 20 mph | Gusts move spray off target even when the average is fine |
| Wind direction | away from sensitive areas | — | toward a sensitive area the user marked | Drift onto neighbors, water, bees, sensitive crops |
| Temperature | 50–85 °F | 85–90 °F | under 50 °F or over 90 °F | Heat raises volatility and evaporation; cold reduces uptake |
| Relative humidity | over 50% | 40–50% | under 40% | Dry air evaporates droplets into drift-prone fines |
| Delta T (dry bulb minus wet bulb) | 3.6–14.4 °F (2–8 °C) | 14.4–18 °F (8–10 °C) | over 18 °F (10 °C) | Combines temperature and humidity into one evaporation measure |
| Temperature inversion risk | unlikely | possible | likely | Fine droplets hang in stable air and travel long distances |
| Rain | none inside the rainfast window | 30–45% chance | 45% or more, or rain or storms forecast | Wash-off and runoff |

Inversion risk in version 0.1 is estimated, because NWS does not measure it: wind under 3 mph, clear or mostly clear sky, and the period from about two hours before sunset to two hours after sunrise. It is labeled as an estimate.

### Spray windows

The hourly forecast is run through the same rules to show:

- the next Go window and how long it lasts,
- an hour-by-hour Go / Caution / No-go strip for the next 48 hours,
- when the current window closes ("wind rises above 10 mph at 2 PM").

### Official alerts

Active NWS alerts for the location (wind, thunderstorm, freeze, heat) are shown and force a No-go when severe.

## What exists today and what is missing

| Area | Exists | Missing for 0.1 |
| --- | --- | --- |
| NWS current conditions, hourly, and period forecast | Yes | Sky cover and sunrise/sunset for the inversion estimate |
| Device location and city name | Yes | Manual location entry or saved fields |
| Area-served check | Geofence service | Confirm it covers the full US and wire the user message |
| Spray rules | High/low temperature, calm wind, high wind, rain approaching | Gusts, humidity, Delta T, inversion risk, wind direction |
| Verdict | Individual alerts only | Go / Caution / No-go verdict and spray windows |
| Thresholds | Code defaults in `SprayRuleOptions` | User-editable settings, saved on the device |
| Rule tests | `CustomAlertServiceTests` | Tests for each new factor; inject a clock in place of `DateTimeOffset.Now` |
| Platforms | Windows MSIX | Android and iOS targets |

Existing default differences to settle: the high-wind limit is 15 mph with no caution band, and the high-temperature limit is 90 °F.

## Milestones for version 0.1

Milestones 1 to 6 are implemented, except place-name search in milestone 5: a location is entered as latitude and longitude or taken from the device.

1. **Spray rule engine** — add humidity, gusts, Delta T, and inversion estimate to the Application project; return a verdict with reasons; full unit tests.
2. **Spray windows** — apply the engine to the hourly forecast; next-window and 48-hour strip.
3. **Dashboard** — verdict at the top, factor list, window strip, NWS alerts, label disclaimer.
4. **Settings** — editable thresholds, rainfast window, units; stored locally.
5. **Location** — US-only check with a clear message; manual location search; saved fields.
6. **Reliability** — cache the last good result, show its age, handle NWS outages and offline use.
7. **Release** — Windows MSIX build, smoke test, release notes.

After 0.1: Android and iOS builds, sensitive-area marking for wind direction, notifications when a window opens.

## Future: state Mesonet data

State Mesonets (for example Oklahoma Mesonet, Kansas Mesonet, NDAWN, Kentucky Mesonet, New York State Mesonet, West Texas Mesonet) run dense station networks, and many measure temperature at two heights, which gives a measured inversion instead of an estimate.

Rules for adding them:

- **Permission first.** No network's data is used until that network gives written permission or its published terms clearly allow this use. Each network's terms, attribution wording, and rate limits are recorded in the repository.
- **One state at a time.** Each network is its own provider and can be switched off without a new release of the rules.
- **Attribution on screen.** Every reading shows its source and observation time.
- **NWS stays the fallback.** If a Mesonet station is far away, stale, or unavailable, the app uses NWS.

Design groundwork to do in 0.1 so this is not a rewrite later:

- Put current observations behind a provider interface (the NWS client becomes the first provider).
- Keep the `Source` field on every reading and show it in the UI.
- Let the inversion factor accept either a measured value or the estimate.

## Open decisions

- **Version number.** The project is currently stamped 1.1.0 (`ApplicationDisplayVersion`, `Package.appxmanifest`, `artifacts/releases/v1.1.0`). This plan calls the US-only release 0.1. Either renumber the project or treat "0.1" as the name of this scope.
- **Default thresholds.** Confirm the table above, especially the 10 mph wind caution line.
- **First Mesonet states.** Pick the states to approach for permission first.
