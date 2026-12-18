# Creating a Plugin

[← Back to README](../README.md)

Building a new probe (plugin) for MediaSphere is quick and lightweight.

> *A dedicated sample / template plugin project will be published soon.*

---

## Getting Started

1. Create a **.NET 11** class library referencing **`MediaSphereCore`**.
2. Add a **`manifest.json`** file describing the plugin (`id`, `name`, `description`, `type`, `version`, `minServerVersion`, `deprecated`).
3. Inherit from **`PluginBase`** and implement either `ISourcePlugin` or `IDebriderPlugin`.
4. Set `<CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>` in your `.csproj` so third-party NuGet dependencies are packaged alongside your plugin DLL.

> **Note:** When packaging a plugin for an Observatory, exclude `MediaSphereCore.dll`, as the host server provides it at runtime.

### Example `manifest.json`

```json
{
  "id": "MySourcePlugin",
  "name": "My Source",
  "description": "Short description of what this probe does.",
  "type": "Sources",
  "version": "1.0.0",
  "minServerVersion": "1.7.0",
  "deprecated": false
}
```

---

## Core Interfaces

| Type | Purpose |
| :--- | :--- |
| `PluginBase` / `IPlugin` | Base metadata (`Name`, `Description`, `Version`), `IsReady` state, and `OnStatusChanged` event |
| `ISourcePlugin` | Source probe: `GetSupportedMediaTypes`, `CanSearch`, `CanGetLatests`, `GetLatestsAsync`, `SearchAsync`, `GetMediaDetailsAsync` |
| `IDebriderPlugin` | Debrider probe: `CanDebride(MediaLink)` and `DebrideAsync(MediaBase, CancellationToken)` |
| `IAsyncInitializable` | Optional async startup initialization (`InitializeAsync`) and UI-triggered `RestartAsync` |
| `IConfigurablePlugin<TConfig>` | Typed configuration object automatically rendered in the UI via standard `[Display(Name, Description, Prompt, GroupName)]` attributes |

### Configuration UI Tips

Decorate properties on your `TConfig` class with standard `System.ComponentModel.DataAnnotations.DisplayAttribute`:
- Supported property types: `string`, `int`, `long`, `bool`, `enum`, and nullable `enum?`.
- Properties sharing the same `GroupName` are grouped visually into a dedicated card (and rendered as a compact toggle grid if all properties in the group are `bool`).
- Nullable `enum?` properties automatically include an empty/unset option in the dropdown.

---

## Available Host Services (Dependency Injection)

You can request any of these services in your plugin constructor:

| Service | Purpose |
| :--- | :--- |
| `IHttpService` | Shared HTTP client pre-configured with MediaSphere's User-Agent |
| `IPluginService` | Load/save plugin configuration and schedule recurring background tasks (`ScheduleRecurring` / `Unschedule`) |
| `IVideoMediaInfoParserService` | Parse raw video release titles into structured quality, release type, codec, languages, and season/episode info |
| `ILogger<T>` | Standard .NET structured logging |

---

## Testing Plugins Independently

You can create a standalone xUnit v3 test project referencing your plugin `.csproj` and reuse the built-in fixtures from `MediaSphereCore.Testing`:
- `RealHttpService`: real `HttpClient`-backed `IHttpService` for live integration testing
- `FakePluginService`: no-op `IPluginService` implementation

---

## Link Types

Always construct `MediaLink` instances via the strongly typed factory methods:
- `MediaLink.CreateDirect(url, DirectLinkType.Raw)`: unprotected direct HTTP download (bypasses debriders)
- `MediaLink.CreateDirect(url, DirectLinkType.Hoster)`: hoster / protected link requiring a debrider
- `MediaLink.CreateTorrent(url, TorrentLinkType.Magnet)`: magnet link
- `MediaLink.CreateTorrent(url, TorrentLinkType.TorrentFile)`: `.torrent` file URL
