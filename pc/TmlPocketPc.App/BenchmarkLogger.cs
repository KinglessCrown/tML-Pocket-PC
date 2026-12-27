using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TmlPocketPc.App;

public sealed class BenchmarkSample
{
    public DateTime TimestampUtc { get; set; }
    public double Fps { get; set; }
    public double AvgMs { get; set; }
    public double P95Ms { get; set; }
    public double Low1Fps { get; set; }
    public double MaxMs { get; set; }
    public double HeapMiB { get; set; }
    public double RamMiB { get; set; }
}

public sealed class BenchmarkSummary
{
    public string SessionId { get; set; } = "";
    public string Profile { get; set; } = "Default";
    public DateTime StartedUtc { get; set; }
    public int SampleCount { get; set; }
    public double AvgFps { get; set; }
    public double Low1Fps { get; set; }
    public double P95Ms { get; set; }
    public double SlowestMs { get; set; }
    public double PeakRamMiB { get; set; }
    public string CsvPath { get; set; } = "";
}

public sealed class BenchmarkLogger
{
    private static readonly Regex PerfStatsRegex = new(
        @"\[MobilePerfStats\].*?fps=(?<fps>[0-9.]+)\s+avg=(?<avg>[0-9.]+)ms\s+p95=(?<p95>[0-9.]+)ms\s+1%low=(?<low1>[0-9.]+)\s+max=(?<max>[0-9.]+)ms.*?heap=(?<heap>[0-9.]+)MiB",
        RegexOptions.Compiled);

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly string _dataRoot;
    private readonly string _profile;
    private readonly string _sessionId;
    private readonly string _csvPath;
    private readonly DateTime _startedUtc;
    private readonly List<BenchmarkSample> _samples = new();

    public BenchmarkLogger(string dataRoot, string profile)
    {
        _dataRoot = dataRoot;
        _profile = profile;
        _startedUtc = DateTime.UtcNow;
        _sessionId = _startedUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        var dir = GetBenchmarksDir(dataRoot);
        Directory.CreateDirectory(dir);
        _csvPath = Path.Combine(dir, $"bench-{_sessionId}.csv");
        File.WriteAllText(_csvPath, "timestamp_utc,fps,avg_ms,p95_ms,low1_fps,max_ms,heap_mib,ram_mib" + Environment.NewLine);
    }

    public static string GetBenchmarksDir(string dataRoot) => Path.Combine(dataRoot, "benchmarks");

    public static string GetSummaryPath(string dataRoot) => Path.Combine(GetBenchmarksDir(dataRoot), "summary.json");

    public BenchmarkSample? TryIngestLine(string line, double processRamMiB)
    {
        if (!line.Contains("[MobilePerfStats]", StringComparison.Ordinal))
            return null;

        var m = PerfStatsRegex.Match(line);
        if (!m.Success)
            return null;

        static double Parse(Group g) =>
            double.TryParse(g.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

        var sample = new BenchmarkSample
        {
            TimestampUtc = DateTime.UtcNow,
            Fps = Parse(m.Groups["fps"]),
            AvgMs = Parse(m.Groups["avg"]),
            P95Ms = Parse(m.Groups["p95"]),
            Low1Fps = Parse(m.Groups["low1"]),
            MaxMs = Parse(m.Groups["max"]),
            HeapMiB = Parse(m.Groups["heap"]),
            RamMiB = processRamMiB > 0 ? processRamMiB : Parse(m.Groups["heap"])
        };

        _samples.Add(sample);
        var csvLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{sample.TimestampUtc:O},{sample.Fps:F1},{sample.AvgMs:F2},{sample.P95Ms:F2},{sample.Low1Fps:F1},{sample.MaxMs:F2},{sample.HeapMiB:F1},{sample.RamMiB:F1}");
        File.AppendAllText(_csvPath, csvLine + Environment.NewLine);
        return sample;
    }

    public BenchmarkSummary? FinalizeAndSave()
    {
        if (_samples.Count == 0)
            return null;

        var summary = new BenchmarkSummary
        {
            SessionId = _sessionId,
            Profile = _profile,
            StartedUtc = _startedUtc,
            SampleCount = _samples.Count,
            AvgFps = Math.Round(_samples.Average(s => s.Fps), 1),
            Low1Fps = Math.Round(_samples.Min(s => s.Low1Fps), 1),
            P95Ms = Math.Round(_samples.Average(s => s.P95Ms), 2),
            SlowestMs = Math.Round(_samples.Max(s => s.MaxMs), 2),
            PeakRamMiB = Math.Round(_samples.Max(s => s.RamMiB), 1),
            CsvPath = _csvPath
        };

        var history = LoadHistory(_dataRoot);
        history.Insert(0, summary);
        if (history.Count > 50)
            history = history.Take(50).ToList();

        File.WriteAllText(GetSummaryPath(_dataRoot), JsonSerializer.Serialize(history, JsonOpts));
        return summary;
    }

    public static List<BenchmarkSummary> LoadHistory(string dataRoot)
    {
        var path = GetSummaryPath(dataRoot);
        if (!File.Exists(path))
            return new List<BenchmarkSummary>();
        try
        {
            return JsonSerializer.Deserialize<List<BenchmarkSummary>>(File.ReadAllText(path)) ?? new List<BenchmarkSummary>();
        }
        catch
        {
            return new List<BenchmarkSummary>();
        }
    }
}
