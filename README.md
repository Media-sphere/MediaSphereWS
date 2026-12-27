<div align="center">

<img src="MediaSphereWS/wwwroot/images/logo.png" alt="MediaSphere Logo" width="96" height="96" />

# MediaSphere

**An all-in-one, self-hosted, probe-driven media discovery & download platform packed into a single lightweight Docker image.**

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 11" /></a> <a href="https://hub.docker.com/r/derfire/mediasphere"><img src="https://img.shields.io/badge/Docker-derfire%2Fmediasphere-2496ED?logo=docker&logoColor=white" alt="Docker" /></a> <a href="https://github.com/Media-sphere/Observatory"><img src="https://img.shields.io/badge/Plugins-Observatory-06B6D4" alt="Observatory" /></a> <a href="LICENSE"><img src="https://img.shields.io/badge/License-AGPL%20v3-blue.svg" alt="License: AGPL v3" /></a>
</p>

**English** · [Français](docs/README.fr.md)

</div>

<p align="center">
  <img src="docs/screenshots/home-desktop.png" alt="MediaSphere Home Desktop" width="100%" />
</p>

---

## ✨ Why MediaSphere?

**MediaSphere** was born from a simple idea: **you shouldn't have to deploy and maintain a sprawling multi-container stack just to search and download media.**

Everything lives in **one single lightweight Alpine .NET 11 container** with a low memory footprint:
- **No database** to configure or maintain (simple file-based storage).
- **No VPN required** when using debrider services (torrents and protected links are handled remotely over HTTPS).
- **Web client bundled directly** inside the server (currently built with Blazor, *WIP, may evolve later*).
- **One unified space**: inspired by astronomy, modular **probes** (plugins) connect to MediaSphere, which aggregates all those remote sites and sources into a single clean interface.

---

## 🚀 Features

### Media Types
- **Supported now**: Movies, Series, Anime, Books / Ebooks
- **Coming soon**: Music, Software, Games

### Capabilities
- **Plugin support**: extensible architecture powered by modular **probes** (Sources, Debriders, and soon Hosters) installable from Observatories.
- **Latest releases & unified enhanced search**: browse new releases and search across all installed sources at once, compensating for the often weak search engines of source sites.
- **Smart media aggregation** *(WIP, ongoing refactoring)*: groups duplicate releases, seasons, episodes, and book formats into unified entries.
- **Rule-based default selection** *(currently video only)*: define ordered preference rules (quality, release type, language, Multi) to automatically pre-select your preferred variant.
- **One-click full season download**: queue every episode of a season in a single click.
- **Custom multi-connection downloader**:
  - Parallel HTTP range connections
  - Configurable **RAM write cache** in **GB** for HDDs (can be disabled on SSDs)
  - Concurrent downloads support
  - Automatic retry on transient network drops
- **Download tracking**: follow active and finished downloads in real time, with the ability to cancel and automatically remove partial files.
- **Organized destination folders**: downloads are saved directly into configurable media-type folders (`Movies/`, `Series/`, `Anime/`, `Books/`), supporting relative and absolute paths with live writability checks.
- **Smart organization & renaming (Jellyfin / Plex ready)**: automatically creates `Show/Season XX/` folders for Series & Anime, with optional clean renaming for episodes and movies.
- **In-UI plugin management & configuration**: install, update, uninstall, restart, and configure probes directly from the web UI.
- **Responsive web interface** *(WIP, currently Blazor)*: works seamlessly on desktop and mobile.

---

## 🛰️ Probes & Observatory Ecosystem

MediaSphere's biggest strength is its modular plugin system, making it fast and straightforward to add support for any new site.

Plugins (*probes*) are organized into **2 types today (and soon 3)**:
1. **Sources**: fetch latest releases and search content across websites (e.g., `Wawacity`, `Nyaa.si`, `LibGen`, `Torrent9`).
2. **Debriders**: bypass hoster restrictions, resolve protected/redirector links, and quickly download torrents or classic links without a VPN (e.g., `AllDebrid`).
3. **Hosters** *(coming soon)*: connect directly to a file-hosting subscription without going through a debrider (e.g., `1fichier`).

### Observatory (Plugin Marketplace)

