using System.Text;
using WinHud.Experiments.Assistant.Cloud;

namespace WinHud.Experiments.Assistant.Tests;

public class KeyStoreTests
{
    [Fact]
    public void Keys_are_saved_per_provider_encrypted_and_cleared()
    {
        var path = Path.Combine(Path.GetTempPath(), "winhud-keys-" + Guid.NewGuid().ToString("N"), "keys.dat");
        var store = new KeyStore(path);
        try
        {
            Assert.Null(store.Load("claude"));

            store.Save("claude", "test-key-one");
            store.Save("gemini", "test-key-two");

            Assert.Equal("test-key-one", store.Load("claude"));
            Assert.Equal("test-key-two", store.Load("gemini"));
            Assert.DoesNotContain("test-key-one", Encoding.UTF8.GetString(File.ReadAllBytes(path)));
            Assert.True(store.Clear());
            Assert.False(File.Exists(path));
            Assert.False(store.Clear());
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }
    }
}
