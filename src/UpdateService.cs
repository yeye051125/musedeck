using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace MuseLaunchpad
{
    internal static class AppInfo
    {
        public const string Version = "2.4.1";
        public const string RepoOwner = "yeye051125";
        public const string RepoName = "musedeck";
        public const string ReleasesPage = "https://github.com/yeye051125/musedeck/releases";
        public const string LatestReleasePage = "https://github.com/yeye051125/musedeck/releases/latest";
    }

    internal sealed class UpdateRelease
    {
        public string Tag { get; set; }
        public string Version { get; set; }
        public string Name { get; set; }
        public string Notes { get; set; }
        public string HtmlUrl { get; set; }
        public DateTime? PublishedAt { get; set; }
    }

    internal sealed class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool Available { get; set; }
        public UpdateRelease Release { get; set; }
        public string Error { get; set; }
    }

    internal static class UpdateService
    {
        sealed class ReleaseDto
        {
            public string tag_name { get; set; }
            public string name { get; set; }
            public string body { get; set; }
            public string html_url { get; set; }
            public string published_at { get; set; }
        }

        public static UpdateCheckResult CheckLatest()
        {
            var result = new UpdateCheckResult();
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                string url = "https://api.github.com/repos/" + AppInfo.RepoOwner + "/" + AppInfo.RepoName + "/releases/latest";
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.UserAgent = "MuseDeck/" + AppInfo.Version;
                request.Accept = "application/vnd.github+json";
                request.Timeout = 10000;
                request.ReadWriteTimeout = 10000;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                string json;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    json = reader.ReadToEnd();
                var dto = new JavaScriptSerializer().Deserialize<ReleaseDto>(json);
                if (dto == null || string.IsNullOrWhiteSpace(dto.tag_name)) throw new InvalidDataException("GitHub returned no release tag.");
                string remoteVersion;
                bool newer = UpdatePolicy.IsNewer(AppInfo.Version, dto.tag_name, out remoteVersion);
                if (remoteVersion == null) throw new InvalidDataException("Unrecognized release version: " + dto.tag_name);
                DateTime published;
                result.Release = new UpdateRelease
                {
                    Tag = dto.tag_name,
                    Version = remoteVersion,
                    Name = string.IsNullOrWhiteSpace(dto.name) ? dto.tag_name : dto.name,
                    Notes = string.IsNullOrWhiteSpace(dto.body) ? "" : dto.body.Trim(),
                    HtmlUrl = string.IsNullOrWhiteSpace(dto.html_url) ? AppInfo.LatestReleasePage : dto.html_url,
                    PublishedAt = DateTime.TryParse(dto.published_at, out published) ? (DateTime?)published : null
                };
                result.Success = true;
                result.Available = newer;
            }
            catch (WebException ex)
            {
                var resp = ex.Response as HttpWebResponse;
                result.Error = resp != null ? "GitHub HTTP " + (int)resp.StatusCode + " · " + ex.Message : ex.Message;
            }
            catch (Exception ex) { result.Error = ex.Message; }
            return result;
        }
    }

    internal static class UpdatePolicy
    {
        public static bool TryParseTag(string tag, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(tag)) return false;
            var match = Regex.Match(tag.Trim(), @"^[vV]?(\d+(?:\.\d+){1,3})$");
            return match.Success && Version.TryParse(match.Groups[1].Value, out version);
        }

        public static bool IsNewer(string current, string latestTag, out string normalizedLatest)
        {
            normalizedLatest = null;
            Version local, remote;
            if (!Version.TryParse(current, out local) || !TryParseTag(latestTag, out remote)) return false;
            normalizedLatest = remote.ToString();
            return remote > local;
        }

        public static bool IsSuppressed(string version, string skippedVersion, string snoozeVersion, DateTime? snoozeUntilUtc, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(version)) return false;
            if (string.Equals(skippedVersion, version, StringComparison.OrdinalIgnoreCase)) return true;
            return snoozeUntilUtc.HasValue && snoozeUntilUtc.Value > utcNow
                && string.Equals(snoozeVersion, version, StringComparison.OrdinalIgnoreCase);
        }

        public static DateTime SnoozeUntil(DateTime utcNow) { return utcNow.AddHours(24); }
    }
}