MediaSphere lets you subscribe to **Observatories**, which are remote plugin repositories (*almanacs*) used to install, update, and uninstall probes straight from the web interface:

- **Default Observatory**: `https://github.com/Media-sphere/Observatory`
- **Default Almanac URL**: `https://raw.githubusercontent.com/Media-sphere/Observatory/master/almanac.json`

> [!CAUTION]
> **Security warning:** Plugins are loaded dynamically as **`.dll` assemblies** inside the MediaSphere process, which means plugin code can execute arbitrary instructions on the server. Prefer keeping the default Observatory and **only add community Observatory repositories you fully trust**.

> [!WARNING]
> **No built-in authentication:** MediaSphere has no login system or database. Run it on your **local network only**, or place it behind a **reverse proxy with an authentication layer** (e.g., **TinyAuth**, Authelia, Authentik, etc.) if you expose it externally.

---

## 🗺️ Roadmap

- **Hoster plugins** (3rd plugin type for direct file-hoster subscriptions like `1fichier`)
- **Additional media types**: Music, Software, and Games
- **Automatic quality upgrades**
- **Series subscriptions** to automatically grab newly released episodes
- **Aggregation service refactoring** & improved matching rules *(WIP)*
- **Web client evolution** *(WIP)*
- **Sample / template plugin project** for developers

---

## 🐳 Quick Start (Docker)

The official image (`derfire/mediasphere:latest`) runs on **Alpine .NET 11** for a minimal image size and low memory footprint.

```yaml
services:
  mediasphere:
    container_name: "mediasphere"
    image: derfire/mediasphere:latest
    security_opt:
      - no-new-privileges:true
    cap_drop:
      - ALL
    read_only: true
    tmpfs:
      - /tmp
    ports:
      # Use 127.0.0.1:6780:8080 if exposed behind a local reverse proxy
      - 6780:8080
    volumes:
      - ./Data:/app/Data
      - /path/to/Movies:/app/Data/Medias/Movies:rw
      - /path/to/Series:/app/Data/Medias/Series:rw
      - /path/to/Anime:/app/Data/Medias/Anime:rw
      - /path/to/Books:/app/Data/Medias/Books:rw
    restart: unless-stopped
    dns:
      - 1.1.1.1
```

> **Notes:**
> - You can mount only `./Data:/app/Data`, or bind the media subfolders (`Movies`, `Series`, `Anime`, `Books`) separately directly to your existing library paths / NAS shares.
> - `dns: 1.1.1.1` (Cloudflare) is optional, but handy if certain domains are blocked by your ISP's DNS.
> - Media paths can be customized directly in **Settings -> Media Paths** (useful for single-mount Docker setups or LXC deployments).

Start the container:

```bash
docker compose up -d
```

Then open `http://localhost:6780`, navigate to **Observatory**, deploy the probes you need, configure them, and start exploring.

---

## 📚 Documentation

- **[Architecture Overview](docs/architecture.md)**: `MediaSphereCore`, `MediaSphereWS`, `Data/` layout, and `observatory_sync.py`.
- **[LXC Deployment Guide](docs/lxc.md)**: native Linux / Proxmox LXC deployment using systemd and custom media paths.
- **[Creating a Plugin](docs/plugins.md)**: interfaces, injectable host services, `manifest.json`, link types, and testing fixtures.

---

## 🛠️ Local Development

```bash
git clone https://github.com/Media-sphere/MediaSphereWS.git
cd MediaSphereWS

# Requires .NET 11 SDK
dotnet build MediaSphereWS.sln
dotnet run --project MediaSphereWS/MediaSphereWS.csproj

# Run tests (xUnit v3)
dotnet run --project MediaSphereWSTests/MediaSphereWS.Tests.csproj
```

---

## 🤝 Contributing

Contribution guidelines will be defined later. In the meantime, feel free to open an **issue** to report bugs or suggest features not already listed on the roadmap.

---

## 📄 License

This project is licensed under the **[GNU Affero General Public License v3.0 (AGPL-3.0)](LICENSE)** to prevent closed-source commercial exploitation.

MediaSphere does not host or distribute any media content; all content is fetched via third-party plugins configured by the user.
