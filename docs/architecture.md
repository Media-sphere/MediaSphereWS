# Architecture Overview

[← Back to README](../README.md)

MediaSphere is designed as a single lightweight container with zero external database dependency. The solution centers around two main .NET 11 projects and a simple file-based data layout.

---

## Core Projects

- **`MediaSphereCore`**: Shared contract library acting as the bridge between the web server and plugins:
  - Plugin interfaces (`IPlugin`, `ISourcePlugin`, `IDebriderPlugin`, `IAsyncInitializable`, `IConfigurablePlugin<TConfig>`, `PluginBase`)
  - Media models (`MediaBase`, `MovieMedia`, `SeriesMedia`, `AnimeMedia`, `EpisodeMedia`, `BookMedia`)
  - Link types (`MediaLink`, `LinkProtocol`, `DirectLinkType`, `TorrentLinkType`)
  - Shared services interfaces, enums, helpers, and reusable testing fixtures (`MediaSphereCore.Testing`)

- **`MediaSphereWS`**: The all-in-one server:
  - Bundled web UI *(WIP, currently Blazor Server)*
  - Dynamic plugin loader & lifecycle manager (via `McMaster.NETCore.Plugins`)
  - Media aggregation service *(WIP, ongoing refactoring)* & rule-based preferences engine
  - Custom multi-connection HTTP downloader with configurable RAM write cache
  - Background workers (debriding queue, download queue, recurring plugin tasks)

- **`observatory_sync.py`**: Automation script run by GitHub Actions CI to build, package (`.zip`, excluding `MediaSphereCore.dll`), and automatically publish new plugin versions to the [Observatory](https://github.com/Media-sphere/Observatory) repository.

---

## `Data/` Directory Layout

When running in Docker (recommended), all persistent data lives under `/app/Data`:

```text
Data/
├── config.json    # Main MediaSphere settings (auto-updated from the UI, also editable directly)
├── Plugins/       # Installed plugin binaries (.dll files, grouped by Sources/ & Debriders/)
├── Configs/       # Plugin configuration files (kept separate so reinstalling preserves your config)
├── Medias/        # Downloaded files grouped by type (Movies/, Series/, Anime/, Books/)
└── Keys/          # Data protection keys
```

### Why `Plugins/` and `Configs/` Are Separate

Uninstalling and reinstalling a plugin only touches `Data/Plugins/`. Because its configuration JSON is stored independently under `Data/Configs/`, your settings (API keys, domain URLs, category preferences) are preserved automatically.
