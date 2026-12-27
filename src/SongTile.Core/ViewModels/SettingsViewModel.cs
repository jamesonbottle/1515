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

    public string ApiKey { get => _apiKey; set => SetProperty(ref _apiKey, value); }
    public string AndroidPackage { get => _androidPackage; set => SetProperty(ref _androidPackage, value); }
    public string AndroidCert { get => _androidCert; set => SetProperty(ref _androidCert, value); }
    public string Language { get => _language; set => SetProperty(ref _language, value); }
    public string Country { get => _country; set => SetProperty(ref _country, value); }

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
        var settings = SettingsValidator.Normalize(
            new AppSettings(ApiKey, AndroidPackage, AndroidCert, Language, Country));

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
        return true;
    }

    private void Show(AppSettings settings) =>
        (ApiKey, AndroidPackage, AndroidCert, Language, Country) =
        (settings.ApiKey, settings.AndroidPackage, settings.AndroidCert, settings.Language, settings.Country);
}
