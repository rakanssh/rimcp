# Compatibility regression checks

This .NET 10 console harness loads the built `RiMCP.dll` and real RimWorld 1.7
assemblies. It checks the mod without starting RimWorld, opening a bridge
connection, or accessing player configuration or saves. No game API stubs are
used. Definitions and bill objects are created only inside the test process.

Build the mod first using the repository README. Then, from the repository root,
with `RimWorldManagedPath` the same RimWorld 1.7 folder used to build the mod (it
must hold `Assembly-CSharp.dll`, `UnityStubs.dll` and the game's other assemblies):

```sh
managed=/path/to/RimWorld
dotnet build tests/CompatibilityRegression/CompatibilityRegression.csproj -c Release -p:RimWorldManagedPath="$managed"
dotnet tests/CompatibilityRegression/bin/Release/net10.0/CompatibilityRegression.dll "$managed" RiMCP/Assemblies/RiMCP.dll
```

Or without a local .NET SDK, in the SDK container, where the game folder is mounted
read-only at `/rimworld`:

```sh
export RIMWORLD_DIR=~/.local/share/Steam/steamapps/common/RimWorld
scripts/dotnet-docker.sh dotnet build tests/CompatibilityRegression/CompatibilityRegression.csproj -c Release -p:RimWorldManagedPath=/rimworld
scripts/dotnet-docker.sh dotnet tests/CompatibilityRegression/bin/Release/net10.0/CompatibilityRegression.dll /rimworld RiMCP/Assemblies/RiMCP.dll
```

The harness runs on the stock .NET 10 runtime, not the game's own; behaviour that
depends on the game's runtime is covered by live smoke tests.

Each check is a `Test("what it proves", ...)` call; the run prints each one as PASS or
FAIL and ends with how many passed and failed. They live in partial files by area:

| File | Covers |
|---|---|
| `Tests.Reads.cs` | Reads at the main menu, read controls and paging, the id lookup, reflected game members, events and History paging, dialogs and their answers, the agent log, and the audit tables of game options and buttons. |
| `Tests.Runtime.cs` | The request dispatcher, advance runs and their stop conditions, load guards, access groups and presets, operations (save, load, setup) and their retries. |
| `Tests.Orders.cs` | Cell rectangles, request retries, storage filters, growing zones, map layers, and designation kinds. |
| `Tests.Watches.cs` | Watch conditions, notification lines and their severity, and alert filtering. |
| `Tests.Features.cs` | Drug previews, prisoners, gravships, turrets, wildlife, surgery rules, naming and banishing, rituals, mech groups, entities, plans, coolers and power links. |
| `Tests.Administration.cs` | Bills, policies, surgery and trade inputs, install and drop orders, placement, and the remaining read checks. |

`Program.cs` holds the setup and the shared helpers. The checks call the mod's own code on
objects made inside the test process; anything that needs a running game (endpoints that
touch `ModsConfig` or native systems, pathing, the takeoff cutscene) is covered by the
headless smoke test, `scripts/headless-smoke.sh`.

Exit code 0 means all checks passed; 1 means a check failed; 2 means setup failed. To see
that a check catches its regression, run the same executable with an older `RiMCP.dll` as
the second argument.
