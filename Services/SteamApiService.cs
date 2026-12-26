using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using NiteSteam.Models;
using Playnite.SDK;

namespace NiteSteam.Services
{
    public sealed class SteamApiService
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private static readonly HttpClient Http = CreateHttpClient();

        private static readonly Regex HtmlTagRegex = new Regex("<.*?>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex BbBlockBreakRegex = new Regex(@"\[(?:/p|/h[1-6]|/div|/quote|/list|br\s*/?|hr\s*/?)\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex BbBulletRegex = new Regex(@"\[\*\]", RegexOptions.Compiled);
        private static readonly Regex BbCodeRegex = new Regex(@"\[/?[a-zA-Z0-9_*=:/.\-\s""']+\]", RegexOptions.Compiled);
        private static readonly Regex MultiWhitespaceRegex = new Regex(@"[ \t]{2,}", RegexOptions.Compiled);
        private static readonly Regex MultiNewlineRegex = new Regex(@"(\r?\n){3,}", RegexOptions.Compiled);
        private static readonly Regex LibraryPathRegex = new Regex(@"""path""\s+""([^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PatchTitleIncludeRegex = new Regex(@"\b(patch|update|hotfix|changelog|change\s*log|release\s*notes|bug\s*fix|fixes|build\s*\d|v\d+\.\d+|version\s*\d)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PatchTitleExcludeRegex = new Regex(@"\b(playtest\s*feedback|creator\s*program|contest|giveaway|merch|livestream|dev\s*blog|roadmap|soundtrack|sale|discount|support\s*ends|free\s*weekend)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(15)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NiteSteam/1.0 (+https://github.com/NiteForge/NiteSteam)");
            return client;
        }

        public static string ResolveSteamLanguage(string settingLang, string playniteLang)
        {
            if (!string.IsNullOrWhiteSpace(settingLang) && !string.Equals(settingLang, "auto", StringComparison.OrdinalIgnoreCase))
                return settingLang.Trim().ToLowerInvariant();

            string lang = (playniteLang ?? "en_US").ToLowerInvariant();
            if (lang.StartsWith("de")) return "german";
            if (lang.StartsWith("fr")) return "french";
            if (lang.StartsWith("es")) return "spanish";
            if (lang.StartsWith("it")) return "italian";
            if (lang.StartsWith("pt")) return "brazilian";
            if (lang.StartsWith("pl")) return "polish";
            if (lang.StartsWith("ru")) return "russian";
            if (lang.StartsWith("ja")) return "japanese";
            if (lang.StartsWith("ko")) return "koreana";
            if (lang.StartsWith("zh")) return "schinese";
            return "english";
        }

        public sealed class StoreBrowseBatchResult
        {
            public SteamTechInfo Tech { get; set; }
            public SteamReviewSummary ReviewSummary { get; set; }
            public SteamMediaInfo Media { get; set; }
        }

        /// <summary>
        /// Module 2 &amp; 3: Batch-fetch Tech/Compatibility AND localized Review Summary
        /// for up to 50 Steam AppIDs per single HTTP request via Valve's IStoreBrowseService/GetItems/v1.
        /// </summary>
        public async Task<Dictionary<uint, StoreBrowseBatchResult>> FetchStoreBrowseBatchAsync(
            IEnumerable<uint> appIds,
            string steamLanguage,
            CancellationToken ct = default)
        {
            var results = new Dictionary<uint, StoreBrowseBatchResult>();
            List<uint> distinctIds = appIds?.Where(x => x > 0).Distinct().ToList() ?? new List<uint>();
            if (distinctIds.Count == 0)
                return results;

            string countryCode = "US";
            try { countryCode = RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch { }

            const int batchSize = 50;
            for (int offset = 0; offset < distinctIds.Count; offset += batchSize)
            {
                ct.ThrowIfCancellationRequested();
                List<uint> chunk = distinctIds.Skip(offset).Take(batchSize).ToList();
                if (offset > 0)
                    await Task.Delay(150, ct).ConfigureAwait(false);

                try
                {
                    string idsJson = string.Join(",", chunk.Select(id => $"{{\"appid\":{id}}}"));
                    string inputJson = $"{{\"ids\":[{idsJson}],\"context\":{{\"language\":\"{steamLanguage}\",\"country_code\":\"{countryCode}\"}},\"data_request\":{{\"include_assets\":true,\"include_basic_info\":true,\"include_platforms\":true,\"include_reviews\":true,\"include_screenshots\":true,\"include_trailers\":true}}}}";
                    string url = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(inputJson);

                    using (HttpResponseMessage resp = await Http.GetAsync(url, ct).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                            continue;

                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        JObject root = JObject.Parse(body);
                        JArray items = root["response"]?["store_items"] as JArray;
                        if (items == null)
                            continue;

                        foreach (JToken token in items)
                        {
                            uint appId = token["appid"]?.Value<uint>() ?? 0;
                            if (appId == 0)
                                continue;

                            results[appId] = new StoreBrowseBatchResult
                            {
                                Tech = ParseTechItem(token),
                                ReviewSummary = ParseBrowseReviews(token["reviews"]),
                                Media = ParseMediaItem(token, appId)
                            };
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, $"NiteSteam: IStoreBrowseService batch failed for {chunk.Count} items.");
                }
            }

            return results;
        }

        private static SteamMediaInfo ParseMediaItem(JToken token, uint appId)
        {
            var media = new SteamMediaInfo();
            const string assetBase = "https://shared.akamai.steamstatic.com/store_item_assets/";
            const string videoBase = "https://video.akamai.steamstatic.com/store_trailers/";

            void CollectScreenshots(JToken arr)
            {
                if (!(arr is JArray ja)) return;
                foreach (JToken s in ja)
                {
                    if (media.Screenshots.Count >= 12) break;
                    string fn = s["filename"]?.Value<string>();
                    if (string.IsNullOrWhiteSpace(fn)) continue;
                    string fullUrl = assetBase + fn.TrimStart('/');
                    string thumbFn = fn.Replace(".jpg", ".600x338.jpg");
                    string thumbUrl = assetBase + thumbFn.TrimStart('/');
                    media.Screenshots.Add(new SteamScreenshotItem { ThumbnailUrl = thumbUrl, FullUrl = fullUrl });
                }
            }

            CollectScreenshots(token["screenshots"]?["all_ages_screenshots"]);
            if (media.Screenshots.Count == 0)
                CollectScreenshots(token["screenshots"]?["mature_content_screenshots"]);

            void CollectTrailers(JToken arr)
            {
                if (!(arr is JArray ja)) return;
                foreach (JToken tr in ja)
                {
                    if (media.Trailers.Count >= 6) break;
                    string name = tr["trailer_name"]?.Value<string>() ?? "Trailer";
                    string urlFmt = tr["trailer_url_format"]?.Value<string>() ?? string.Empty;
                    string thumbPart = tr["screenshot_medium"]?.Value<string>() ?? tr["screenshot_full"]?.Value<string>() ?? string.Empty;
                    string thumbUrl = (!string.IsNullOrEmpty(urlFmt) && !string.IsNullOrEmpty(thumbPart))
                        ? assetBase + urlFmt.Replace("${FILENAME}", thumbPart).TrimStart('/')
                        : string.Empty;

                    string videoUrl = string.Empty;
                    if (tr["microtrailer"] is JArray micros)
                    {
                        JToken mp4 = micros.FirstOrDefault(m => string.Equals(m["type"]?.Value<string>(), "video/mp4", StringComparison.OrdinalIgnoreCase)) ?? micros.FirstOrDefault();
                        string mFn = mp4?["filename"]?.Value<string>();
                        if (!string.IsNullOrWhiteSpace(mFn))
                            videoUrl = videoBase + mFn.TrimStart('/');
                    }
                    if (string.IsNullOrEmpty(videoUrl))
                        videoUrl = $"https://store.steampowered.com/app/{appId}/";

                    media.Trailers.Add(new SteamTrailerItem
                    {
                        Name = name,
                        ThumbnailUrl = thumbUrl,
                        VideoUrl = videoUrl
                    });
                }
            }

            CollectTrailers(token["trailers"]?["highlights"]);
            CollectTrailers(token["trailers"]?["other_trailers"]);

            return media.HasAny ? media : null;
        }

        private static SteamReviewSummary ParseBrowseReviews(JToken reviewsToken)
        {
            JToken overall = reviewsToken?["summary_filtered"] ?? reviewsToken?["summary_unfiltered"];
            if (overall == null)
                return null;

            int total = overall["review_count"]?.Value<int>() ?? 0;
            int pct = overall["percent_positive"]?.Value<int>() ?? 0;
            int pos = total > 0 ? (int)Math.Round(total * pct / 100.0) : 0;

            var summary = new SteamReviewSummary
            {
                TotalReviews = total,
                TotalPositive = pos,
                TotalNegative = Math.Max(0, total - pos),
                ScoreDescription = overall["review_score_label"]?.Value<string>() ?? string.Empty
            };

            JToken langSpec = reviewsToken?["summary_language_specific"];
            int langTotal = langSpec?["review_count"]?.Value<int>() ?? 0;
            if (langTotal >= 10)
            {
                int langPct = langSpec["percent_positive"]?.Value<int>() ?? 0;
                int langPos = (int)Math.Round(langTotal * langPct / 100.0);
                summary.RecentTotal = langTotal;
                summary.RecentPositive = langPos;
                summary.RecentNegative = Math.Max(0, langTotal - langPos);
                summary.RecentScoreDescription = (langSpec["review_score_label"]?.Value<string>() ?? string.Empty) + " (Local)";
            }

            return summary;
        }

        private static SteamTechInfo ParseTechItem(JToken token)
        {
            var info = new SteamTechInfo();

            int deckCat = token["platforms"]?["steam_deck_compat_category"]?.Value<int>() ?? 0;
            info.DeckStatus = deckCat switch
            {
                3 => SteamDeckCompatibility.Verified,
                2 => SteamDeckCompatibility.Playable,
                1 => SteamDeckCompatibility.Unsupported,
                _ => SteamDeckCompatibility.Unknown
            };

            var featureIds = new HashSet<int>();
            void CollectIds(JToken arr)
            {
                if (arr is JArray ja)
                {
                    foreach (JToken t in ja)
                    {
                        int v = t.Value<int>();
                        if (v > 0) featureIds.Add(v);
                    }
                }
            }

            CollectIds(token["categories"]?["feature_categoryids"]);
            CollectIds(token["categories"]?["controller_categoryids"]);
            CollectIds(token["categories"]?["supported_player_categoryids"]);

            info.HasAchievements = featureIds.Contains(22);
            info.HasSteamCloud = featureIds.Contains(23);
            info.HasTradingCards = featureIds.Contains(29);
            info.HasWorkshop = featureIds.Contains(30);
            info.HasHdr = featureIds.Contains(61);
            info.HasFamilySharing = featureIds.Contains(62);

            if (featureIds.Contains(28))
                info.ControllerSupport = "Full Controller Support";
            else if (featureIds.Contains(18))
                info.ControllerSupport = "Partial Controller Support";
            else
                info.ControllerSupport = "Mouse & Keyboard";

            if (featureIds.Contains(59) || featureIds.Contains(60))
                info.ControllerSupport += " (DualSense)";
            else if (featureIds.Contains(55) || featureIds.Contains(56))
                info.ControllerSupport += " (Xbox)";

            var catNames = new List<string>();
            if (featureIds.Contains(2)) catNames.Add("Single-player");
            if (featureIds.Contains(1)) catNames.Add("Multi-player");
            if (featureIds.Contains(9) || featureIds.Contains(38)) catNames.Add("Online Co-op");
            if (featureIds.Contains(39)) catNames.Add("Local Co-op");
            if (featureIds.Contains(27)) catNames.Add("Cross-Platform Multiplayer");
            if (featureIds.Contains(8))
            {
                catNames.Add("Valve Anti-Cheat (VAC)");
                info.AntiCheatNotice = "Valve Anti-Cheat (VAC)";
            }
            info.Categories = catNames;

            info.ShortDescription = CleanText(token["basic_info"]?["short_description"]?.Value<string>() ?? string.Empty);

            string assetFmt = token["assets"]?["asset_url_format"]?.Value<string>();
            string header = token["assets"]?["header"]?.Value<string>();
            if (!string.IsNullOrEmpty(assetFmt) && !string.IsNullOrEmpty(header))
            {
                info.HeaderImageUrl = "https://shared.akamai.steamstatic.com/store_item_assets/" +
                    assetFmt.Replace("${FILENAME}", header);
            }

            return info;
        }

        /// <summary>
        /// Module 1: Fetch real Steam Patch Notes &amp; Changelogs via ISteamNews/GetNewsForApp/v2 (strictly filtered to patchnotes).
        /// </summary>
        public async Task<List<SteamNewsItem>> FetchNewsAsync(uint appId, int count = 8, CancellationToken ct = default)
        {
            var list = new List<SteamNewsItem>();
            try
            {
                int fetchCount = Math.Min(30, Math.Max(count * 3, 15));
                string taggedUrl = $"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={appId}&count={fetchCount}&maxlength=1200&feeds=steam_community_announcements&tags=patchnotes";
                JArray items = await GetNewsArrayAsync(taggedUrl, ct).ConfigureAwait(false);

                // If developer didn't use Steam's patchnotes tag, fetch announcements and filter strictly by patch-note titles
                bool usedUntaggedFallback = false;
                if (items == null || items.Count == 0)
                {
                    usedUntaggedFallback = true;
                    string fallbackUrl = $"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={appId}&count={fetchCount}&maxlength=1200&feeds=steam_community_announcements";
                    items = await GetNewsArrayAsync(fallbackUrl, ct).ConfigureAwait(false);
                }

                if (items == null)
                    return list;

                foreach (JToken item in items)
                {
                    string title = item["title"]?.Value<string>() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(title))
                        continue;

                    if (PatchTitleExcludeRegex.IsMatch(title))
                        continue;

                    bool hasPatchTag = item["tags"] is JArray tagsArr &&
                        tagsArr.Any(t => string.Equals(t.Value<string>(), "patchnotes", StringComparison.OrdinalIgnoreCase));

                    if (usedUntaggedFallback && !hasPatchTag && !PatchTitleIncludeRegex.IsMatch(title))
                        continue;

                    long unix = item["date"]?.Value<long>() ?? 0;
                    list.Add(new SteamNewsItem
                    {
                        Gid = item["gid"]?.Value<string>() ?? string.Empty,
                        Title = title,
                        Url = item["url"]?.Value<string>() ?? $"https://store.steampowered.com/news/app/{appId}",
                        Author = item["author"]?.Value<string>() ?? string.Empty,
                        FeedLabel = hasPatchTag ? "Patch Notes" : (item["feedlabel"]?.Value<string>() ?? "Update"),
                        Contents = CleanText(item["contents"]?.Value<string>() ?? string.Empty),
                        PublishedUtc = unix > 0 ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime : DateTime.UtcNow
                    });

                    if (list.Count >= count)
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, $"NiteSteam: FetchNewsAsync failed for appId {appId}.");
            }

            return list;
        }

        private static async Task<JArray> GetNewsArrayAsync(string url, CancellationToken ct)
        {
            using (HttpResponseMessage resp = await Http.GetAsync(url, ct).ConfigureAwait(false))
            {
                if (!resp.IsSuccessStatusCode)
                    return null;
                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                JObject root = JObject.Parse(body);
                return root["appnews"]?["newsitems"] as JArray;
            }
        }

        private static readonly SemaphoreSlim StoreReviewsGate = new SemaphoreSlim(2, 2);

        /// <summary>
        /// Module 2: Fetch overall + recent 30-day Steam review summary and top helpful user reviews.
        /// Uses 2 requests (overall+top combined, plus 30-day trend) with polite concurrency limiting.
        /// </summary>
        public async Task<SteamReviewSummary> FetchReviewsAsync(
            uint appId,
            string steamLanguage,
            int topCount = 5,
            CancellationToken ct = default)
        {
            await StoreReviewsGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                string combinedUrl = $"https://store.steampowered.com/appreviews/{appId}?json=1&language={Uri.EscapeDataString(steamLanguage)}&filter=all&num_per_page={topCount}&purchase_type=all";
                JObject combinedRoot = await GetJsonObjectAsync(combinedUrl, ct).ConfigureAwait(false);
                JToken qSummary = combinedRoot?["query_summary"];
                if (qSummary == null)
                    return null;

                var summary = new SteamReviewSummary
                {
                    TotalPositive = qSummary["total_positive"]?.Value<int>() ?? 0,
                    TotalNegative = qSummary["total_negative"]?.Value<int>() ?? 0,
                    TotalReviews = qSummary["total_reviews"]?.Value<int>() ?? 0,
                    ScoreDescription = qSummary["review_score_desc"]?.Value<string>() ?? string.Empty
                };

                JArray reviewsArr = combinedRoot?["reviews"] as JArray;
                if (reviewsArr != null)
                {
                    foreach (JToken rev in reviewsArr)
                    {
                        long created = rev["timestamp_created"]?.Value<long>() ?? 0;
                        int mins = rev["author"]?["playtime_forever"]?.Value<int>() ?? 0;
                        summary.TopReviews.Add(new SteamUserReview
                        {
                            RecommendationId = rev["recommendationid"]?.Value<string>() ?? string.Empty,
                            VotedUp = rev["voted_up"]?.Value<bool>() ?? true,
                            Text = CleanText(rev["review"]?.Value<string>() ?? string.Empty),
                            VotesUp = rev["votes_up"]?.Value<int>() ?? 0,
                            PlaytimeHours = mins / 60.0,
                            CreatedUtc = created > 0 ? DateTimeOffset.FromUnixTimeSeconds(created).UtcDateTime : DateTime.UtcNow
                        });
                    }
                }

                // Only fetch 30-day trend when the game has enough reviews to be meaningful
                if (summary.TotalReviews >= 50)
                {
                    await Task.Delay(120, ct).ConfigureAwait(false);
                    string recentUrl = $"https://store.steampowered.com/appreviews/{appId}?json=1&language=all&filter=recent&day_range=30&num_per_page=0&purchase_type=all";
                    JObject recentRoot = await GetJsonObjectAsync(recentUrl, ct).ConfigureAwait(false);
                    JToken rSummary = recentRoot?["query_summary"];
                    if (rSummary != null && (rSummary["total_reviews"]?.Value<int>() ?? 0) >= 10)
                    {
                        summary.RecentPositive = rSummary["total_positive"]?.Value<int>() ?? 0;
                        summary.RecentNegative = rSummary["total_negative"]?.Value<int>() ?? 0;
                        summary.RecentTotal = rSummary["total_reviews"]?.Value<int>() ?? 0;
                        summary.RecentScoreDescription = rSummary["review_score_desc"]?.Value<string>() ?? string.Empty;
                    }
                }

                return summary;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, $"NiteSteam: FetchReviewsAsync failed for appId {appId}.");
                return null;
            }
            finally
            {
                StoreReviewsGate.Release();
            }
        }

        /// <summary>
        /// Module 4: Fetch live concurrent Steam player count via ISteamUserStats/GetNumberOfCurrentPlayers/v1.
        /// </summary>
        public async Task<int?> FetchCurrentPlayersAsync(uint appId, CancellationToken ct = default)
        {
            try
            {
                string url = $"https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid={appId}";
                JObject root = await GetJsonObjectAsync(url, ct).ConfigureAwait(false);
                if (root?["response"]?["result"]?.Value<int>() == 1)
                {
                    return root["response"]?["player_count"]?.Value<int>();
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, $"NiteSteam: FetchCurrentPlayersAsync failed for appId {appId}.");
            }

            return null;
        }

        /// <summary>
        /// Module 5: Read locally installed Steam Workshop mods from appworkshop_{appId}.acf
        /// and resolve titles/previews in a single batch POST to ISteamRemoteStorage/GetPublishedFileDetails/v1.
        /// </summary>
        public async Task<SteamWorkshopSummary> FetchWorkshopModsAsync(uint appId, CancellationToken ct = default)
        {
            var summary = new SteamWorkshopSummary();
            try
            {
                string acfPath = FindWorkshopAcfPath(appId);
                if (string.IsNullOrEmpty(acfPath) || !File.Exists(acfPath))
                    return summary;

                List<SteamWorkshopItem> localItems = ParseWorkshopAcf(acfPath);
                if (localItems.Count == 0)
                    return summary;

                // Batch-resolve mod titles via ISteamRemoteStorage/GetPublishedFileDetails/v1 (up to 50 per POST)
                const int batchSize = 50;
                for (int offset = 0; offset < localItems.Count; offset += batchSize)
                {
                    ct.ThrowIfCancellationRequested();
                    List<SteamWorkshopItem> chunk = localItems.Skip(offset).Take(batchSize).ToList();
                    var formPairs = new List<KeyValuePair<string, string>>
                    {
                        new KeyValuePair<string, string>("itemcount", chunk.Count.ToString(CultureInfo.InvariantCulture))
                    };
                    for (int i = 0; i < chunk.Count; i++)
                    {
                        formPairs.Add(new KeyValuePair<string, string>($"publishedfileids[{i}]", chunk[i].PublishedFileId));
                    }

                    using (var content = new FormUrlEncodedContent(formPairs))
                    using (HttpResponseMessage resp = await Http.PostAsync(
                        "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/",
                        content,
                        ct).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                            continue;

                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        JObject root = JObject.Parse(body);
                        JArray details = root["response"]?["publishedfiledetails"] as JArray;
                        if (details == null)
                            continue;

                        var byId = chunk.ToDictionary(x => x.PublishedFileId, StringComparer.Ordinal);
                        foreach (JToken d in details)
                        {
                            string fid = d["publishedfileid"]?.Value<string>();
                            if (fid != null && byId.TryGetValue(fid, out SteamWorkshopItem target))
                            {
                                string title = d["title"]?.Value<string>();
                                if (!string.IsNullOrWhiteSpace(title))
                                    target.Title = title;
                                target.PreviewUrl = d["preview_url"]?.Value<string>() ?? string.Empty;
                                long apiUpdated = d["time_updated"]?.Value<long>() ?? 0;
                                if (apiUpdated > 0)
                                    target.UpdatedUtc = DateTimeOffset.FromUnixTimeSeconds(apiUpdated).UtcDateTime;
                            }
                        }
                    }
                }

                summary.Items = localItems.OrderByDescending(x => x.UpdatedUtc ?? DateTime.MinValue).ToList();
                summary.ModCount = summary.Items.Count;
                summary.TotalSizeBytes = summary.Items.Sum(x => x.SizeBytes);
                summary.LastUpdatedUtc = summary.Items.Where(x => x.UpdatedUtc.HasValue).Select(x => x.UpdatedUtc).DefaultIfEmpty(null).Max();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, $"NiteSteam: FetchWorkshopModsAsync failed for appId {appId}.");
            }

            return summary;
        }

        private static string FindWorkshopAcfPath(uint appId)
        {
            foreach (string libRoot in GetSteamLibraryFolders())
            {
                string candidate = Path.Combine(libRoot, "steamapps", "workshop", $"appworkshop_{appId}.acf");
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        private static List<string> GetSteamLibraryFolders()
        {
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrWhiteSpace(steamPath))
                {
                    steamPath = steamPath.Replace('/', Path.DirectorySeparatorChar);
                    if (Directory.Exists(steamPath))
                        folders.Add(steamPath);

                    string vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(vdfPath))
                    {
                        string text = File.ReadAllText(vdfPath);
                        foreach (Match m in LibraryPathRegex.Matches(text))
                        {
                            string p = m.Groups[1].Value.Replace(@"\\", @"\");
                            if (Directory.Exists(p))
                                folders.Add(p);
                        }
                    }
                }
            }
            catch
            {
                // Ignore registry/filesystem read errors.
            }

            return folders.ToList();
        }

        private static List<SteamWorkshopItem> ParseWorkshopAcf(string acfPath)
        {
            var items = new List<SteamWorkshopItem>();
            string text = File.ReadAllText(acfPath);

            // Locate the "WorkshopItemsInstalled" section in Valve KeyValues text
            int sectionIdx = text.IndexOf("\"WorkshopItemsInstalled\"", StringComparison.OrdinalIgnoreCase);
            if (sectionIdx < 0)
                return items;

            int braceStart = text.IndexOf('{', sectionIdx);
            if (braceStart < 0)
                return items;

            // Extract matching outer block for WorkshopItemsInstalled
            int depth = 0;
            int braceEnd = -1;
            for (int i = braceStart; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        braceEnd = i;
                        break;
                    }
                }
            }

            if (braceEnd <= braceStart)
                return items;

            string block = text.Substring(braceStart + 1, braceEnd - braceStart - 1);
            MatchCollection itemMatches = Regex.Matches(block, @"""(\d+)""\s*\{([^}]*)\}", RegexOptions.Singleline);
            foreach (Match m in itemMatches)
            {
                string fid = m.Groups[1].Value;
                string body = m.Groups[2].Value;

                long size = 0;
                Match sm = Regex.Match(body, @"""size""\s+""(\d+)""", RegexOptions.IgnoreCase);
                if (sm.Success) long.TryParse(sm.Groups[1].Value, out size);

                DateTime? updated = null;
                Match tm = Regex.Match(body, @"""timeupdated""\s+""(\d+)""", RegexOptions.IgnoreCase);
                if (tm.Success && long.TryParse(tm.Groups[1].Value, out long unix) && unix > 0)
                    updated = DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime;

                items.Add(new SteamWorkshopItem
                {
                    PublishedFileId = fid,
                    Title = $"Workshop Item #{fid}",
                    SizeBytes = size,
                    UpdatedUtc = updated
                });
            }

            return items;
        }

        private static async Task<JObject> GetJsonObjectAsync(string url, CancellationToken ct)
        {
            using (HttpResponseMessage resp = await Http.GetAsync(url, ct).ConfigureAwait(false))
            {
                if (!resp.IsSuccessStatusCode)
                    return null;
                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(body) || body.TrimStart().StartsWith("<", StringComparison.Ordinal))
                    return null;
                return JObject.Parse(body);
            }
        }

        private static string CleanText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            string cleaned = WebUtility.HtmlDecode(raw);
            cleaned = BbBlockBreakRegex.Replace(cleaned, "\n");
            cleaned = BbBulletRegex.Replace(cleaned, "\n• ");
            cleaned = HtmlTagRegex.Replace(cleaned, " ");
            cleaned = BbCodeRegex.Replace(cleaned, string.Empty);
            cleaned = MultiWhitespaceRegex.Replace(cleaned, " ");
            cleaned = MultiNewlineRegex.Replace(cleaned, "\n\n");
            return cleaned.Trim();
        }
    }
}
