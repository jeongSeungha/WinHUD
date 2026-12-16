using System.Runtime.InteropServices;

namespace WinHud.Sources.Windows;

/// <summary>DXGI로 그래픽 어댑터를 나열해 이름, 전용 메모리 크기, 어댑터 번호(LUID)를 얻는다.</summary>
internal static class DxgiAdapters
{
    /// <summary>DXGI_ERROR_NOT_FOUND. 어댑터가 더 없다는 뜻이다.</summary>
    private const int NotFound = unchecked((int)0x887A0002);

    /// <summary>DXGI_ADAPTER_FLAG_SOFTWARE.</summary>
    private const uint SoftwareFlag = 2;

    /// <summary>Microsoft가 만든 어댑터(Basic Render Driver, 가상 머신과 원격 데스크톱의 어댑터)는 그래픽카드가 아니다.</summary>
    private const uint MicrosoftVendor = 0x1414;

    public static IReadOnlyList<GpuAdapter> List()
    {
        var factoryId = typeof(IDxgiFactory1).GUID;
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref factoryId, out var factory));
        try
        {
            var adapters = new List<GpuAdapter>();
            for (uint index = 0; ; index++)
            {
                var result = factory.EnumAdapters1(index, out var adapter);
                if (result == NotFound)
                {
                    break;
                }

                Marshal.ThrowExceptionForHR(result);
                try
                {
                    Marshal.ThrowExceptionForHR(adapter.GetDesc1(out var description));
                    adapters.Add(new GpuAdapter(
                        description.Description,
                        ((long)description.LuidHigh << 32) | description.LuidLow,
                        (ulong)description.DedicatedVideoMemory,
                        (description.Flags & SoftwareFlag) != 0 || description.VendorId == MicrosoftVendor));
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }

            return adapters;
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IDxgiFactory1 factory);
}

/// <summary>
/// IDXGIFactory1. COM 인터페이스는 메서드 순서로 불리므로, 부르지 않는 앞쪽 메서드도 자리를 채워 둔다.
/// 순서: IDXGIObject 4개, IDXGIFactory 5개, 그 다음이 EnumAdapters1이다.
/// </summary>
[ComImport]
[Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDxgiFactory1
{
    void SetPrivateData();

    void SetPrivateDataInterface();

    void GetPrivateData();

    void GetParent();

    void EnumAdapters();

    void MakeWindowAssociation();

    void GetWindowAssociation();

    void CreateSwapChain();

    void CreateSoftwareAdapter();

    [PreserveSig]
    int EnumAdapters1(uint index, [MarshalAs(UnmanagedType.Interface)] out IDxgiAdapter1 adapter);
}

/// <summary>IDXGIAdapter1. 순서: IDXGIObject 4개, IDXGIAdapter 3개, 그 다음이 GetDesc1이다.</summary>
[ComImport]
[Guid("29038f61-3839-4626-91fd-086879011a05")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDxgiAdapter1
{
    void SetPrivateData();

    void SetPrivateDataInterface();

    void GetPrivateData();

    void GetParent();

    void EnumOutputs();

    void GetDesc();

    void CheckInterfaceSupport();

    [PreserveSig]
    int GetDesc1(out DxgiAdapterDescription description);
}

/// <summary>DXGI_ADAPTER_DESC1. 필드 순서와 크기를 그대로 맞춘다.</summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DxgiAdapterDescription
{
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string Description;

    public uint VendorId;
    public uint DeviceId;
    public uint SubSystemId;
    public uint Revision;
    public nuint DedicatedVideoMemory;
    public nuint DedicatedSystemMemory;
    public nuint SharedSystemMemory;
    public uint LuidLow;
    public uint LuidHigh;
    public uint Flags;
}
