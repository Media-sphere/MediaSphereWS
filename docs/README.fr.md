<div align="center">

<img src="../MediaSphereWS/wwwroot/images/logo.png" alt="Logo MediaSphere" width="96" height="96" />

# MediaSphere

**Une plateforme tout-en-un, auto-hébergée et pilotée par sondes (plugins) pour découvrir et télécharger vos médias, dans une seule image Docker légère.**

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 11" /></a> <a href="https://hub.docker.com/r/derfire/mediasphere"><img src="https://img.shields.io/badge/Docker-derfire%2Fmediasphere-2496ED?logo=docker&logoColor=white" alt="Docker" /></a> <a href="https://github.com/Media-sphere/Observatory"><img src="https://img.shields.io/badge/Plugins-Observatory-06B6D4" alt="Observatory" /></a> <a href="../LICENSE"><img src="https://img.shields.io/badge/License-AGPL%20v3-blue.svg" alt="License: AGPL v3" /></a>
</p>

[English](../README.md) · **Français**

</div>

<p align="center">
  <img src="screenshots/home-desktop.png" alt="Accueil MediaSphere Desktop" width="100%" />
</p>

---

## ✨ Pourquoi MediaSphere ?

**MediaSphere** est né d'un constat simple : **pas besoin de déployer une stack complète de dizaines de conteneurs juste pour chercher et télécharger des médias.**

