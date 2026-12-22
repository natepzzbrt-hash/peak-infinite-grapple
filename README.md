# Infinite Grapple for PEAK

An infinite grappling hook with real rope swinging, plus poop, eating it, and a diarrhea rocket.

- `docs/` is the website, served by GitHub Pages. `docs/InfiniteGrapple.zip` is the mod, `docs/Install-InfiniteGrapple.bat` installs it and BepInEx for you.
- `mod/` is the source: a BepInEx 5 plugin.

## Controls

| Key | Does |
| --- | --- |
| F | Hook, press again to let go |
| Space / Ctrl | Reel in / more rope |
| P | Tap to poop, hold 2 seconds for the rocket |
| E, then left click | Pick up your poop, then eat it |

Settings: `BepInEx/config/infinitegrapple.peak.cfg`.

## Build

You need the .NET 8 SDK and your own copy of PEAK. No game files are included here.

    dotnet build mod -c Release -p:PeakDir="C:\path\to\PEAK"

Tested solo on PEAK 3.2.0. Multiplayer visuals are not yet tested in a full lobby.
Unofficial fan mod, built with AI (Claude).
