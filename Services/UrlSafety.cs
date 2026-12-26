using System;
using System.Diagnostics;

namespace NiteSteam.Services
{
    public static class UrlSafety
    {
        private static readonly string[] AllowedHosts =
        {
            "store.steampowered.com",
            "steamcommunity.com",
            "steamdb.info",
            "github.com",
            "niteforge.dev",
            "ko-fi.com",
            "donate.goover.dev"
        };

        public static bool IsSafeExternalUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri))
                return false;

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;

            string host = uri.Host;
            foreach (string allowed in AllowedHosts)
            {
                if (string.Equals(host, allowed, StringComparison.OrdinalIgnoreCase) ||
                    host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static void OpenSafeUrl(string url)
        {
            if (!IsSafeExternalUrl(url))
                return;

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                // Ignore shell launch errors.
            }
        }
    }
}
