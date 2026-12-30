# OptiFix

A Workshop DLL mod for Sephiria 1.1.5 that cuts CPU and GPU work at runtime without patching game files (undone when unloaded). All options are under **Mod Options › OptiFix** and apply immediately when you enter a world (DLL mods don't run on the title screen).

> `modId` stays `inuok.powersaver` so saved settings carry over and Workshop updates stay compatible.

## Options

Translated into all 15 game languages (`package/Localization`).

| Option | Default | What it does |
| --- | --- | --- |
| Frame rate cap | Game setting | 30/40/50/60/75/90/120 fps or half refresh rate. Works with VSync on (uses a VSync interval when divisible, otherwise a timed limit). |
| Background FPS | 15 fps | Throttles while unfocused. Never drops below 30 fps in multiplayer. |
| Worker threads | 4 | Cuts Unity's idle job worker threads so cores can sleep. Set to "Game setting" if you notice stutter. |
| Render resolution | 50% | Renders the world at 75/67/50/33/25% while keeping the UI at full resolution. At 1440p, even 25% retains every pixel of the game's 180p art. Works around a Unity 2D renderer bug that leaves the picture in the bottom-left corner. |
| Upscaling | Sharp (pixel) | Nearest-neighbour, snapping height to a multiple of 180 rows (fixes Unity 2D forcing bilinear). "Smooth" uses bilinear at the exact percentage. |
| Disable HDR | On | Uses 8-bit internal colour buffers instead of R11G11B10 (not monitor HDR output). Bright glows bloom slightly less. |
| Screen effects | Only when visible | Runs the glitch/distortion full-screen passes only while an effect is active instead of every frame. |

Always on (no menu entry):

- **Solo network skip:** Skips sending host network updates to your own local client while playing solo (serialization still runs so friends can join mid-session).
- **Redundant setters:** Shadows and position-sync components only write when values change.

## Power measurements

RTX 3060 Laptop GPU, 3440×1440 @ 100 Hz, standing still in a room (desktop idle is ~20 W):

| Setting | GPU power |
| --- | --- |
| Default (100%) | 44 W |
| Render resolution 50% | 30 W |
| Render resolution 25% | 29 W |
| 25% + lighting 50%, bloom quarter/off, or skip faded UI | 29 W |

Render resolution (50%) cuts ~60% of the power the game adds over desktop idle; lowering the frame rate cap is the only other major saving. Lighting, bloom, and faded-UI toggles showed no gain here, so they're only in the diagnostics build. Results may differ on weaker or integrated GPUs.

## Multiplayer

Uses `"installation": "local_only"`, so friends don't need it. Local test packages (`-workshop_local` / `WorkshopLocal`) disable online play; publish to the Workshop for co-op.

## Build and test

```powershell
dotnet build OptiFix.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Sephiria"
python pack.py
$package = (Resolve-Path .\package).ProviderPath
$steam = (Get-Process steam | Select-Object -First 1).Path
Start-Process -FilePath $steam -ArgumentList ('-applaunch 2436940 -workshop_local="' + $package + '"')
```

Omitting `-p:GameDir` defaults to `..\..\Sephiria-game\Sephiria`. Pass `-p:DiagnosticsBuild=true` (output in `obj/diagnostics/bin`) to enable developer options (lighting/bloom/grain/faded-UI toggles, profiler, and power test). Check `Player.log` for `[OptiFix]` lines to verify each feature loaded.

## Workshop page

- `python workshop/listing.py` writes titles/descriptions in 15 languages to `package/metadata.json` and Steam BBCode copies to `workshop/description/<lang>/`.
- `python workshop/images.py` generates `package/thumbnail.png` and `workshop/gallery/`.
