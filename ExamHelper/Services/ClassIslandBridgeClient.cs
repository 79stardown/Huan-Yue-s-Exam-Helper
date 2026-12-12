using System.Net.Http;
using System.Text.Json;

namespace ExamHelper.Services;

public sealed class ClassIslandBridgeSnapshot
{
    public bool Ok { get; set; }
    public string Plugin { get; set; } = string.Empty;
    public string PluginVersion { get; set; } = string.Empty;
    public string ServerTime { get; set; } = string.Empty;
    public string ClassPlanName { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string StateText { get; set; } = string.Empty;
    public ClassIslandScheduleItem? Current { get; set; }
    public ClassIslandScheduleItem? Next { get; set; }
    public List<ClassIslandScheduleItem> Today { get; set; } = [];
}

public sealed class ClassIslandScheduleItem
{
    public string Name { get; set; } = string.Empty;
    public string Teacher { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Start { get; set; } = string.Empty;
    public string End { get; set; } = string.Empty;
    public int RemainingSeconds { get; set; }
}

public sealed class ClassIslandBridgeClient
{
    public const string Endpoint = "http://127.0.0.1:32188/v1/schedule";
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(2)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<ClassIslandBridgeSnapshot?> FetchAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await Http.GetAsync(Endpoint, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var snapshot = await JsonSerializer.DeserializeAsync<ClassIslandBridgeSnapshot>(
                stream,
                JsonOptions,
                cancellationToken);

            if (snapshot is null ||
                !snapshot.Ok ||
                !string.Equals(snapshot.Plugin, "HWWCIP", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return snapshot;
        }
        catch
        {
            return null;
        }
    }
}