Tout tient dans **une seule image Alpine .NET 11 légère** à faible empreinte mémoire :
- **Aucune base de données** à installer ou maintenir (stockage simple par fichiers).
- **Aucun VPN nécessaire** avec les débrideurs (les torrents et liens protégés passent en HTTPS via le débrideur).
- **Client web inclus directement** dans le serveur (actuellement en Blazor, *WIP, susceptible d'évoluer*).
- **Un univers unifié** : sur le thème spatial, des **sondes** (*probes* / plugins) se connectent à MediaSphere, qui agrège toutes ces sources et connexions en un seul endroit commun.

---

## 🚀 Fonctionnalités

### Types de médias
- **Supportés actuellement** : Films, Séries, Animés, Livres / Ebooks
- **À venir** : Musiques, Logiciels, Jeux

### Fonctionnalités principales
- **Support des plugins** : architecture extensible pilotée par des **sondes** modulaires (Sources, Débrideurs, et bientôt Hosters) installables via les Observatoires.
- **Nouveautés & recherche améliorée unifiée** : parcourez les dernières sorties et recherchez sur toutes vos sources en même temps, pour pallier les moteurs de recherche souvent limités des sites sources.
- **Agrégation intelligente** *(WIP, refacto en cours)* : regroupe les doublons, saisons, épisodes et formats de livres en fiches propres.
- **Sélection par défaut selon vos préférences** *(vidéo uniquement pour le moment)* : définissez vos règles de priorité (qualité, type de release, langue, Multi) pour pré-sélectionner automatiquement votre version favorite.
- **Téléchargement d'une saison complète en un clic**.
- **Downloader maison multi-connexions** :
  - Connexions parallèles (plages d'octets HTTP)
  - **Cache d'écriture en RAM réglable au Go près** pour les HDD (désactivable sur SSD)
  - Support des **téléchargements simultanés**
  - Reprise automatique sur coupure réseau transitoire
- **Suivi des téléchargements** : progression en temps réel avec possibilité d'annuler en supprimant le fichier partiel.
- **Dossiers de téléchargement organisés** : classement direct par type de média (`Movies/`, `Series/`, `Anime/`, `Books/`) avec chemins configurables (relatifs ou absolus) et vérification automatique des droits d'écriture.
- **Organisation & renommage intelligents (compatible Jellyfin / Plex)** : création automatique des dossiers `Show/Season XX/` pour les séries et animés, et renommage optionnel propre des épisodes et des films.
- **Installation, mises à jour et config des plugins dans l'interface web** : gestion des sondes directement depuis l'interface web.
- **Interface web responsive** *(WIP, actuellement Blazor)* : utilisable sur ordinateur comme sur téléphone.

---

## 🛰️ Sondes & Écosystème Observatory

Le gros point fort de MediaSphere est son système de plugins modulaire, qui permet d'ajouter rapidement le support d'un nouveau site.

Les plugins (*probes*) sont divisés en **2 types aujourd'hui (et bientôt 3)** :
1. **Sources** : récupèrent les nouveautés et permettent de chercher du contenu sur les sites (ex. `Wawacity`, `Nyaa.si`, `LibGen`, `Torrent9`).
2. **Débrideurs** : contournent les restrictions des hébergeurs, résolvent les liens protégés / redirecteurs et téléchargent rapidement torrents et liens classiques sans VPN (ex. `AllDebrid`).
3. **Hosters** *(à venir)* : permettront d'utiliser directement un abonnement à un hébergeur de fichiers sans débrideur (ex. `1fichier`).

### Observatory (catalogue de plugins)

MediaSphere permet d'ajouter des **Observatoires**, dépôts distants de sondes/plugins (*almanacs*) pour installer, mettre à jour et désinstaller vos plugins directement depuis l'interface web :

- **Observatory par défaut** : `https://github.com/Media-sphere/Observatory`
- **URL de l'Almanac par défaut** : `https://raw.githubusercontent.com/Media-sphere/Observatory/master/almanac.json`

> [!CAUTION]
> **Avertissement de sécurité :** les plugins sont chargés dynamiquement sous forme de **DLLs** dans le processus MediaSphere, ce qui signifie que leur code peut exécuter n'importe quelle action sur le serveur. Il est fortement conseillé de conserver l'Observatory par défaut et de n'ajouter **que des dépôts communautaires de confiance**.

> [!WARNING]
> **Aucune authentification intégrée :** MediaSphere ne comporte ni base de données ni système de connexion. Faites-le tourner **localement uniquement**, ou placez-le derrière un **reverse proxy avec page d'authentification** (ex. **TinyAuth**, Authelia, Authentik, etc.) si vous l'exposez.

---

## 🗺️ Roadmap

- **Plugins Hosters** (3ᵉ type de plugin pour utiliser directement un abonnement type `1fichier`)
- **Nouveaux types de médias** : Musiques, Logiciels et Jeux
- **Mise à niveau automatique de qualité**
- **Abonnements aux séries** pour récupérer automatiquement les nouveaux épisodes
- **Refacto du service d'agrégation** & amélioration des règles de fusion *(WIP)*
- **Évolution du client web** *(WIP)*
- **Projet de plugin d'exemple / template** pour les développeurs

---

## 🐳 Démarrage rapide (Docker)

L'image officielle (`derfire/mediasphere:latest`) repose sur **Alpine .NET 11** pour une empreinte disque et mémoire réduite.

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
      # Utilisez 127.0.0.1:6780:8080 si vous passez par un reverse proxy local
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

> **À noter :**
> - Vous pouvez simplement bind `./Data:/app/Data`, mais il est pratique de bind séparément les sous-dossiers de médias (`Movies`, `Series`, `Anime`, `Books`) directement vers votre NAS ou médiathèque.
> - `dns: 1.1.1.1` (Cloudflare) n'est pas obligatoire, mais utile si certains domaines sont bloqués par le DNS de votre FAI.
> - Les chemins des médias sont configurables directement dans **Settings -> Media Paths** (pratique pour un montage Docker unique ou un déploiement LXC).

Lancez le conteneur :

```bash
docker compose up -d
```

Ouvrez `http://localhost:6780`, allez dans **Observatory**, déployez et configurez vos sondes, et commencez à explorer.

---

## 📚 Documentation

- **[Architecture Overview](architecture.md)** *(EN)* : `MediaSphereCore`, `MediaSphereWS`, structure de `Data/` et `observatory_sync.py`.
- **[LXC Deployment Guide](lxc.md)** *(EN)* : déploiement natif dans un conteneur LXC (Proxmox / systemd) avec chemins médias personnalisés.
- **[Creating a Plugin](plugins.md)** *(EN)* : interfaces, services injectables, `manifest.json`, types de liens et fixtures de test.

---

## 🛠️ Développement local

```bash
git clone https://github.com/Media-sphere/MediaSphereWS.git
cd MediaSphereWS

# Prérequis : SDK .NET 11
dotnet build MediaSphereWS.sln
dotnet run --project MediaSphereWS/MediaSphereWS.csproj

# Lancer les tests (xUnit v3)
dotnet run --project MediaSphereWSTests/MediaSphereWS.Tests.csproj
```

---

## 🤝 Contributions

Les modalités de contribution seront définies plus tard. En attendant, vous pouvez ouvrir une **issue** pour signaler un bug ou proposer une fonctionnalité qui n'est pas encore dans la roadmap.

---

## 📄 Licence

Ce projet est distribué sous licence **[GNU Affero General Public License v3.0 (AGPL-3.0)](../LICENSE)** afin d'empêcher toute exploitation commerciale propriétaire.

MediaSphere n'héberge aucun contenu média ; tout contenu est récupéré via des plugins tiers configurés par l'utilisateur.
