# Changelog

All notable changes to **NiteSteam** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- **Module 6: Steam Screenshots & Trailers (`Media` / `Medien` Tab)**: Added `include_screenshots` and `include_trailers` to the existing 50-item `IStoreBrowseService/GetItems/v1` batch call (zero extra HTTP requests), displaying a clickable trailer & high-res screenshot gallery inside both `NiteSteamHubControl` and `NiteSteamGameView`, with a dedicated toggle in Settings.
- Initial release of **NiteSteam** (`v1.0.0`) — an all-in-one modular Steam hub for Playnite with zero API key required:
  - **Patch Notes & News** (`ISteamNews/GetNewsForApp/v2`): Cleanly formatted patch notes per game, "New Patch Available" badge since last played, and optional startup notifications for installed Steam games.
  - **Reviews & Trend** (`store.steampowered.com/appreviews`): Overall vs. 30-day recent review scores, automatic review-trend drop warning (≥15% drop), and top helpful user reviews.
  - **Tech & Compatibility** (`IStoreBrowseService/GetItems/v1`, 50-item batching): Steam Deck compatibility, Controller support (Xbox/DualSense), Family Sharing, Steam Cloud, Achievements, Workshop, Trading Cards, HDR, and VAC anti-cheat detection.
  - **Live Player Count** (`ISteamUserStats/GetNumberOfCurrentPlayers/v1`): Real-time concurrent player count with configurable low-player warning threshold.
  - **Local Steam Workshop Mods**: Reads installed `appworkshop_*.acf` manifests across all Steam library folders and batch-resolves mod titles/update timestamps via `ISteamRemoteStorage/GetPublishedFileDetails/v1`.
### Changed
- **Redesigned `NiteSteamGameView` Modal**: Unified styling with `NiteSteamHubControl` & `NiteSteamBadgeControl`, added full DE/EN localization across all headers, tabs, and cards, added quick-link buttons for **SteamDB** and **PCGamingWiki**, added semantic colors for Steam Deck / Family Sharing / Steam Cloud / Review sentiment, converted Features & Multiplayer lists into pill chips, and added review sentiment progress bars.
- **Upgraded `NiteSteam_NiteSteamBadges` Pill Bar**: Restyled the embeddable badge control to match `NiteSteamHubControl`'s sleek dark glass pills with full DE/EN localization, semantic Steam Deck status colors (`✓ Verified`, `⚠ Playable`, `✕ Unsupported`), live updates via `NiteSteamDatabase.GameDataUpdated`, and automatic on-demand background loading for unscanned Steam games.

### Fixed
- **Prevent Repeated Startup Patch Notifications**: Persisted `LastNotifiedNewsGid` and updated cached news in `OnApplicationStarted` so each new patch is only notified once (and ignored if older than 30 days), even after dismissing notifications and restarting Playnite.
- **Reviews Reliability (`IStoreBrowseService`)**: Added `include_reviews: true` to the 50-item `IStoreBrowseService/GetItems/v1` batch call so localized all-time & local review scores always populate even when `store.steampowered.com/appreviews` redirects (HTTP 302).
- **Strict Patch Notes Filtering & Clean BBCode Formatting**: Filtered `FetchNewsAsync` to Steam's `patchnotes` tag and changelog title patterns (excluding playtest feedback, contests, sales, and generic devblogs) and converted BBCode paragraph/bullet tags into clean line breaks.
