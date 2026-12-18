namespace WinHud.Sources.Windows.Tests;

public class DxgiAdaptersTests
{
    /// <summary>자동 빌드 기계에도 소프트웨어 어댑터(Microsoft Basic Render Driver)는 있다.</summary>
    [Fact]
    public void Lists_the_adapters_windows_knows()
    {
        var adapters = DxgiAdapters.List();

        Assert.NotEmpty(adapters);
        Assert.All(adapters, adapter => Assert.False(string.IsNullOrWhiteSpace(adapter.Name)));
    }
}
