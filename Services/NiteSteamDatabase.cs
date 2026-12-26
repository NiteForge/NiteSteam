using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NiteSteam.Models;
using NiteSteam.Settings;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace NiteSteam.Services
{
    public sealed class NiteSteamDatabase
    {
        public static readonly Guid SteamLibraryPluginId = Guid.Parse("cb91dfc9-b977-43bf-8e70-5ed446916fa2");

        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly IPlayniteAPI _api;
        private readonly SteamApiService _steamApi;
        private readonly string _cacheFilePath;
        private readonly object _fileLock = new object();
        private readonly ConcurrentDictionary<Guid, SteamGameData> _items = new ConcurrentDictionary<Guid, SteamGameData>();

        public event Action<Guid> GameDataUpdated;

        public NiteSteamDatabase(IPlayniteAPI api, SteamApiService steamApi, string userDataPath)
        {
            _api = api;
            _steamApi = steamApi;
            Directory.CreateDirectory(userDataPath);
            _cacheFilePath = Path.Combine(userDataPath, "nitesteam_cache.json");
            Load();
        }

        public static bool TryGetSteamAppId(Game game, out uint appId)
        {
            appId = 0;
            if (game == null)
                return false;

            if (game.PluginId == SteamLibraryPluginId && uint.TryParse(game.GameId, out appId) && appId > 0)
                return true;

            // Also detect Steam Store links on non-Steam entries if explicitly linked
            if (game.Links != null)
            {
                foreach (Link link in game.Links)
                {
                    if (string.IsNullOrWhiteSpace(link?.Url))
                        continue;

                    int idx = link.Url.IndexOf("store.steampowered.com/app/", StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                    {
                        string tail = link.Url.Substring(idx + "store.steampowered.com/app/".Length);
                        string digits = new string(tail.TakeWhile(char.IsDigit).ToArray());
                        if (uint.TryParse(digits, out appId) && appId > 0)
                            return true;
                    }
                }
            }

            return false;
        }

        public SteamGameData GetCached(Guid gameId)
        {
            return _items.TryGetValue(gameId, out SteamGameData data) ? data : null;
        }

        public void Clear()
        {
            _items.Clear();
            Save();
        }

        public void Load()
        {
            lock (_fileLock)
            {
                try
                {
                    if (!File.Exists(_cacheFilePath))
                        return;

                    string json = File.ReadAllText(_cacheFilePath);
                    var loaded = JsonConvert.DeserializeObject<List<SteamGameData>>(json);
                    if (loaded == null)
                        return;

                    _items.Clear();
                    foreach (SteamGameData item in loaded)
                    {
                        if (item != null && item.PlayniteGameId != Guid.Empty)
                            _items[item.PlayniteGameId] = item;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "NiteSteam: Failed to load cache file.");
                }
            }
        }

        public void Save()
        {
            lock (_fileLock)
            {
                try
                {
                    string json = JsonConvert.SerializeObject(_items.Values.ToList(), Formatting.None);
                    string tmp = $"{_cacheFilePath}.{Guid.NewGuid():N}.tmp";
                    File.WriteAllText(tmp, json);
                    if (File.Exists(_cacheFilePath))
                        File.Delete(_cacheFilePath);
                    File.Move(tmp, _cacheFilePath);
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "NiteSteam: Failed to save cache file.");
                }
            }
        }

        public async Task<SteamGameData> RefreshSingleGameAsync(
            Game game,
            NiteSteamSettings settings,
            bool force = true,
            CancellationToken ct = default)
        {
            if (!TryGetSteamAppId(game, out uint appId))
                return null;

            string steamLang = SteamApiService.ResolveSteamLanguage(settings.SteamLanguage, _api.ApplicationSettings.Language);
            SteamGameData data = _items.GetOrAdd(game.Id, _ => new SteamGameData
            {
                PlayniteGameId = game.Id,
                SteamAppId = appId,
                GameName = game.Name ?? string.Empty
            });
            data.SteamAppId = appId;
            data.GameName = game.Name ?? data.GameName;

            DateTime now = DateTime.UtcNow;
            TimeSpan ttl = TimeSpan.FromHours(Math.Max(1, settings.CacheHours));

            var tasks = new List<Task>();

            if ((settings.EnableTechCheck || settings.EnableReviews || settings.EnableMedia) &&
                (force || data.Tech == null || data.Reviews == null || (settings.EnableMedia && data.Media == null) || !data.LastTechUpdatedUtc.HasValue || (now - data.LastTechUpdatedUtc.Value) > TimeSpan.FromDays(7)))
            {
                tasks.Add(Task.Run(async () =>
                {
                    Dictionary<uint, SteamApiService.StoreBrowseBatchResult> batch = await _steamApi.FetchStoreBrowseBatchAsync(new[] { appId }, steamLang, ct).ConfigureAwait(false);
                    if (batch.TryGetValue(appId, out SteamApiService.StoreBrowseBatchResult res))
                    {
                        if (settings.EnableTechCheck && res.Tech != null)
                        {
                            data.Tech = res.Tech;
                            data.LastTechUpdatedUtc = DateTime.UtcNow;
                        }
                        if (settings.EnableReviews && res.ReviewSummary != null && data.Reviews == null)
                        {
                            data.Reviews = res.ReviewSummary;
                            data.LastReviewsUpdatedUtc = DateTime.UtcNow;
                        }
                        if (settings.EnableMedia && res.Media != null)
                        {
                            data.Media = res.Media;
                        }
                    }
                }, ct));
            }

            if (settings.EnablePatchNotes && (force || !data.LastNewsUpdatedUtc.HasValue || (now - data.LastNewsUpdatedUtc.Value) > ttl))
            {
                tasks.Add(Task.Run(async () =>
                {
                    data.News = await _steamApi.FetchNewsAsync(appId, settings.NewsCountPerGame, ct).ConfigureAwait(false);
                    data.LastNewsUpdatedUtc = DateTime.UtcNow;
                }, ct));
            }

            if (settings.EnableReviews && (force || data.Reviews == null || !data.LastReviewsUpdatedUtc.HasValue || (now - data.LastReviewsUpdatedUtc.Value) > ttl))
            {
                tasks.Add(Task.Run(async () =>
                {
                    SteamReviewSummary rev = await _steamApi.FetchReviewsAsync(appId, steamLang, settings.TopReviewsCount, ct).ConfigureAwait(false);
                    if (rev != null)
                    {
                        data.Reviews = rev;
                        data.LastReviewsUpdatedUtc = DateTime.UtcNow;
                    }
                }, ct));
            }

            if (settings.EnableLivePlayers && (force || !data.LastPlayersUpdatedUtc.HasValue || (now - data.LastPlayersUpdatedUtc.Value) > TimeSpan.FromMinutes(10)))
            {
                tasks.Add(Task.Run(async () =>
                {
                    data.CurrentPlayers = await _steamApi.FetchCurrentPlayersAsync(appId, ct).ConfigureAwait(false);
                    data.LastPlayersUpdatedUtc = DateTime.UtcNow;
                }, ct));
            }

            if (settings.EnableWorkshopMods && (force || !data.LastWorkshopUpdatedUtc.HasValue || (now - data.LastWorkshopUpdatedUtc.Value) > TimeSpan.FromMinutes(30)))
            {
                tasks.Add(Task.Run(async () =>
                {
                    data.Workshop = await _steamApi.FetchWorkshopModsAsync(appId, ct).ConfigureAwait(false);
                    data.LastWorkshopUpdatedUtc = DateTime.UtcNow;
                }, ct));
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
            ComputeNewPatchFlag(game, data);
            Save();
            GameDataUpdated?.Invoke(game.Id);

            if (settings.SyncPlayniteTags)
            {
                SyncTagsForGame(game, data);
            }

            return data;
        }

        private sealed class ScanTarget
        {
            public Game Game { get; set; }
            public uint AppId { get; set; }
        }

        public void RefreshGamesWithProgress(IEnumerable<Game> games, NiteSteamSettings settings, string title, bool force = false)
        {
            var targets = new List<ScanTarget>();
            foreach (Game g in games ?? Enumerable.Empty<Game>())
            {
                if (TryGetSteamAppId(g, out uint appId))
                    targets.Add(new ScanTarget { Game = g, AppId = appId });
            }

            if (targets.Count == 0)
                return;

            string steamLang = SteamApiService.ResolveSteamLanguage(settings.SteamLanguage, _api.ApplicationSettings.Language);
            var options = new GlobalProgressOptions($"NiteSteam — {title}")
            {
                Cancelable = true,
                IsIndeterminate = false
            };

            _api.Dialogs.ActivateGlobalProgress(args =>
            {
                args.ProgressMaxValue = targets.Count;
                CancellationToken ct = args.CancelToken;

                // Phase 1: Ultra-fast 50-item batch Tech + Reviews Summary + Media for ALL target games upfront
                if (settings.EnableTechCheck || settings.EnableReviews || settings.EnableMedia)
                {
                    args.Text = $"NiteSteam — Fetching Tech, Deck, Media & Review scores (batching {targets.Count} games)...";
                    DateTime now = DateTime.UtcNow;
                    List<uint> needBrowse = targets
                        .Where(t => force || !_items.TryGetValue(t.Game.Id, out SteamGameData existing) || existing.Tech == null || existing.Reviews == null || (settings.EnableMedia && existing.Media == null) || !existing.LastTechUpdatedUtc.HasValue || (now - existing.LastTechUpdatedUtc.Value) > TimeSpan.FromDays(7))
                        .Select(t => t.AppId)
                        .Distinct()
                        .ToList();

                    if (needBrowse.Count > 0)
                    {
                        try
                        {
                            Dictionary<uint, SteamApiService.StoreBrowseBatchResult> browseMap = _steamApi.FetchStoreBrowseBatchAsync(needBrowse, steamLang, ct).GetAwaiter().GetResult();
                            foreach (var t in targets)
                            {
                                if (browseMap.TryGetValue(t.AppId, out SteamApiService.StoreBrowseBatchResult res))
                                {
                                    SteamGameData entry = _items.GetOrAdd(t.Game.Id, _ => new SteamGameData
                                    {
                                        PlayniteGameId = t.Game.Id,
                                        SteamAppId = t.AppId,
                                        GameName = t.Game.Name ?? string.Empty
                                    });
                                    if (settings.EnableTechCheck && res.Tech != null)
                                    {
                                        entry.Tech = res.Tech;
                                        entry.LastTechUpdatedUtc = DateTime.UtcNow;
                                    }
                                    if (settings.EnableReviews && res.ReviewSummary != null)
                                    {
                                        entry.Reviews = res.ReviewSummary;
                                        entry.LastReviewsUpdatedUtc = DateTime.UtcNow;
                                    }
                                    if (settings.EnableMedia && res.Media != null)
                                    {
                                        entry.Media = res.Media;
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            Save();
                            return;
                        }
                    }
                }

                // Phase 2: Bounded parallel per-game refresh (4 workers) for News, Reviews, Players, Workshop
                int done = 0;
                using (var sem = new SemaphoreSlim(4))
                {
                    var workerTasks = targets.Select(async t =>
                    {
                        await sem.WaitAsync(ct).ConfigureAwait(false);
                        try
                        {
                            ct.ThrowIfCancellationRequested();
                            await RefreshSingleGameModulesWithoutSaveAsync(t.Game, t.AppId, settings, steamLang, force, ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            Logger.Warn(ex, $"NiteSteam: Refresh failed for {t.Game.Name}");
                        }
                        finally
                        {
                            int cur = Interlocked.Increment(ref done);
                            args.CurrentProgressValue = cur;
                            args.Text = $"NiteSteam — {title}\n{cur}/{targets.Count} — {t.Game.Name}";
                            sem.Release();
                        }
                    }).ToArray();

                    try
                    {
                        Task.WhenAll(workerTasks).GetAwaiter().GetResult();
                    }
                    catch (OperationCanceledException)
                    {
                        // User canceled
                    }
                }

                Save();

                if (settings.SyncPlayniteTags)
                {
                    SyncTagsForGames(targets.Select(x => x.Game));
                }
            }, options);
        }

        private async Task RefreshSingleGameModulesWithoutSaveAsync(
            Game game,
            uint appId,
            NiteSteamSettings settings,
            string steamLang,
            bool force,
            CancellationToken ct)
        {
            SteamGameData data = _items.GetOrAdd(game.Id, _ => new SteamGameData
            {
                PlayniteGameId = game.Id,
                SteamAppId = appId,
                GameName = game.Name ?? string.Empty
            });
            data.SteamAppId = appId;
            data.GameName = game.Name ?? data.GameName;

            DateTime now = DateTime.UtcNow;
            TimeSpan ttl = TimeSpan.FromHours(Math.Max(1, settings.CacheHours));

            if (settings.EnablePatchNotes && (force || !data.LastNewsUpdatedUtc.HasValue || (now - data.LastNewsUpdatedUtc.Value) > ttl))
            {
                data.News = await _steamApi.FetchNewsAsync(appId, settings.NewsCountPerGame, ct).ConfigureAwait(false);
                data.LastNewsUpdatedUtc = DateTime.UtcNow;
            }

            if (settings.EnableReviews && (force || data.Reviews == null || !data.LastReviewsUpdatedUtc.HasValue || (now - data.LastReviewsUpdatedUtc.Value) > ttl))
            {
                SteamReviewSummary rev = await _steamApi.FetchReviewsAsync(appId, steamLang, settings.TopReviewsCount, ct).ConfigureAwait(false);
                if (rev != null)
                {
                    data.Reviews = rev;
                    data.LastReviewsUpdatedUtc = DateTime.UtcNow;
                }
            }

            if (settings.EnableLivePlayers && (force || !data.LastPlayersUpdatedUtc.HasValue || (now - data.LastPlayersUpdatedUtc.Value) > TimeSpan.FromMinutes(10)))
            {
                data.CurrentPlayers = await _steamApi.FetchCurrentPlayersAsync(appId, ct).ConfigureAwait(false);
                data.LastPlayersUpdatedUtc = DateTime.UtcNow;
            }

            if (settings.EnableWorkshopMods && (force || !data.LastWorkshopUpdatedUtc.HasValue || (now - data.LastWorkshopUpdatedUtc.Value) > TimeSpan.FromMinutes(30)))
            {
                data.Workshop = await _steamApi.FetchWorkshopModsAsync(appId, ct).ConfigureAwait(false);
                data.LastWorkshopUpdatedUtc = DateTime.UtcNow;
            }

            ComputeNewPatchFlag(game, data);
        }

        public static void ComputeNewPatchFlag(Game game, SteamGameData data)
        {
            if (game == null || data == null || data.News == null || data.News.Count == 0)
            {
                if (data != null) data.HasNewPatchSinceLastPlayed = false;
                return;
            }

            DateTime latestPatch = data.News[0].PublishedUtc;
            DateTime baseline = game.LastActivity.HasValue
                ? game.LastActivity.Value.ToUniversalTime()
                : DateTime.UtcNow.AddDays(-14);

            data.HasNewPatchSinceLastPlayed = latestPatch > baseline;
        }

        public void SyncTagsForGames(IEnumerable<Game> games)
        {
            using (_api.Database.BufferedUpdate())
            {
                foreach (Game g in games ?? Enumerable.Empty<Game>())
                {
                    SteamGameData data = GetCached(g.Id);
                    if (data != null)
                        SyncTagsForGameInternal(g, data);
                }
            }
        }

        public void SyncTagsForGame(Game game, SteamGameData data)
        {
            if (game == null || data == null)
                return;

            using (_api.Database.BufferedUpdate())
            {
                SyncTagsForGameInternal(game, data);
            }
        }

        private void SyncTagsForGameInternal(Game game, SteamGameData data)
        {
            var desiredTagNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (data.Tech != null)
            {
                if (data.Tech.DeckStatus == SteamDeckCompatibility.Verified) desiredTagNames.Add("[Steam] Deck Verified");
                else if (data.Tech.DeckStatus == SteamDeckCompatibility.Playable) desiredTagNames.Add("[Steam] Deck Playable");
                if (data.Tech.HasFamilySharing) desiredTagNames.Add("[Steam] Family Sharing");
                if (data.Tech.HasSteamCloud) desiredTagNames.Add("[Steam] Cloud");
            }

            if (data.Reviews != null && !string.IsNullOrWhiteSpace(data.Reviews.ScoreDescription))
            {
                if (data.Reviews.PositivePercent >= 95 && data.Reviews.TotalReviews >= 500)
                    desiredTagNames.Add("[Steam] Overwhelmingly Positive");
                else if (data.Reviews.IsTrendingDown)
                    desiredTagNames.Add("[Steam] Reviews Trending Down");
            }

            if (data.Workshop != null && data.Workshop.ModCount > 0)
                desiredTagNames.Add("[Steam] Workshop Modded");

            if (desiredTagNames.Count == 0)
                return;

            if (game.TagIds == null)
                game.TagIds = new List<Guid>();

            bool changed = false;
            foreach (string tagName in desiredTagNames)
            {
                Tag tag = _api.Database.Tags.FirstOrDefault(t => string.Equals(t.Name, tagName, StringComparison.OrdinalIgnoreCase))
                    ?? _api.Database.Tags.Add(tagName);

                if (!game.TagIds.Contains(tag.Id))
                {
                    game.TagIds.Add(tag.Id);
                    changed = true;
                }
            }

            if (changed)
                _api.Database.Games.Update(game);
        }
    }
}
