<div align="center">
  <img src=".github/assets/social-banner.png" alt="NiteSteam Banner" width="100%" />

  # NiteSteam

  **All-in-One Steam Hub for Playnite — Patch Notes, Reviews & Trends, Tech/Deck Check, Live Players & Workshop Mods**

  [![Build](https://github.com/NiteForge/NiteSteam/actions/workflows/build.yml/badge.svg)](https://github.com/NiteForge/NiteSteam/actions/workflows/build.yml)
  [![Release](https://github.com/NiteForge/NiteSteam/actions/workflows/release.yml/badge.svg)](https://github.com/NiteForge/NiteSteam/actions/workflows/release.yml)
  [![GitHub Release](https://img.shields.io/github/v/release/NiteForge/NiteSteam?include_prereleases&label=Version&color=brightgreen&logo=github)](https://github.com/NiteForge/NiteSteam/releases/latest)
  [![Playnite](https://img.shields.io/badge/Playnite-10%2B-f8b700?logo=gamepad&logoColor=white)](https://playnite.link)
  [![License](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
  [![Support](https://img.shields.io/badge/Support-donate.goover.dev-ff69b4?logo=ko-fi&logoColor=white)](https://donate.goover.dev)
</div>

---

## ✨ Features (5 Modular Steam Integrations)

Every module can be toggled individually in **Playnite → Add-ons → Generic → NiteSteam** and uses official, keyless Steam APIs with 50-item batching:

1. **Patch Notes & Steam Announcements** (`ISteamNews/GetNewsForApp/v2`)
   - Cleanly formatted patch notes directly inside Playnite, with a **New Patch Available** indicator since your last play session and optional startup notifications for installed Steam games.
2. **Reviews & 30-Day Trend** (`store.steampowered.com/appreviews`)
   - Displays all-time vs. recent 30-day review scores, highlights sharp review drops (≥15% drop warning), and shows the top helpful user reviews in your chosen language.
3. **Tech & Compatibility Check** (`IStoreBrowseService/GetItems/v1`, 50 games per request)
   - Detects **Steam Deck** (Verified / Playable / Unsupported), **Controller Support** (Xbox / DualSense), **Family Sharing**, **Steam Cloud**, **Achievements**, **Workshop**, **Trading Cards**, **HDR**, and **VAC Anti-Cheat**.
4. **Live Concurrent Player Count** (`ISteamUserStats/GetNumberOfCurrentPlayers/v1`)
   - Shows real-time concurrent Steam players for any game with a configurable low-player warning threshold.
5. **Local Steam Workshop Mods Overview**
   - Scans your local Steam library `appworkshop_*.acf` manifests and batch-resolves mod titles, update dates, and disk usage (MB/GB) via `ISteamRemoteStorage/GetPublishedFileDetails/v1`.

### Theme Integration
Themes can embed the clickable `NiteSteamBadges` custom control (`SourceName="NiteSteam"`) or bind directly to `NiteSteam` settings properties (`HasData`, `ReviewSummaryBadge`, `PlayersBadge`, `DeckBadge`, `WorkshopBadge`, `HasNewPatchBadge`).

---

## 🔧 Related NiteForge Addons
- **[CheckDLC Reforged](https://github.com/NiteForge/CheckDLC)** — Fast batch DLC & ownership checker for Steam, GOG, Epic, EA, PSN, and Nintendo.
- **[NiteMetrics](https://github.com/NiteForge/NiteMetrics)** — Lightweight anti-cheat-safe ETW FPS & hardware telemetry companion.
- **[GameActivity Reforged](https://github.com/NiteForge/GameActivity)** — Session play-time & hardware telemetry history for Playnite.

---

## 🤝 Contributors & Support
See [CONTRIBUTORS.md](CONTRIBUTORS.md). If you enjoy my Playnite plugins, you can support development at [donate.goover.dev](https://donate.goover.dev).
