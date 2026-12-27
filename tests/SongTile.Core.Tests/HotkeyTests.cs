using SongTile.Core.Library;

namespace SongTile.Core.Tests;

[TestClass]
public sealed class HotkeyTests
{
    [TestMethod]
    [DataRow(HotkeyModifiers.Alt, 'X', true)]
    [DataRow(HotkeyModifiers.Control | HotkeyModifiers.Shift, 'K', true)]
    [DataRow(HotkeyModifiers.None, Hotkey.FirstFunctionKey, true)]
    [DataRow(HotkeyModifiers.None, 'K', false)]
    [DataRow(HotkeyModifiers.Shift, 'K', false)]
    [DataRow(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, 'K', false)]
    [DataRow(HotkeyModifiers.Control, 0x1B, false)]
    public void AllowsUpToThreeKeys(HotkeyModifiers modifiers, int key, bool valid) =>
        Assert.AreEqual(valid, new Hotkey(modifiers, key).IsValid);

    [TestMethod]
    public async Task IsSavedAndDefaultsToAltX()
    {
        using var folder = new TempFolder();
        await using var store = new SqliteLibraryStore(folder.File("library.db"));

        var settings = await store.GetSettingsAsync(CancellationToken.None);
        Assert.AreEqual(Hotkey.Default, settings.Hotkey);

        settings.Hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Shift, 'K');
        await store.SaveSettingsAsync(settings, CancellationToken.None);
        Assert.AreEqual(settings.Hotkey, (await store.GetSettingsAsync(CancellationToken.None)).Hotkey);
    }
}
