using System.Runtime.InteropServices;

namespace Guara;

sealed class GpuMeter : IDisposable
{
    const uint MoreData = 0x800007D2;
    const uint FormatDouble = 0x00000200;
    readonly CancellationTokenSource stop = new();
    double latest = double.NaN;

    public GpuMeter(int processId)
    {
        var token = stop.Token;
        _ = Task.Run(() => Sample(processId, token));
    }

    public double? Utilization
    {
        get
        {
            double value = Volatile.Read(ref latest);
            return double.IsFinite(value) ? value : null;
        }
    }

    async Task Sample(int processId, CancellationToken token)
    {
        try
        {
            if (PdhOpenQuery(null, UIntPtr.Zero, out var query) != 0) return;
            try
            {
                if (PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", UIntPtr.Zero, out var counter) != 0)
                    return;
                PdhCollectQueryData(query); // Rate counters require two samples.
                string prefix = $"pid_{processId}_";
                using var interval = new PeriodicTimer(TimeSpan.FromSeconds(2));
                while (await interval.WaitForNextTickAsync(token))
                {
                    if (PdhCollectQueryData(query) != 0)
                    {
                        Volatile.Write(ref latest, double.NaN);
                        continue;
                    }
                    Volatile.Write(ref latest, ReadBusiestEngine(counter, prefix));
                }
            }
            finally { PdhCloseQuery(query); }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException) { }
    }

    static double ReadBusiestEngine(IntPtr counter, string processPrefix)
    {
        uint bytes = 0;
        if (PdhGetFormattedCounterArray(counter, FormatDouble, ref bytes, out _, IntPtr.Zero) != MoreData ||
            bytes is 0 or > 1_048_576) return double.NaN;
        IntPtr buffer = Marshal.AllocHGlobal(checked((int)bytes));
        try
        {
            if (PdhGetFormattedCounterArray(counter, FormatDouble, ref bytes, out uint count, buffer) != 0)
                return double.NaN;
            double busiest = -1;
            int stride = Marshal.SizeOf<CounterItem>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(buffer, i * stride));
                if (item.Status > 1 || !double.IsFinite(item.Value) || item.Value < 0 ||
                    Marshal.PtrToStringUni(item.Name)?.StartsWith(processPrefix, StringComparison.OrdinalIgnoreCase) != true)
                    continue;
                busiest = Math.Max(busiest, item.Value);
            }
            return busiest >= 0 ? Math.Clamp(busiest, 0, 100) : double.NaN;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CounterItem
    {
        public IntPtr Name;
        public uint Status;
        public double Value;
    }

    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint PdhOpenQuery(string? source, UIntPtr data, out IntPtr query);
    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string path, UIntPtr data, out IntPtr counter);
    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);
    [DllImport("pdh.dll")]
    static extern uint PdhCloseQuery(IntPtr query);

    public void Dispose()
    {
        stop.Cancel();
        stop.Dispose();
    }
}
