namespace WinHud.Sources.Windows;

/// <summary>그래픽 어댑터 하나. Luid는 성능 카운터의 인스턴스 이름에 나오는 어댑터 번호다.</summary>
internal sealed record GpuAdapter(string Name, long Luid, ulong DedicatedBytes, bool IsSoftware);

internal static class GpuAdapterPicker
{
    /// <summary>
    /// 소프트웨어 어댑터를 빼고 전용 메모리가 가장 큰 어댑터를 고른다.
    /// 내장 그래픽과 외장 그래픽카드가 함께 있으면 외장이 골라진다. 크기가 같으면 먼저 나온 것을 쓴다.
    /// </summary>
    public static GpuAdapter? Pick(IEnumerable<GpuAdapter> adapters) =>
        adapters
            .Where(adapter => !adapter.IsSoftware)
            .OrderByDescending(adapter => adapter.DedicatedBytes)
            .FirstOrDefault();
}
