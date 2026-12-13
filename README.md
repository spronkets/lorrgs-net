# LorrgsNET

LorrgsNET compares World of Warcraft cooldown usage from [Warcraft Logs](https://www.warcraftlogs.com/).
It is an ASP.NET Core API with a Svelte frontend, for Retail, Mists of Pandaria, Anniversary,
Era, Season of Discovery and WoW Forever.

- **Spec Rankings:** ranked players' cooldown timelines for an encounter, with talents,
  popular builds and Mythic+ runs.
- **Comp Rankings:** top kills filtered by raid composition, with each roster's timelines.
- **Load Report:** any report's kills and wipes, by code or URL.
- **Rotation Analyzer:** one player's casts, cooldowns, resources, buffs, consumables, gear,
  talents, survival and a raid review for the whole fight.

Timelines can be filtered, zoomed and exported as MRT or NSRT raid notes. They show what
players did, not a plan to copy: adjust timings for your own raid.

A test deployment is available at <https://spronkets.github.io/lorrgs-net>.

## Run it yourself

### Prerequisites

- .NET SDK 10 and Node.js 24.15 or later, or Docker with Compose.
- A Warcraft Logs API client: create one under
  [API clients](https://www.warcraftlogs.com/api/clients/). A localhost URL is enough.

### Download

```powershell
git clone https://github.com/spronkets/lorrgs-net.git
cd lorrgs-net
```

### Add your Warcraft Logs credentials

For the console or VS Code, create `Lorrgs.Api/appsettings.local.json`:

```json
{
  "WarcraftLogs": {
    "ClientId": "your_client_id",
    "ClientSecret": "your_client_secret"
  }
}
```

For Docker, copy `.env.example` to `.env` and fill in `WARCRAFTLOGS_CLIENT_ID` and
`WARCRAFTLOGS_CLIENT_SECRET`. Git ignores both files.

### Console

Install dependencies once:

```powershell
dotnet restore .\Lorrgs.slnx
cd lorrgs-web
npm ci
cd ..
```

Start the API from the repository root:

```powershell
dotnet run --project .\Lorrgs.Api\Lorrgs.Api.csproj
```

Start the frontend in a second terminal:

```powershell
cd lorrgs-web
npm run dev
```

Stop either one with `Ctrl+C`.

### VS Code

1. Open the folder and install the recommended extensions when asked.
2. Run **Terminal > Run Task… > Web: install** once.
3. In **Run and Debug**, pick **Run All** and press `F5`. It builds and starts the API and the
   frontend, opens the app in Chrome with the debugger attached, and opens Swagger.

Other profiles start only the API (**Run API (.NET)**) or only the frontend
(**Run Web App (Svelte)**). The servers run as tasks, so they keep running when you end the
debug session: stop them with **Terminal > Terminate Task…**. For API breakpoints, start
**Attach to API (.NET)** once the API is running.

### Docker

```powershell
docker compose up --build
```

Stop it with `docker compose down`.

### Open the app

| Service | URL                           |
| ------- | ----------------------------- |
| Web app | http://localhost:5173         |
| API     | http://localhost:5247         |
| Swagger | http://localhost:5247/swagger |

## Good to know

- The API has no authentication and allows any origin. Don't expose it publicly without
  restricting access.
- Warcraft Logs responses are cached in `Lorrgs.Api/Data/cache` for 10 days
  (`WarcraftLogs:GraphQlCacheTtl`), and Wowhead lookups are kept there permanently.
  Delete the folder to start fresh.
- Warcraft Logs quotas apply. When they run out, cached data keeps working and new
  lookups resume after the reset.
- Private reports can't be loaded, and archived reports need a Warcraft Logs subscription.

## Development

Frontend checks, from `lorrgs-web`:

```powershell
npm run test
npm run lint
npm run typecheck
npm run format
```

Backend tests, from the repository root:

```powershell
dotnet test .\Lorrgs.slnx
```

CI runs all of these except `format` on every push. It requires 80% line and branch coverage for each backend
assembly and for each Svelte component. While the API is running it locks
`Lorrgs.Api/bin`; to run the API tests at the same time, add
`--artifacts-path "$env:TEMP\lorrgs-api-tests"` to `dotnet test`.

## Resources and attribution

LorrgsNET is a personal, unofficial adaptation of [lorrgs.io](https://lorrgs.io/)
([gitarrg/lorrgs](https://github.com/gitarrg/lorrgs)). Its Python API was ported to .NET
and the frontend rebuilt in Svelte.

- Combat data: [Warcraft Logs](https://www.warcraftlogs.com/).
- Item and ability tooltips: [Wowhead](https://www.wowhead.com/).
- The Rotation Analyzer's measures were informed by
  [WoWAnalyzer](https://wowanalyzer.com/), [Wipefest](https://www.wipefest.gg/) and
  [ParseForge](https://parseforge.gg/). No code was copied from them.

World of Warcraft images and game artwork are copyright Blizzard Entertainment, Inc.
World of Warcraft, Warcraft, and Blizzard Entertainment are trademarks or registered
trademarks of Blizzard Entertainment, Inc. in the U.S. and/or other countries.
LorrgsNET is not affiliated with or endorsed by lorrgs.io, Warcraft Logs, Wowhead or
Blizzard Entertainment.

## License

[MIT](LICENSE)
