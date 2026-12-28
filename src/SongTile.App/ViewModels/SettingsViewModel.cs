using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using SongTile.Core.Library;
using SongTile.Core.Protocol;
using SongTile.Services;

namespace SongTile.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly IHotkeyService _hotkeys;
    private bool _isRecording;
    private string _hotkeyError = "";
    private string _apiKey;
    private string _androidPackage;
    private string _androidCert;
    private bool _isSaved;
    private bool _autostartRefused;
    private string _errorMessage = "";

    public SettingsViewModel(SettingsService settings, IHotkeyService hotkeys)
    {
        _settings = settings;
        _hotkeys = hotkeys;
        _apiKey = settings.Current.ApiKey;
        _androidPackage = settings.Current.AndroidPackage;
        _androidCert = settings.Current.AndroidCert;

        // It may have been turned off outside the app since it was last applied.
        if (settings.Current.Autostart) _ = ApplyAutostartAsync(true);
    }

    public string ApiKey { get => _apiKey; set => SetField(ref _apiKey, value); }

    public string AndroidPackage { get => _androidPackage; set => SetField(ref _androidPackage, value); }

    public string AndroidCert { get => _androidCert; set => SetField(ref _androidCert, value); }

    // The switches are saved as soon as they change.
    public bool CloseToTray
    {
        get => _settings.Current.CloseToTray;
        set => Set(value, CloseToTray, s => s.CloseToTray = value);
    }

    public bool MinimizeToTray
    {
        get => _settings.Current.MinimizeToTray;
        set => Set(value, MinimizeToTray, s => s.MinimizeToTray = value);
    }

    public bool StartHidden
    {
        get => _settings.Current.StartHidden;
        set => Set(value, StartHidden, s => s.StartHidden = value);
    }

    // What Windows will do. The stored setting keeps what the user asked for, so that it takes
    // effect if Windows later allows it.
    public bool Autostart
    {
        get => _settings.Current.Autostart && !AutostartRefused;
        set
        {
            if (value == Autostart) return;
            AutostartRefused = false;
            _ = TrySaveAsync(s => s.Autostart = value, CancellationToken.None);
            OnPropertyChanged();
            _ = ApplyAutostartAsync(value);
        }
    }

    public bool AutostartRefused
    {
        get => _autostartRefused;
        private set => SetProperty(ref _autostartRefused, value);
    }

    // Saved as the slider moves; the next search uses it.
    public double OverlayOpacityPercent
    {
        get => Math.Round(_settings.Current.OverlayOpacity * 100);
        set
        {
            var opacity = Math.Clamp(value / 100, AppSettings.MinOverlayOpacity, 1);
            if (Math.Abs(opacity - _settings.Current.OverlayOpacity) < 0.001) return;
            _ = TrySaveAsync(s => s.OverlayOpacity = opacity, CancellationToken.None);
            OnPropertyChanged();
        }
    }

    public bool IsRecording
    {
        get => _isRecording;
        private set
        {
            if (SetProperty(ref _isRecording, value)) OnPropertyChanged(nameof(HotkeyText));
        }
    }

    public string HotkeyText =>
        IsRecording ? Strings.Get("HotkeyPrompt") : HotkeyNames.For(_settings.Current.Hotkey);

    public string HotkeyError
    {
        get => _hotkeyError;
        private set
        {
            if (SetProperty(ref _hotkeyError, value)) OnPropertyChanged(nameof(HasHotkeyError));
        }
    }

    public bool HasHotkeyError => HotkeyError.Length > 0;

    public void CancelRecording()
    {
        if (!IsRecording) return;
        IsRecording = false;
        HotkeyError = "";
        _hotkeys.Restore();
    }

    /// <summary>Takes a typed combination; stays recording if it isn't allowed.</summary>
    public async Task RecordAsync(Hotkey hotkey)
    {
        if (!IsRecording) return;
        if (!hotkey.IsValid)
        {
            HotkeyError = Strings.Get("HotkeyInvalid");
            return;
        }
        await ChangeHotkeyAsync(hotkey);
    }

    [RelayCommand]
    private void RecordHotkey()
    {
        _hotkeys.Release();
        HotkeyError = "";
        IsRecording = true;
    }

    [RelayCommand]
    private Task ResetHotkeyAsync() => ChangeHotkeyAsync(Hotkey.Default);

    private async Task ChangeHotkeyAsync(Hotkey hotkey)
    {
        var changed = _hotkeys.TryChange(hotkey);
        IsRecording = false;
        HotkeyError = changed
            ? ""
            : Strings.Get("ShortcutTaken").Replace("{0}", HotkeyNames.For(hotkey), StringComparison.Ordinal);
        if (!changed) return;
        await TrySaveAsync(s => s.Hotkey = hotkey, CancellationToken.None);
        OnPropertyChanged(nameof(HotkeyText));
    }

    public bool IsSaved
    {
        get => _isSaved;
        private set => SetProperty(ref _isSaved, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => ErrorMessage.Length > 0;

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        IsSaved = false;
        var credentials = CredentialValidator.Normalize(new ApiCredentials(ApiKey, AndroidPackage, AndroidCert));
        var problems = CredentialValidator.Validate(credentials);
        if (problems.Count > 0)
        {
            ErrorMessage = string.Join(Environment.NewLine, problems.Select(p => Strings.Get($"Invalid_{p}")));
            return;
        }

        var saved = await TrySaveAsync(
            s => (s.ApiKey, s.AndroidPackage, s.AndroidCert) =
                (credentials.ApiKey, credentials.AndroidPackage, credentials.AndroidCert),
            cancellationToken);
        IsSaved = saved;
    }

    // Autostart.ApplyAsync reports its own failures.
    private async Task ApplyAutostartAsync(bool enabled)
    {
        var applied = await Services.Autostart.ApplyAsync(enabled);
        if (enabled != _settings.Current.Autostart) return;   // switched again meanwhile
        AutostartRefused = !applied;
        OnPropertyChanged(nameof(Autostart));
    }

    private void Set(bool value, bool current, Action<AppSettings> change, [CallerMemberName] string? name = null)
    {
        if (value == current) return;

        // The value changes at once; TrySaveAsync reports its own failures.
        _ = TrySaveAsync(change, CancellationToken.None);
        OnPropertyChanged(name);
    }

    private async Task<bool> TrySaveAsync(Action<AppSettings> change, CancellationToken cancellationToken)
    {
        try
        {
            await _settings.UpdateAsync(change, cancellationToken);
            ErrorMessage = "";
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Couldn't save settings");
            ErrorMessage = Strings.Get("SettingsNotSaved");
            return false;
        }
    }

    private void SetField(ref string field, string value, [CallerMemberName] string? name = null)
    {
        if (SetProperty(ref field, value, name)) IsSaved = false;
    }
}
