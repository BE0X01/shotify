using System.Net;
using System.Text.Json;

namespace Shotfy;

internal static class ReleaseUpdates
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };
    public const string ReleasesUrl = "https://github.com/BE0X01/Shotify/releases/latest";
    public static Version Current { get; } = typeof(ReleaseUpdates).Assembly.GetName().Version ?? new Version(1, 0, 0);
    public static string Display(Version version) => version.Revision > 0 ? version.ToString(4) :
        $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";

    internal static Version ParseTag(string? tag)
    {
        if (tag?.StartsWith('v') == true) tag = tag[1..];
        if (!Version.TryParse(tag, out var version)) throw new FormatException("릴리즈 버전 형식이 올바르지 않습니다.");
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }

    public static async Task<Version?> FetchAsync(CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/BE0X01/Shotify/releases/latest");
        request.Headers.UserAgent.ParseAdd($"shotfy/{Display(Current)}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        return ParseTag(json.RootElement.GetProperty("tag_name").GetString());
    }
}
