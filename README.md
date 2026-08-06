# SignalBars

SignalBars is intended to be a small reusable .NET library for deterministic, bar-based audio activity visualization for offline video generation.

## Current status

The repository is initialized with an empty core library, test infrastructure, and a truthful sample application. Visualization functionality is not implemented yet.

## Layout

- `src/SignalBars/` — core class library
- `tests/SignalBars.Tests/` — automated tests
- `samples/SignalBars.Sample/` — bootstrap console sample
- `docs/iterations/` — implementation records

## Build

```text
dotnet restore
dotnet build --configuration Release
```

## Test

```text
dotnet test --configuration Release
```

## Pack

```text
dotnet pack src/SignalBars/SignalBars.csproj --configuration Release
```

The local prerelease package is written to the project's build output package directory.

## Run the sample

```text
dotnet run --project samples/SignalBars.Sample --configuration Release
```
