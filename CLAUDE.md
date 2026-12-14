# MeuralManager

MeuralManager manages a Meural cloud account and controls Canvas frames over LAN HTTP.
The standalone MAUI and web hosts reuse the Razor library and application services.

- `dotnet build MeuralManager.slnx` and `dotnet test MeuralManager.slnx` for the portable projects.
- `dotnet run --project src/MeuralManager.Web --no-launch-profile` for localhost Kestrel.
- `scripts/publish-macos.sh arm64` for a local Mac Catalyst bundle and ZIP.

See [architecture and parity](docs/migration.md) and [distribution](docs/distribution.md).
The account cache is the existing per-account SQLite database. Keep cloud protocol changes
grounded in documented or observed requests, and leave credentials in the host's secure store.
