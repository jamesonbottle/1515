using System.Runtime.CompilerServices;
using SongTile.Core.Settings;

namespace SongTile.Core.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly ISettingsStore _store;
    private string _apiKey = "";
    private string _androidPackage = "";
    private string _androidCert = "";
    private string _language = "";
    private string _country = "";
    private bool _usePcAudio;
    private double _overlayOpacityPercent;
    private bool _isSaved;
    private string? _errorMessage;

    public SettingsViewModel(ISettingsStore store)
    {
        _store = store;
        try
        {
            Show(store.Load());
        }
        catch (SettingsException ex)
        {
            Show(new AppSettings());
            ErrorMessage = ex.Message;
        }
    }

    public string ApiKey { get => _apiKey; set => SetField(ref _apiKey, value); }
    public string AndroidPackage { get => _androidPackage; set => SetField(ref _androidPackage, value); }
    public string AndroidCert { get => _androidCert; set => SetField(ref _androidCert, value); }
    public string Language { get => _language; set => SetField(ref _language, value); }
    public string Country { get => _country; set => SetField(ref _country, value); }

    /// <summary>A preference: saved as soon as it changes.</summary>
    public bool UsePcAudio
    {
        get => _usePcAudio;
        set
        {
            if (SetProperty(ref _usePcAudio, value)) SavePreference(s => s with { UsePcAudio = value });
        }
    }

    /// <summary>A preference: saved as soon as it changes.</summary>
    public double OverlayOpacityPercent
    {
        get => _overlayOpacityPercent;
        set
        {
            if (SetProperty(ref _overlayOpacityPercent, value))
                SavePreference(s => s with { OverlayOpacity = value / 100 });
        }
    }

    /// <summary>True after <see cref="TrySave"/> succeeds, until a field is edited.</summary>
    public bool IsSaved
    {
        get => _isSaved;
        private set => SetProperty(ref _isSaved, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => ErrorMessage is not null;

    /// <summary>Saves if everything is valid; otherwise sets <see cref="ErrorMessage"/>.</summary>
    public bool TrySave()
    {
        IsSaved = false;
        var settings = SettingsValidator.Normalize(new AppSettings(
            ApiKey, AndroidPackage, AndroidCert, Language, Country, UsePcAudio, OverlayOpacityPercent / 100));

        var errors = SettingsValidator.Validate(settings);
        if (errors.Count > 0)
        {
            ErrorMessage = string.Join(Environment.NewLine, errors);
            return false;
        }

        try
        {
            _store.Save(settings);
        }
        catch (SettingsException ex)
        {
            ErrorMessage = ex.Message;
            return false;
        }

        ErrorMessage = null;
        IsSaved = true;
        return true;
    }

    private void SetField(ref string field, string value, [CallerMemberName] string? name = null)
    {
        if (SetProperty(ref field, value, name)) IsSaved = false;
    }

    private void SavePreference(Func<AppSettings, AppSettings> change)
    {
        try
        {
            _store.Save(change(_store.Load()));
        }
        catch (SettingsException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private void Show(AppSettings settings)
    {
        (ApiKey, AndroidPackage, AndroidCert, Language, Country) =
            (settings.ApiKey, settings.AndroidPackage, settings.AndroidCert, settings.Language, settings.Country);

        // Set the fields, not the properties: showing a preference must not save it.
        _usePcAudio = settings.UsePcAudio;
        _overlayOpacityPercent = Math.Round(settings.OverlayOpacity * 100);
    }
}
