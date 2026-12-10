using System.Globalization;
using System.Text.RegularExpressions;

namespace Guara;

enum LogLevel { Info, Warn, Error }
sealed record LogEntry(string Text, LogLevel Level);

sealed partial class Telemetry
{
    readonly Queue<LogEntry> entries = new();
    readonly Dictionary<string, Queue<double>> history = new();
    DateTimeOffset frameAt, diskAt, vramAt;
    double? fps, frame, gpuMs, vram, vramBudget, disk;
    int? pipelines;
    public int Revision { get; private set; }
    public int Warnings { get; private set; }
    public int Errors { get; private set; }
    public bool OverVideoBudget => Fresh(vramAt) && overBudget;
    bool overBudget;
    public (double Total, double Free, double CommitFree) Ram { get; private set; }
    public double? ProcessGiB { get; private set; }
    public double? Fps => Fresh(frameAt) ? fps : null;
    public double? Frame => Fresh(frameAt) ? frame : null;
    public double? GpuMs => Fresh(frameAt) ? gpuMs : null;
    public double? Vram => Fresh(vramAt) ? vram : null;
    public double? VramBudget => Fresh(vramAt) ? vramBudget : null;
    public double? Disk => Fresh(diskAt) ? disk : null;
    public int? Pipelines => Fresh(frameAt) ? pipelines : null;
    public IReadOnlyCollection<double> History(string key) =>
        history.TryGetValue(key, out var points) ? points : Array.Empty<double>();

    [GeneratedRegex(@"^\s*(?:\d{4}-\S+\s+)?(INFO|WARN|ERROR)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LevelPattern();
    [GeneratedRegex(@"([\d.]+)\s+fps,\s+([\d.]+)\s+ms/frame")]
    private static partial Regex FramePattern();
    [GeneratedRegex(@";\s*([\d.]+)\s+on the GPU;")]
    private static partial Regex GpuPattern();
    [GeneratedRegex(@"\((\d+) being made\)")]
    private static partial Regex PipelinePattern();
    [GeneratedRegex(@"VRAM census: budget (\d+) MB, in use (\d+) MB \(shared \d+ MB, over the line by (\d+) MB\)")]
    private static partial Regex VramPattern();
    [GeneratedRegex(@"disk reads .*?: ([\d.]+) MB/s")]
    private static partial Regex DiskPattern();

    static bool Fresh(DateTimeOffset time) => DateTimeOffset.UtcNow - time < TimeSpan.FromSeconds(16);
    static double? Number(Group group) => double.TryParse(group.Value, NumberStyles.AllowDecimalPoint,
        CultureInfo.InvariantCulture, out double value) ? value : null;

    public void Accept(string line)
    {
        LogLevel severity = LevelPattern().Match(line).Groups[1].Value.ToUpperInvariant() switch
        {
            "WARN" => LogLevel.Warn, "ERROR" => LogLevel.Error, _ => LogLevel.Info
        };
        if (severity == LogLevel.Warn) Warnings++;
        if (severity == LogLevel.Error) Errors++;
        Push(entries, new LogEntry(line, severity), 1000);
        Revision++;

        if (line.Contains(" fps,", StringComparison.Ordinal))
        {
            var report = FramePattern().Match(line);
            if (report.Success)
            {
                frameAt = DateTimeOffset.UtcNow;
                fps = Number(report.Groups[1]);
                frame = Number(report.Groups[2]);
                gpuMs = Number(GpuPattern().Match(line).Groups[1]);
                pipelines = int.TryParse(PipelinePattern().Match(line).Groups[1].Value, out int count) ? count : null;
                Sample("fps", fps);
                Sample("frame", frame);
            }
        }
        if (line.Contains("VRAM census: budget", StringComparison.Ordinal))
        {
            var report = VramPattern().Match(line);
            if (report.Success)
            {
                vramAt = DateTimeOffset.UtcNow;
                vramBudget = Number(report.Groups[1]);
                vram = Number(report.Groups[2]);
                overBudget = Number(report.Groups[3]) > 0;
                Sample("vram", vram / 1024);
            }
        }
        if (line.Contains("disk reads ", StringComparison.Ordinal))
        {
            var report = DiskPattern().Match(line);
            if (report.Success)
            {
                diskAt = DateTimeOffset.UtcNow;
                disk = Number(report.Groups[1]);
            }
        }
    }

    public IEnumerable<LogEntry> Filter(string query, LogLevel? level) =>
        entries.Where(entry => (!level.HasValue || entry.Level == level) &&
            entry.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase));

    public void SampleMemory(double? processGiB)
    {
        Ram = Hardware.Ram();
        ProcessGiB = processGiB;
        if (Ram.Total > 0) Sample("ram", Ram.Total - Ram.Free);
        Sample("process", processGiB);
    }

    public void Clear()
    {
        entries.Clear();
        frameAt = vramAt = diskAt = default;
        history.Clear();
        Warnings = Errors = 0;
        overBudget = false;
        Revision++;
    }

    void Sample(string key, double? value)
    {
        if (value is not double measurement) return;
        if (!history.TryGetValue(key, out var points)) history[key] = points = new();
        Push(points, measurement, 120);
    }

    static void Push<T>(Queue<T> items, T item, int limit)
    {
        if (items.Count == limit) items.Dequeue();
        items.Enqueue(item);
    }
}
