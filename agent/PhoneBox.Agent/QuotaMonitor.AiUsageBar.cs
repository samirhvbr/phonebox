using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// ai-usagebar as the source of the quota cards (this fork, see docs/FORK-NOTES.md). While <c>codexBar.aiUsageBar</c> is on,
/// the widgets, the quota rules and GET /api/quotas read the installed CLI's report (<see cref="AiUsageBar"/>), and neither
/// CodexBar nor any built-in reader is started: when the CLI fails, the cards say so.
/// </summary>
public sealed partial class QuotaMonitor
{
    /// <summary>The report is asked for once a minute at most. ai-usagebar answers from its own cache first.</summary>
    internal const long AiUsageBarIntervalMs = 60_000;

    /// <summary>The one card of a report that could not be read at all.</summary>
    private const string AiUsageBarFailureId = "ai-usagebar";

    private long _nextAiUsageBar;
    private volatile IReadOnlyList<QuotaProvider>? _aiUsageBar; // null until the first read ends

    internal bool IsAiUsageBarConfigured() => config?.Get().CodexBar.AiUsageBar == true;

    /// <summary>The CLI is started only while an enabled page shows a quota or an enabled rule watches one.</summary>
    internal bool IsAiUsageBarEnabled() => config?.Get() is { CodexBar.AiUsageBar: true } c
        && (c.Widgets(enabledPagesOnly: true).Any(UsesQuotaData) || c.HasQuotaRule());

    private static bool UsesQuotaData(WidgetConfig widget) => widget.Type is "quotas" or "codexbar" or "quotaring"
        || widget.Type == "clock" && widget.Bool("status") != false;

    /// <summary>
    /// The cards of the last report, and one that says why for each id a widget names and the report doesn't have. A report
    /// that failed as a whole says so on the cards of the shared list too, for the widgets that follow it.
    /// </summary>
    private List<QuotaProvider> AiUsageBarSnapshot(long now)
    {
        if (_aiUsageBar is not { } report) return [];
        var cards = AiUsageBar.Snapshot(report, now).ToList();
        var failed = report.Any(p => p.Id == AiUsageBarFailureId);
        var c = config.Get();
        var named = c.Widgets(enabledPagesOnly: true).Where(UsesQuotaData)
            .SelectMany(w => w.Opt("providers") is { ValueKind: JsonValueKind.Array } ids
                ? ids.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!)
                : failed && w.Type != "quotaring" ? c.CodexBar.Providers : [])
            .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        foreach (var id in named)
        {
            // "claude" shows every Claude account (quotaWanted in main.js), so any of them answers for it
            if (cards.Any(p => p.Id == id || p.Id.StartsWith(id + "@", StringComparison.Ordinal))) continue;
            var name = CodexBar.DisplayName(id.Split('@')[0]);
            cards.Add(new QuotaProvider(id, name, "", [], null, null,
                failed ? "ai-usagebar is unavailable" : "Configure " + name + " in ai-usagebar", Source: "ai-usagebar"));
        }
        return cards;
    }

    /// <summary>Returns true for the selected source even without consumers, so idle demand never enables native pollers.</summary>
    internal async Task<bool> RefreshAiUsageBarIfSelectedAsync(CancellationToken ct,
        Func<string, CancellationToken, Task<IReadOnlyList<QuotaProvider>>>? read = null)
    {
        if (!IsAiUsageBarConfigured()) return false;
        if (IsAiUsageBarEnabled() && Environment.TickCount64 >= _nextAiUsageBar)
        {
            await RefreshAiUsageBarAsync(ct, read);
            _nextAiUsageBar = Environment.TickCount64 + AiUsageBarIntervalMs;
        }
        return true;
    }

    internal async Task RefreshAiUsageBarAsync(CancellationToken ct,
        Func<string, CancellationToken, Task<IReadOnlyList<QuotaProvider>>>? read = null)
    {
        try
        {
            var path = AiUsageBar.Find(config.Get().CodexBar.AiUsageBarPath) ?? throw new FileNotFoundException();
            _aiUsageBar = await (read ?? AiUsageBar.ReadAsync)(path, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) // whatever it is, the quota loop goes on
        {
            // Provider errors can contain account diagnostics; only expose a fixed integration message.
            _aiUsageBar = _aiUsageBar?.Where(p => p.Id != AiUsageBarFailureId).ToList() is { Count: > 0 } last
                ? last.Select(p => p with { Error = "ai-usagebar refresh failed" }).ToList()
                : [new(AiUsageBarFailureId, "ai-usagebar", "", [], null, null,
                    "ai-usagebar is unavailable; check its local settings and executable path", Source: "ai-usagebar")];
            log.LogDebug("ai-usagebar refresh failed ({Kind})", e.GetType().Name);
        }
    }
}
