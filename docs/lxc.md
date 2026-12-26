# LXC Deployment Guide

This guide covers deploying **MediaSphere** directly inside a Linux LXC container (for example on Proxmox VE) without Docker.

> **Tip:** If you prefer running Docker inside an LXC container, you can simply follow the Docker Compose setup in the [main README](../README.md).

---

## 1. Container Sizing & Prerequisites

Recommended minimal LXC container (Debian or Ubuntu):
- **CPU**: 1 to 2 cores
- **RAM**: 512 MB to 1 GB (increase if you enable a large RAM write cache for HDD downloads)
- **Disk**: 8 GB for OS, runtime, application binaries, and plugin DLLs
- **Storage mounts**: mount your NAS or host media folders inside the container (e.g. `/mnt/medias`)

On **Proxmox VE**, you can attach a host directory using a bind mount in `/etc/pve/lxc/<CTID>.conf`:

```text
mp0: /path/on/host/medias,mp=/mnt/medias
```

*(For unprivileged LXC containers, make sure the UID/GID inside the container has read/write permissions on the mounted directories.)*

---

## 2. Install .NET 11 & Publish MediaSphere

MediaSphere currently publishes prebuilt images to Docker Hub only. For a bare-metal or LXC setup, publish from source using the **.NET 11 SDK** (either inside the LXC or from another Linux machine of the same architecture).

Install dependencies and clone the repository:

```bash
sudo apt update
sudo apt install -y git ca-certificates

# Install the .NET 11 SDK (using Microsoft's official install script)
curl -fsSL https://dot.net/v1/dotnet-install.sh | sudo bash -s -- --channel 11.0 --install-dir /usr/share/dotnet
sudo ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet

git clone https://github.com/Media-sphere/MediaSphereWS.git /tmp/MediaSphereWS
cd /tmp/MediaSphereWS
```

Publish the server into `/opt/mediasphere`:

```bash
sudo mkdir -p /opt/mediasphere
sudo dotnet publish MediaSphereWS/MediaSphereWS.csproj -c Release -o /opt/mediasphere
```

Create a dedicated user and give it ownership of `/opt/mediasphere`:

```bash
sudo useradd --system --home /opt/mediasphere --shell /usr/sbin/nologin mediasphere
sudo chown -R mediasphere:mediasphere /opt/mediasphere
```

Make sure the `mediasphere` user can also write to your media mount (adjust UID/GID or group to match your storage setup):

```bash
# Example if using a shared media group
sudo usermod -aG media mediasphere
```

---

## 3. Create a systemd Service

Create `/etc/systemd/system/mediasphere.service`:

```ini
[Unit]
Description=MediaSphere Web Server
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=mediasphere
Group=mediasphere
WorkingDirectory=/opt/mediasphere
ExecStart=/usr/bin/dotnet /opt/mediasphere/MediaSphereWS.dll
Environment=ASPNETCORE_URLS=http://0.0.0.0:6780
Environment=DOTNET_ENVIRONMENT=Production
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
```

Enable and start the service:

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now mediasphere
sudo systemctl status mediasphere
```

Logs can be inspected with:

```bash
journalctl -u mediasphere -f
```

---

## 4. Configure Custom Media Paths

Open `http://<lxc-ip>:6780/settings` in your browser and scroll to **Media Paths**.

Replace the default relative paths (`./Data/Medias/...`) with your absolute mounted paths, for example:
- **Movies**: `/mnt/medias/Movies`
- **Series**: `/mnt/medias/Series`
- **Anime**: `/mnt/medias/Anime`
- **Books**: `/mnt/medias/Books`
- **Music**: `/mnt/medias/Music`
- **Software**: `/mnt/medias/Software`
- **Videos**: `/mnt/medias/Videos`

Each field is validated automatically when the page loads and whenever you edit a path and leave the field:
- **Green**: the directory exists and is writable.
- **Amber**: the directory does not exist yet, but its parent directory is writable (it will be created automatically on the first download).
- **Red**: the path is invalid, points to a file, or MediaSphere lacks write permissions.

Click **Save Changes** at the top of the page when you are done.

> **Notes:**
> - Application state (`config.json`, `Plugins/`, `Configs/`, and `Keys/`) always stays under `/opt/mediasphere/Data`.
> - If a media path is left empty, MediaSphere refuses to start that download rather than falling back to a default folder.
> - You can also edit `/opt/mediasphere/Data/config.json` directly under the `MediaPaths` object and restart the service.

---

## 5. Updating MediaSphere

To update to a newer release while keeping your `Data/` folder (config, keys, and installed plugins) intact:

```bash
cd /tmp/MediaSphereWS
git fetch --tags
git checkout v1.9.0   # Replace with the target version tag

sudo systemctl stop mediasphere
sudo dotnet publish MediaSphereWS/MediaSphereWS.csproj -c Release -o /opt/mediasphere
sudo chown -R mediasphere:mediasphere /opt/mediasphere
sudo systemctl start mediasphere
```

`dotnet publish` overwrites the binaries without deleting `/opt/mediasphere/Data`.

---

## 6. Security & DNS Tips

- **No built-in authentication**: keep MediaSphere on your local network only, or put it behind a reverse proxy with authentication (such as TinyAuth, Authelia, or Authentik).
- **Blocked domains**: if your ISP blocks certain source domains, configure Cloudflare (`1.1.1.1`) or Quad9 (`9.9.9.9`) DNS on the LXC container network interface.
