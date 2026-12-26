# Changelog

All notable changes to **NiteSteam** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Initial release of **NiteSteam** (`v1.0.0`) — an all-in-one modular Steam hub for Playnite with zero API key required:
  - **Patch Notes & News** (`ISteamNews/GetNewsForApp/v2`): Cleanly formatted patch notes per game, "New Patch Available" badge since last played, and optional startup notifications for installed Steam games.
  - **Reviews & Trend** (`store.steampowered.com/appreviews`): Overall vs. 30-day recent review scores, automatic review-trend drop warning (≥15% drop), and top helpful user reviews.
  - **Tech & Compatibility** (`IStoreBrowseService/GetItems/v1`, 50-item batching): Steam Deck compatibility, Controller support (Xbox/DualSense), Family Sharing, Steam Cloud, Achievements, Workshop, Trading Cards, HDR, and VAC anti-cheat detection.
  - **Live Player Count** (`ISteamUserStats/GetNumberOfCurrentPlayers/v1`): Real-time concurrent player count with configurable low-player warning threshold.
  - **Local Steam Workshop Mods**: Reads installed `appworkshop_*.acf` manifests across all Steam library folders and batch-resolves mod titles/update timestamps via `ISteamRemoteStorage/GetPublishedFileDetails/v1`.
  - **Modern Dark-Gold UI & Theme Integration**: Tabbed `NiteSteamGameView` modal, embeddable `NiteSteamHubPanel` tab control for Playnite themes, full 2-column `NiteSteamSettingsView`, clickable `NiteSteamBadges` custom theme control, optional Playnite tag synchronization, and English/German localization.
