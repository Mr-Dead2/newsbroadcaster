# NewsBroadcaster test harness

There is no Rust server here, so this folder lets you check the plugin before deploying it:

1. **Strict compile.** `NewsBroadcaster.cs` is compiled the way Oxide sees it: C# 6 and C# 7 language level, .NET Framework 4.8 API surface. It builds against stand-ins (`Stubs/`) that mirror the real signatures of Oxide (`RustPlugin`, timers, lang, permissions, data files, web requests), Rust (`BasePlayer` with the `EncryptedValue<ulong>` user id, items, effects, console args, `Facepunch.Pool`) and Oxide's CUI classes. The unmodified 1.2.0 plugin compiles cleanly against them, which is how the stand-ins were checked.
2. **Functional tests** (`Harness/Tests.cs`). They drive the plugin like a server would: hooks, console/chat commands, button commands, timers, config and data loading, rewards, Discord payloads. They also count what a screen costs (UI elements per page), check that every pooled list is given back and that the plugin stays free of LINQ. Scheduled posts have a part of their own (`ScheduledPosts`): the plugin's clock is the real one, so `DaysPass` moves the times a draft waits for back instead of waiting, and the repeat dates are compared with a day-by-day count, also in a time zone that changes its clocks. Two stress sections look for crashes: every console command is called with junk arguments by the server console, a player without permission, a player and an admin, and every screen and command is walked through under bad config values (zero or negative numbers, missing texts, no themes). A simulated client keeps the live CUI tree per player and flags elements with unknown parents or duplicate names, and translucent rounded-corner pieces (the game blends those differently from panels, so they show as light squares). It also counts cursor grabs: Rust recentres the mouse whenever a cursor element appears while none is open, so a redraw that recreates the menu's root shows up there. The stand-in for Oxide's CUI writes the same JSON as the real library (nulls and defaults left out, `\n` turned into a line break), and the simulated client fails the way the game does: an `AddUI` call with a text that ends in a backslash is dropped, because the game's JSON reader cannot parse it. The screenshot renderer uses the game's default offsets (`offsetmax` "1 1" when it is not given).
3. **Screenshots** (`render/`). CUI snapshots are drawn in Chromium on a 1280x720-unit canvas scaled to 1920x1080, with Roboto Condensed, rich text, scroll views and outlines, to show what players will see. Formatting tags are read like the game does: lower case only, and only when every tag of a text is closed; otherwise the screenshot shows the tags too.

4. **Animation video** (`render/anim.js`). The harness records one player's UI at points in time (`Harness.dll animation`). The player redraws each video frame applying every element's `fadeIn`/`fadeOut` the way the client does. A cursor shows the clicks, and ffmpeg encodes MP4 + GIF.

5. **In-game test helper.** `tools/ingame-test/NewsBroadcasterTest.cs` (a plugin for a real test server, see its README) is compiled as C# 6 and C# 7 too, and its commands are run against the plugin in the "In-game test helper" section. The stand-in for `Interface.CallHook` calls hooks on it like Oxide calls them on every loaded plugin.

```bash
./run.sh            # compile checks + tests
./run.sh previews   # + screenshots in out/png
./run.sh video      # + animation preview in out/anim (needs ffmpeg)
./run.sh bench      # time and memory per screen, per save and per broadcast (plugin code only)
```

Needs the .NET 8 SDK (`apt install dotnet-sdk-8.0`). Screenshots also need Node with Playwright/Chromium and the `fonts-roboto-unhinted` package. To check another copy of the plugin: `dotnet build Plugin/Plugin.csproj -p:PluginFile=/path/to/NewsBroadcaster.cs`.

The stand-ins are not the real game. Always do a final check on a server: `oxide.reload NewsBroadcaster`.
