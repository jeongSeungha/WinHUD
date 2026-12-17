using System.Runtime.InteropServices;
using System.Text;

namespace WinHud.Sources.Windows.Tests;

public class SystemProcessListTests
{
    // 가짜 버퍼가 놓였다고 치는 주소. 이름의 주소는 이 값에 버퍼 안의 자리를 더한 것이다.
    private const long Base = 0x10000;

    private static readonly int EntrySize = Marshal.SizeOf<SystemProcessList.ProcessEntry>();

    private sealed record Fake(long Id, string? Name, long UserTicks = 0, long KernelTicks = 0);

    // Windows가 주는 것과 같은 모양으로 항목을 잇고, 이름은 항목들 뒤에 둔다.
    private static byte[] Buffer(params Fake[] processes)
    {
        var names = processes.Select(process => process.Name is null ? Array.Empty<byte>() : Encoding.Unicode.GetBytes(process.Name)).ToArray();
        var buffer = new byte[(EntrySize * processes.Length) + names.Sum(name => name.Length)];
        var nameAt = EntrySize * processes.Length;
        for (var index = 0; index < processes.Length; index++)
        {
            var process = processes[index];
            var entry = new SystemProcessList.ProcessEntry
            {
                NextEntryOffset = index == processes.Length - 1 ? 0u : (uint)EntrySize,
                UserTime = process.UserTicks,
                KernelTime = process.KernelTicks,
                UniqueProcessId = (nint)process.Id,
                ImageName = new SystemProcessList.UnicodeText
                {
                    Length = (ushort)names[index].Length,
                    MaximumLength = (ushort)names[index].Length,
                    Buffer = names[index].Length == 0 ? 0 : (nint)(Base + nameAt),
                },
            };
            MemoryMarshal.Write(buffer.AsSpan(index * EntrySize), in entry);
            names[index].CopyTo(buffer, nameAt);
            nameAt += names[index].Length;
        }

        return buffer;
    }

    [Fact]
    public void Every_entry_gives_its_id_short_name_and_cpu_time()
    {
        var buffer = Buffer(new Fake(4, "System", 10, 30), new Fake(1234, "app.exe", 200, 100));

        var samples = SystemProcessList.Parse(buffer, (nint)Base);

        Assert.Equal(
            new[]
            {
                new ProcessSample(4, "System", TimeSpan.FromTicks(40)),
                new ProcessSample(1234, "app", TimeSpan.FromTicks(300)),
            },
            samples);
    }

    [Fact]
    public void The_idle_process_is_left_out()
    {
        var buffer = Buffer(new Fake(0, null, 0, 999_999), new Fake(4, "System", 0, 5));

        var samples = SystemProcessList.Parse(buffer, (nint)Base);

        Assert.Equal(4, Assert.Single(samples).Id);
    }

    [Fact]
    public void A_name_outside_the_buffer_is_empty_but_the_process_is_kept()
    {
        var buffer = Buffer(new Fake(7, "seven.exe", 1, 1));
        var entry = MemoryMarshal.Read<SystemProcessList.ProcessEntry>(buffer);
        entry.ImageName.Buffer = (nint)(Base + buffer.Length);
        MemoryMarshal.Write(buffer, in entry);

        var sample = Assert.Single(SystemProcessList.Parse(buffer, (nint)Base));

        Assert.Equal(new ProcessSample(7, "", TimeSpan.FromTicks(2)), sample);
    }

    [Fact]
    public void A_next_entry_past_the_end_stops_the_list()
    {
        var buffer = Buffer(new Fake(7, "seven", 1, 1), new Fake(8, "eight", 1, 1));
        var entry = MemoryMarshal.Read<SystemProcessList.ProcessEntry>(buffer);
        entry.NextEntryOffset = (uint)buffer.Length;
        MemoryMarshal.Write(buffer, in entry);

        var sample = Assert.Single(SystemProcessList.Parse(buffer, (nint)Base));

        Assert.Equal(7, sample.Id);
    }

    [Fact]
    public void A_buffer_shorter_than_one_entry_is_empty()
    {
        Assert.Empty(SystemProcessList.Parse(new byte[EntrySize - 1], (nint)Base));
    }

    [Theory]
    [InlineData("app.exe", "app")]
    [InlineData("APP.EXE", "APP")]
    [InlineData("System", "System")]
    [InlineData("Memory Compression", "Memory Compression")]
    [InlineData("helper.dll", "helper.dll")]
    [InlineData(".exe", ".exe")]
    public void The_name_drops_only_the_exe_ending(string image, string expected)
    {
        Assert.Equal(expected, SystemProcessList.ShortName(image));
    }
}
