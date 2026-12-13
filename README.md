# Cinema Management & Ticketing System

An **ASP.NET Core MVC & Web API** cinema ticketing, seat-locking, POS, wallet, and administration platform located in `WebApplication10/`.

## Architecture Overview

- **Controllers (`WebApplication10/Controllers/`)**: Customer booking, movie catalog, wallet, POS, staff/manager workflows, and admin management (`AdminCinemas`, `AdminMovies`, `AdminShowtimes`, `AdminReports`).
- **Services (`WebApplication10/Services/`)**: `SeatLockService`, `OrderService`, `TicketFactory`, `TicketVerifier`, `Ledger`, `ShiftService`, and `ReportService`.
- **Data & Infrastructure (`WebApplication10/Data/`, `Infrastructure/`)**: EF Core migrations, `DbSeeder`, `VietQr` payment helpers, and `Pricing` rules.

## Local Setup & Verification

```bash
cd WebApplication10
dotnet restore
dotnet build
dotnet ef database update
dotnet run
```

[![CI](https://github.com/teddy04092006-sudo/cinema/actions/workflows/ci.yml/badge.svg)](https://github.com/teddy04092006-sudo/cinema/actions/workflows/ci.yml)
