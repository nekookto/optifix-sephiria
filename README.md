# OptiFix (Power Saver)

Workshop title: "OptiFix - Power Saving and Heat Reduction!". The mod id (`inuok.powersaver`), DLL and code still use the old Power Saver name so saved settings carry over.

A Workshop DLL mod for Sephiria 1.1.5 that cuts CPU and GPU work. Every change is made at runtime and undone when the mod is unloaded. No game files are patched.

The mod switches on when you enter a world (DLL mods don't run on the title screen). All options are under Mod Options › OptiFix in game and take effect immediately.

## Options

The menu is translated into all 15 game languages (`package/Localization`). Long labels shrink to fit on one line, and are cut off with an ellipsis if they still don't fit.

| Option | Default | What it does |
| --- | --- | --- |
| Frame rate cap | Game setting | 30/40/50/60/75/90/120 fps or half refresh rate. Works with VSync on: caps that divide the refresh rate evenly use a VSync interval, and other caps switch to a timed limit. |
| Background FPS | 15 fps | Throttles the game while it's unfocused. Never drops below 30 fps while other players are connected. |
| Worker threads | 4 | Unity starts one job worker thread per logical CPU minus one. This game's jobs are tiny, so most of those threads just wake up and sleep again every frame, which keeps cores out of low-power states. Set it back to "Game setting" if you notice any stutter. |
| Render resolution | 50% | Renders the game world at 75/67/50/33/25% and upscales it, while the UI stays at full resolution. The game's art is 180 pixels tall, so even 25% at 1440p keeps every art pixel. Works around a Unity 2D renderer bug that otherwise leaves the picture in the bottom-left corner. |
| Upscaling | Sharp (pixel) | Nearest neighbour, with the render height rounded to a whole multiple of the art's 180 rows so every art pixel stays a crisp square. Unity normally ignores this setting in 2D games and always uses bilinear; the mod fixes that. "Smooth" is bilinear at exactly the chosen percentage. |
| Disable HDR | On | Renders into 8-bit colour buffers instead of packed floating-point (R11G11B10) ones. This is internal precision, not HDR monitor output. Bright glows can bloom slightly less. |
| Screen effects | Only when visible | The glitch/distortion full-screen passes normally run every frame even when invisible. This runs them only while an effect is playing. |

Always on, with no menu entry:

- **Solo network skip.** In solo play the host sends network state to its own local client, which ignores it. This skips the send. Serialization still runs, so friends can join mid-session, and it does nothing once anyone else is connected.
- **Redundant setters.** Shadows and position-sync components only write when their value actually changes.

### Diagnostics build

`dotnet build PowerSaver.csproj -c Release -p:DiagnosticsBuild=true` (output in `obj/diagnostics/bin`) adds the developer options: 2D lighting resolution, bloom, film grain and chromatic aberration, skipping faded-out UI, the profiler overlay/log/script timing, and the power test. The power test measured no saving from the lighting, bloom and faded-UI options, so the release build leaves them at the game's values.

## Recommended for low power

Render resolution is the only GPU setting that made a measurable difference. Power test on an RTX 3060 Laptop GPU at 3440x1440 and 100 Hz (GPU board power, standing still in a room):

| Setting | GPU power |
| --- | --- |
| Game as shipped (100%) | 44 W |
| Render resolution 50% | 30 W |
| Render resolution 25% | 29 W |
| 25% plus lighting 50%, bloom quarter or off, or skipping faded UI | 29 W (no further change) |

The same GPU uses about 20 W on the Windows desktop with the game closed, so 50% removes about 60% of what the game adds. What's left is mostly the driver holding the GPU memory at full speed while a game is running. Lowering the frame rate cap is the only other big saving. Run the power test yourself, because results on weaker or integrated GPUs may differ.

## Multiplayer

The manifest uses `"installation": "local_only"`, so only the person who wants it needs it. A **local** test package (`-workshop_local` or the `WorkshopLocal` folder) turns off online multiplayer. Publish to the Workshop to use it in co-op.

## Build and test

```powershell
dotnet build PowerSaver.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Sephiria"
python pack.py
$package = (Resolve-Path .\package).ProviderPath
$steam = (Get-Process steam | Select-Object -First 1).Path
Start-Process -FilePath $steam -ArgumentList ('-applaunch 2436940 -workshop_local="' + $package + '"')
```

If you omit `-p:GameDir`, it defaults to `..\..\Sephiria-game\Sephiria`.

Check Player.log for `[PowerSaver]` lines. Each feature logs whether it installed, and a failure in one feature doesn't stop the others.

## Workshop page

- `python workshop/listing.py` writes the title and description in 15 languages into `package/metadata.json` (plain text, shown in the in-game mod panel; Steam uses en-US on upload) and Steam BBCode versions to `workshop/description/<lang>/title.txt` and `description.txt`. After uploading, paste them into the Workshop page's per-language title and description fields.
- `python workshop/images.py` draws `package/thumbnail.png` (the preview) and the gallery images in `workshop/gallery/`. Add the gallery images on the Workshop page under "Add/edit images & videos".
