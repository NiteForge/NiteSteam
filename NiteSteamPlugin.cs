using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NiteSteam.Controls;
using NiteSteam.Models;
using NiteSteam.Services;
using NiteSteam.Settings;
using NiteSteam.Views;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace NiteSteam
{
    public class NiteSteamPlugin : GenericPlugin
    {
        public override Guid Id { get; } = Guid.Parse("7d9a3e41-5c2b-4f88-9b6e-41c8a92d7e53");

        public NiteSteamSettingsViewModel SettingsViewModel { get; }
        public SteamApiService SteamApi { get; }
        public NiteSteamDatabase Database { get; }

        private DateTime _lastAutoScanUtc = DateTime.UtcNow;

        public NiteSteamPlugin(IPlayniteAPI api) : base(api)
        {
            SettingsViewModel = new NiteSteamSettingsViewModel(this);
            SteamApi = new SteamApiService();
            Database = new NiteSteamDatabase(api, SteamApi, GetPluginUserDataPath());

            Properties = new GenericPluginProperties
            {
                HasSettings = true
            };

            AddCustomElementSupport(new AddCustomElementSupportArgs
            {
                SourceName = "NiteSteam",
                ElementList = new List<string> { "NiteSteamBadges", "NiteSteamHubPanel" }
            });

            AddSettingsSupport(new AddSettingsSupportArgs
            {
                SourceName = "NiteSteam",
                SettingsRoot = $"{nameof(SettingsViewModel)}.{nameof(SettingsViewModel.Settings)}"
            });
        }

        public override Control GetGameViewControl(GetGameViewControlArgs args)
        {
            if (args.Name == "NiteSteamBadges")
                return new NiteSteamBadgeControl(this);

            if (args.Name == "NiteSteamHubPanel")
                return new NiteSteamHubControl(this);

            return null;
        }

        public void OpenGameHubWindow(Game game)
        {
            if (game == null)
                return;

            Window window = PlayniteApi.Dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowMinimizeButton = false,
                ShowMaximizeButton = true,
                ShowCloseButton = true
            });

            window.Title = $"NiteSteam — {game.Name}";
            window.Width = 960;
            window.Height = 680;
            window.MinWidth = 720;
            window.MinHeight = 520;
            window.Owner = PlayniteApi.Dialogs.GetCurrentAppWindow();
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.Content = new NiteSteamGameView(this, game);
            window.ShowDialog();
        }

        public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            var items = new List<GameMenuItem>();
            if (args?.Games == null || args.Games.Count == 0)
                return items;

            Game first = args.Games[0];
            bool anySteam = args.Games.Any(g => NiteSteamDatabase.TryGetSteamAppId(g, out _));
            if (!anySteam)
                return items;

            if (args.Games.Count == 1)
            {
                items.Add(new GameMenuItem
                {
                    MenuSection = "NiteSteam",
                    Description = ResourceProvider.GetString("LOCNiteSteamOpenHub") ?? "Open NiteSteam Hub",
                    Action = _ => OpenGameHubWindow(first)
                });
            }

            items.Add(new GameMenuItem
            {
                MenuSection = "NiteSteam",
                Description = ResourceProvider.GetString("LOCNiteSteamRefreshSelected") ?? "Refresh Steam Data",
                Action = _ =>
                {
                    Database.RefreshGamesWithProgress(args.Games, SettingsViewModel.Settings, "Refreshing Selected Games", force: true);
                    UpdateThemeBindings(first);
                }
            });

            return items;
        }

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            string prefix = SettingsViewModel.Settings.ShowInExtensionsMenu ? "@" : string.Empty;
            string section = prefix + "NiteSteam";

            return new List<MainMenuItem>
            {
                new MainMenuItem
                {
                    MenuSection = section,
                    Description = ResourceProvider.GetString("LOCNiteSteamRefreshInstalled") ?? "Scan All Installed Steam Games",
                    Action = _ =>
                    {
                        List<Game> installed = PlayniteApi.Database.Games.Where(g => g.IsInstalled).ToList();
                        Database.RefreshGamesWithProgress(installed, SettingsViewModel.Settings, "Scanning Installed Steam Games", force: false);
                    }
                },
                new MainMenuItem
                {
                    MenuSection = section,
                    Description = ResourceProvider.GetString("LOCNiteSteamRefreshAll") ?? "Scan Entire Steam Library",
                    Action = _ =>
                    {
                        List<Game> all = PlayniteApi.Database.Games.ToList();
                        Database.RefreshGamesWithProgress(all, SettingsViewModel.Settings, "Scanning Steam Library", force: false);
                    }
                },
                new MainMenuItem
                {
                    MenuSection = section,
                    Description = ResourceProvider.GetString("LOCNiteSteamSyncTags") ?? "Sync Steam Tags to Playnite",
                    Action = _ =>
                    {
                        Database.SyncTagsForGames(PlayniteApi.Database.Games.ToList());
                        PlayniteApi.Dialogs.ShowMessage("Steam tags synchronized to Playnite.", "NiteSteam");
                    }
                },
                new MainMenuItem
                {
                    MenuSection = section,
                    Description = "-"
                },
                new MainMenuItem
                {
                    MenuSection = section,
                    Description = ResourceProvider.GetString("LOCNiteSteamClearCache") ?? "Clear NiteSteam Cache",
                    Action = _ =>
                    {
                        Database.Clear();
                        PlayniteApi.Dialogs.ShowMessage("NiteSteam cache cleared.", "NiteSteam");
                    }
                }
            };
        }

        public override void OnGameSelected(OnGameSelectedEventArgs args)
        {
            if (args?.NewValue?.Count == 1)
            {
                UpdateThemeBindings(args.NewValue[0]);
            }
        }

        public void UpdateThemeBindings(Game game)
        {
            NiteSteamSettings s = SettingsViewModel.Settings;
            bool isSteamGame = NiteSteamDatabase.TryGetSteamAppId(game, out _);
            SteamGameData data = game != null ? Database.GetCached(game.Id) : null;
            if (!isSteamGame && data == null)
            {
                s.HasData = false;
                s.ReviewSummaryBadge = string.Empty;
                s.PlayersBadge = string.Empty;
                s.DeckBadge = string.Empty;
                s.WorkshopBadge = string.Empty;
                s.HasNewPatchBadge = false;
                return;
            }

            // Always show the NiteSteam tab for Steam games (NiteSteamHubControl auto-fetches on demand!)
            s.HasData = true;
            if (data == null)
            {
                s.ReviewSummaryBadge = string.Empty;
                s.PlayersBadge = string.Empty;
                s.DeckBadge = string.Empty;
                s.WorkshopBadge = string.Empty;
                s.HasNewPatchBadge = false;
                return;
            }

            NiteSteamDatabase.ComputeNewPatchFlag(game, data);
            s.ReviewSummaryBadge = data.Reviews != null && data.Reviews.TotalReviews > 0
                ? $"{data.Reviews.PositivePercent}% {data.Reviews.ScoreDescription}"
                : string.Empty;
            s.PlayersBadge = data.CurrentPlayers.HasValue ? $"{data.CurrentPlayers.Value:N0} playing" : string.Empty;
            s.DeckBadge = data.Tech != null && data.Tech.DeckStatus != SteamDeckCompatibility.Unknown ? $"Deck: {data.Tech.DeckDisplay}" : string.Empty;
            s.WorkshopBadge = data.Workshop != null && data.Workshop.ModCount > 0 ? $"{data.Workshop.ModCount} Mods" : string.Empty;
            s.HasNewPatchBadge = data.HasNewPatchSinceLastPlayed;
        }

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            if (!SettingsViewModel.Settings.EnablePatchNotes || !SettingsViewModel.Settings.NotifyNewPatchesOnStartup)
                return;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(12)).ConfigureAwait(false);
                    List<Game> installedSteam = PlayniteApi.Database.Games
                        .Where(g => g.IsInstalled && NiteSteamDatabase.TryGetSteamAppId(g, out _))
                        .Take(20)
                        .ToList();

                    bool anyUpdated = false;
                    DateTime recentCutoffUtc = DateTime.UtcNow.AddDays(-30);

                    foreach (Game game in installedSteam)
                    {
                        if (!NiteSteamDatabase.TryGetSteamAppId(game, out uint appId))
                            continue;

                        SteamGameData cached = Database.GetCached(game.Id);
                        if (cached == null)
                            continue;

                        string prevGid = cached.News?.FirstOrDefault()?.Gid;
                        List<SteamNewsItem> latestNews = await SteamApi.FetchNewsAsync(appId, 3).ConfigureAwait(false);
                        SteamNewsItem newest = latestNews?.FirstOrDefault();
                        if (newest == null || string.IsNullOrEmpty(newest.Gid))
                            continue;

                        bool isNewGid = !string.IsNullOrEmpty(prevGid) &&
                                        !string.Equals(prevGid, newest.Gid, StringComparison.Ordinal);
                        bool alreadyNotified = string.Equals(cached.LastNotifiedNewsGid, newest.Gid, StringComparison.Ordinal);

                        if (isNewGid && !alreadyNotified && newest.PublishedUtc >= recentCutoffUtc)
                        {
                            string msg = string.Format(
                                ResourceProvider.GetString("LOCNiteSteamNewPatchNotify") ?? "New Steam patch available for {0}: {1}",
                                game.Name,
                                newest.Title);

                            PlayniteApi.Notifications.Add(new NotificationMessage(
                                $"nitesteam-patch-{game.Id}-{newest.Gid}",
                                msg,
                                NotificationType.Info,
                                () => OpenGameHubWindow(game)));
                        }

                        if (!string.Equals(cached.LastNotifiedNewsGid, newest.Gid, StringComparison.Ordinal) ||
                            !string.Equals(prevGid, newest.Gid, StringComparison.Ordinal))
                        {
                            cached.LastNotifiedNewsGid = newest.Gid;
                            cached.News = latestNews;
                            cached.LastNewsUpdatedUtc = DateTime.UtcNow;
                            anyUpdated = true;
                        }
                    }

                    if (anyUpdated)
                    {
                        Database.Save();
                    }
                }
                catch
                {
                    // Never disrupt Playnite startup.
                }
            });
        }

        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs args)
        {
            if (!SettingsViewModel.Settings.AutoScanNewGames)
                return;

            DateTime cutoff = _lastAutoScanUtc;
            _lastAutoScanUtc = DateTime.UtcNow;

            List<Game> newlyAdded = PlayniteApi.Database.Games
                .Where(g => g.Added.HasValue && g.Added.Value.ToUniversalTime() > cutoff && NiteSteamDatabase.TryGetSteamAppId(g, out _))
                .ToList();

            if (newlyAdded.Count > 0)
            {
                Database.RefreshGamesWithProgress(newlyAdded, SettingsViewModel.Settings, "Scanning Newly Added Steam Games", force: false);
            }
        }

        public override ISettings GetSettings(bool firstRunSettings) => SettingsViewModel;

        public override UserControl GetSettingsView(bool firstRunSettings) => new NiteSteamSettingsView(this);
    }
}
