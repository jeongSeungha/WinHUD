using System.Text;
using WinHud.App.Settings;

namespace WinHud.App.Tests.Settings;

public sealed class SecretStoreTests : IDisposable
{
    private const string Address = "https://calendar.example.test/published/secret-token/calendar.ics";

    private readonly TempFolder _folder = new("secrets");
    private readonly string _path;

    public SecretStoreTests() => _path = _folder.File("WinHUD", "secrets.dat");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Nothing_is_stored_at_first()
    {
        Assert.Null(new SecretStore(_path).Read(SecretStore.CalendarAddressName));
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void A_written_value_is_read_back_by_another_instance()
    {
        new SecretStore(_path).Write(SecretStore.CalendarAddressName, Address);

        Assert.Equal(Address, new SecretStore(_path).Read(SecretStore.CalendarAddressName));
    }

    [Fact]
    public void The_file_does_not_hold_the_value_in_plain_text()
    {
        new SecretStore(_path).Write(SecretStore.CalendarAddressName, Address);

        var bytes = File.ReadAllBytes(_path);
        Assert.DoesNotContain("secret-token", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("secret-token", Encoding.Unicode.GetString(bytes));
        Assert.DoesNotContain("calendarUrl", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Writing_again_replaces_the_value()
    {
        var store = new SecretStore(_path);
        store.Write(SecretStore.CalendarAddressName, Address);

        store.Write(SecretStore.CalendarAddressName, Address + "?v=2");

        Assert.Equal(Address + "?v=2", store.Read(SecretStore.CalendarAddressName));
    }

    [Fact]
    public void Values_are_kept_apart_by_name()
    {
        var store = new SecretStore(_path);
        store.Write(SecretStore.CalendarAddressName, Address);
        store.Write("other", "value");

        Assert.True(store.Remove("other"));

        Assert.Equal(Address, store.Read(SecretStore.CalendarAddressName));
        Assert.Null(store.Read("other"));
    }

    [Fact]
    public void Removing_the_last_value_deletes_the_file()
    {
        var store = new SecretStore(_path);
        store.Write(SecretStore.CalendarAddressName, Address);

        Assert.True(store.Remove(SecretStore.CalendarAddressName));

        Assert.Null(store.Read(SecretStore.CalendarAddressName));
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void Removing_a_value_that_is_not_there_reports_it()
    {
        Assert.False(new SecretStore(_path).Remove(SecretStore.CalendarAddressName));
    }

    [Fact]
    public void A_file_that_cannot_be_decrypted_reads_as_empty_and_can_be_replaced()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllBytes(_path, Encoding.UTF8.GetBytes("this is not an encrypted file"));
        var store = new SecretStore(_path);

        Assert.Null(store.Read(SecretStore.CalendarAddressName));

        store.Write(SecretStore.CalendarAddressName, Address);
        Assert.Equal(Address, store.Read(SecretStore.CalendarAddressName));
    }

    [Fact]
    public void No_temporary_file_is_left_behind()
    {
        new SecretStore(_path).Write(SecretStore.CalendarAddressName, Address);

        Assert.Equal(new[] { _path }, Directory.GetFiles(Path.GetDirectoryName(_path)!));
    }
}
