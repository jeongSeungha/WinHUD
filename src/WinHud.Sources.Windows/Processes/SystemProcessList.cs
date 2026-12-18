using System.Runtime.InteropServices;
using System.Text;

namespace WinHud.Sources.Windows;

/// <summary>
/// Windows가 주는 전체 프로세스 목록에서 번호, 이름, 누적 CPU 시간을 읽는다. 작업 관리자와 같은 출처다.
/// 프로세스를 하나씩 열지 않으므로 관리자 권한이 없어도 시스템 계정으로 도는 프로세스까지 읽힌다(06 문서 13.4절).
/// 버퍼는 한 번 잡아 두고 다시 쓴다. 한 번에 한 곳에서만 부른다.
/// </summary>
internal sealed class SystemProcessList
{
    private const int SystemProcessInformation = 5;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    private const int StartLength = 1024 * 1024;
    private const int MaxLength = 64 * 1024 * 1024;

    private byte[] _buffer = GC.AllocateUninitializedArray<byte>(StartLength, pinned: true);

    public IReadOnlyList<ProcessSample> Read()
    {
        while (true)
        {
            var status = NtQuerySystemInformation(SystemProcessInformation, _buffer, _buffer.Length, out var written);
            if (status == StatusInfoLengthMismatch && _buffer.Length < MaxLength)
            {
                // 그 사이에 프로세스가 더 늘 수 있으므로 알려 준 크기보다 넉넉히 잡는다.
                var length = Math.Min(MaxLength, Math.Max(_buffer.Length * 2, written + (written / 4)));
                _buffer = GC.AllocateUninitializedArray<byte>(length, pinned: true);
                continue;
            }

            if (status < 0)
            {
                throw new InvalidOperationException($"The process list could not be read (status 0x{status:X8}).");
            }

            var address = Marshal.UnsafeAddrOfPinnedArrayElement(_buffer, 0);
            return Parse(_buffer.AsSpan(0, Math.Clamp(written, 0, _buffer.Length)), address);
        }
    }

    /// <summary>
    /// 목록을 푼다. address는 buffer가 놓인 주소다. 이름은 buffer 안을 가리키는 주소로 오므로 그 차이로 자리를 찾는다.
    /// 유휴 프로세스(번호 0)는 뺀다. 버퍼 밖을 가리키는 값은 믿지 않는다. 이름이 밖을 가리키면 빈 이름으로, 다음 항목이 밖이면 거기서 끝낸다.
    /// </summary>
    internal static List<ProcessSample> Parse(ReadOnlySpan<byte> buffer, nint address)
    {
        var samples = new List<ProcessSample>();
        var size = Marshal.SizeOf<ProcessEntry>();
        long offset = 0;
        while (offset <= buffer.Length - size)
        {
            var entry = MemoryMarshal.Read<ProcessEntry>(buffer[(int)offset..]);
            var id = (long)entry.UniqueProcessId;
            if (id is > 0 and <= int.MaxValue)
            {
                var ticks = Math.Max(0, entry.UserTime) + Math.Max(0, entry.KernelTime);
                samples.Add(new ProcessSample((int)id, Name(buffer, address, entry.ImageName), TimeSpan.FromTicks(ticks)));
            }

            if (entry.NextEntryOffset == 0)
            {
                break;
            }

            offset += entry.NextEntryOffset;
        }

        return samples;
    }

    /// <summary>끝의 ".exe"만 뗀다. .NET의 Process.ProcessName과 같은 모양이다.</summary>
    internal static string ShortName(string image) =>
        image.Length > 4 && image.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? image[..^4] : image;

    private static string Name(ReadOnlySpan<byte> buffer, nint address, UnicodeText text)
    {
        var start = (long)text.Buffer - (long)address;
        if (text.Buffer == 0 || text.Length == 0 || text.Length % 2 != 0 || start < 0 || start > buffer.Length - text.Length)
        {
            return "";
        }

        return ShortName(Encoding.Unicode.GetString(buffer.Slice((int)start, text.Length)));
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    private static extern int NtQuerySystemInformation(int systemInformationClass, byte[] systemInformation, int systemInformationLength, out int returnLength);

    /// <summary>Windows의 SYSTEM_PROCESS_INFORMATION 앞부분. 필드 순서와 크기를 그대로 맞춘다. 뒤의 필드는 쓰지 않는다.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ProcessEntry
    {
        public uint NextEntryOffset;
        public uint NumberOfThreads;
        public long WorkingSetPrivateSize;
        public uint HardFaultCount;
        public uint NumberOfThreadsHighWatermark;
        public ulong CycleTime;
        public long CreateTime;
        public long UserTime;
        public long KernelTime;
        public UnicodeText ImageName;
        public int BasePriority;
        public nint UniqueProcessId;
    }

    /// <summary>Windows의 UNICODE_STRING. Length는 글자 수가 아니라 바이트 수다.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct UnicodeText
    {
        public ushort Length;
        public ushort MaximumLength;
        public nint Buffer;
    }
}
