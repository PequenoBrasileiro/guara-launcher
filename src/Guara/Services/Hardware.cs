using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Guara;

sealed record GpuInfo(string Name, double? DedicatedGiB);
sealed record ComputerInfo(string Cpu, IReadOnlyList<GpuInfo> Gpus, double RamGiB, string Os, string Storage)
{
    public string GpuSummary => Gpus.Count == 0 ? "GPU não identificada" :
        string.Join("  •  ", Gpus.Select(gpu => gpu.DedicatedGiB is double memory
            ? $"{gpu.Name} ({memory:F1} GB)" : gpu.Name));
    public string SuggestedProfile
    {
        get
        {
            double videoMemory = Gpus.Select(gpu => gpu.DedicatedGiB ?? 0).DefaultIfEmpty().Max();
            if (!Avx2.IsSupported || RamGiB < 12 || videoMemory < 4) return "Desempenho";
            return RamGiB >= 24 && videoMemory >= 10 ? "Qualidade" : "Equilibrado";
        }
    }
    public IEnumerable<string> Notices()
    {
        if (!Avx2.IsSupported) yield return "A CPU não disponibiliza AVX2, exigido pelo runtime.";
        if (RamGiB is > 0 and < 12) yield return "A memória instalada pode limitar a estabilidade.";
        if (Gpus.Count == 0 || Gpus.All(gpu => gpu.DedicatedGiB is null))
            yield return "O Windows não informou a VRAM dedicada.";
        if (Storage == "HDD") yield return "O HDD pode aumentar o tempo de carregamento.";
        if (Gpus.Any(gpu => Hardware.IsPolaris(gpu.Name)))
            yield return "GPU Polaris detectada. O desempenho pode variar conforme o driver e a compilação de shaders.";
    }
}

static class Hardware
{
    public const double GiB = 1073741824d;
    [StructLayout(LayoutKind.Sequential)]
    struct Memory { public uint Size, Load; public ulong Total, Free, Commit, CommitFree, Virtual, VirtualFree, Extended; }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GlobalMemoryStatusEx(ref Memory memory);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, FileShare share, IntPtr security,
        FileMode mode, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, uint inputLength,
        [Out] byte[] output, uint outputLength, out uint written, IntPtr overlapped);

    public static (double Total, double Free, double CommitFree) Ram()
    {
        var memory = new Memory { Size = (uint)Marshal.SizeOf<Memory>() };
        return GlobalMemoryStatusEx(ref memory)
            ? (memory.Total / GiB, memory.Free / GiB, memory.CommitFree / GiB) : (0, 0, 0);
    }

    public static ComputerInfo Detect(string gameFolder)
    {
        using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        Version version = Environment.OSVersion.Version;
        string os = version.Major == 10 ? (version.Build >= 22000 ? "Windows 11" : "Windows 10") : "Windows";
        return new(cpu?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? "CPU não identificada",
            Graphics(), Ram().Total, $"{os} · build {version.Build}", DriveType(gameFolder));
    }

    public static bool IsPolaris(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name, @"\bRX\s*(?:4[567]0|5[45689]0)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct AdapterInfo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
        public uint VendorId, DeviceId, SubsystemId, Revision;
        public nuint VideoBytes, SystemBytes, SharedBytes;
        public long Luid;
        public uint Flags;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int EnumAdapter(IntPtr factory, uint index, out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetAdapterInfo(IntPtr adapter, out AdapterInfo info);

    [DllImport("dxgi.dll")]
    static extern int CreateDXGIFactory1(in Guid interfaceId, out IntPtr factory);

    static T Method<T>(IntPtr instance, int index) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), index * IntPtr.Size));

    static List<GpuInfo> Graphics()
    {
        // IDXGIFactory1 and IDXGIAdapter1 embed the inherited COM methods first.
        const int enumerateAdapters = 12;
        const int getAdapterDescription = 10;
        const uint softwareAdapter = 2;
        var result = new List<GpuInfo>();
        var id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if (CreateDXGIFactory1(id, out IntPtr factory) < 0) return result;
        try
        {
            var enumerate = Method<EnumAdapter>(factory, enumerateAdapters);
            for (uint index = 0; enumerate(factory, index, out IntPtr adapter) == 0; index++)
            {
                try
                {
                    if (Method<GetAdapterInfo>(adapter, getAdapterDescription)(adapter, out var info) < 0 ||
                        (info.Flags & softwareAdapter) != 0) continue;
                    result.Add(new GpuInfo(info.Name.Trim(), info.VideoBytes > 0 ? info.VideoBytes / GiB : null));
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
        return result;
    }

    static string DriveType(string folder)
    {
        string? root = Path.GetPathRoot(folder);
        if (root is not { Length: 3 } || root[1] != ':') return "Tipo não identificado";
        using var handle = CreateFile(@"\\.\" + root[..2], 0, FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
        if (handle.IsInvalid) return "Tipo não identificado";

        // IOCTL_STORAGE_QUERY_PROPERTY, StorageDeviceSeekPenaltyProperty.
        byte[] query = new byte[12];
        query[0] = 7;
        byte[] result = new byte[12];
        if (!DeviceIoControl(handle, 0x002D1400, query, (uint)query.Length, result, (uint)result.Length, out uint read, IntPtr.Zero) || read < 9)
            return "Tipo não identificado";
        return result[8] == 0 ? "SSD / sem busca mecânica" : "HDD";
    }
}
