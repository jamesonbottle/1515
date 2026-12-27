using SongTile.Core.Settings;
using SongTile.Core.ViewModels;

namespace SongTile.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Nothing_secret_is_filled_in_by_default()
    {
        var defaults = new AppSettings();

        Assert.Equal("", defaults.ApiKey);
        Assert.Equal("", defaults.AndroidCert);
    }

    [Fact]
    public void Pasted_certificates_are_tidied()
    {
        var pasted = Sample.Settings with { AndroidCert = " aa:bb:cc ", Language = "EN-us", Country = "us" };

        var tidy = SettingsValidator.Normalize(pasted);

        Assert.Equal("AABBCC", tidy.AndroidCert);
        Assert.Equal("en-US", tidy.Language);
        Assert.Equal("US", tidy.Country);
    }

    [Fact]
    public void Validation_reports_each_missing_value()
    {
        Assert.Equal(2, SettingsValidator.Validate(new AppSettings()).Count);
        Assert.Empty(SettingsValidator.Validate(Sample.Settings));
    }

    [Fact]
    public void Saved_settings_load_again()
    {
        new JsonSettingsStore(FilePath).Save(Sample.Settings);

        Assert.Equal(Sample.Settings, new JsonSettingsStore(FilePath).Load());
    }

    [Fact]
    public void A_missing_file_gives_the_defaults()
    {
        Assert.Equal(new AppSettings(), new JsonSettingsStore(FilePath).Load());
    }

    [Fact]
    public void A_damaged_file_is_reported()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ not json");

        Assert.Throws<SettingsException>(() => new JsonSettingsStore(FilePath).Load());
    }

    [Fact]
    public void The_settings_screen_saves_only_valid_values()
    {
        var store = new MemorySettingsStore(new AppSettings());
        var screen = new SettingsViewModel(store);

        Assert.False(screen.TrySave());
        Assert.True(screen.HasError);
        Assert.Equal(new AppSettings(), store.Current);

        screen.ApiKey = " test-key ";
        screen.AndroidCert = new string('a', 40);

        Assert.True(screen.TrySave());
        Assert.False(screen.HasError);
        Assert.Equal(Sample.Settings, store.Current);
    }
}
