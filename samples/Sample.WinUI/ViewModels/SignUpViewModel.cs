using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Constants;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Models;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Enumerations;
using ISynergy.Framework.MasterData.Models;
using ISynergy.Framework.MasterData.Services;
using ISynergy.Framework.Core.Models.Accounts;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Windows;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.Mvvm.ViewModels;
using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.Logging;
using Sample.Models;
using System.ComponentModel;
using System.Text.RegularExpressions;

namespace Sample.ViewModels;

public partial class SignUpViewModel : ViewModel
{
    private readonly IDialogService _dialogService;
    private readonly INavigationService _navigationService;

    /// <summary>
    /// Gets or sets the Name property value.
    /// </summary>
    /// <value>The name of the registration.</value>
    public string Name
    {
        get { return GetValue<string>(); }
        set { SetValue(value); }
    }

    /// <summary>
    /// Gets or sets the Mail property value.
    /// </summary>
    /// <value>The registration mail.</value>
    public string Mail
    {
        get { return GetValue<string>().ToLowerInvariant(); }
        set { SetValue(value?.ToLowerInvariant()); }
    }

    /// <summary>
    /// Gets or sets the TimeZones property value.
    /// </summary>
    /// <value>The time zones.</value>
    public List<string> TimeZones
    {
        get { return GetValue<List<string>>(); }
        set { SetValue(value); }
    }

    /// <summary>
    /// Gets or sets the SelectedTimeZone property value.
    /// </summary>
    /// <value>The registration time zone.</value>
    public string SelectedTimeZone
    {
        get { return GetValue<string>(); }
        set { SetValue(value); }
    }

    /// <summary>
    /// Gets or sets the Password property value.
    /// </summary>
    /// <value>The registration password.</value>
    public string Password
    {
        get { return GetValue<string>(); }
        set { SetValue(value); }
    }

    /// <summary>
    /// Gets or sets the PasswordCheck property value.
    /// </summary>
    /// <value>The registration password check.</value>
    public string PasswordCheck
    {
        get { return GetValue<string>(); }
        set { SetValue(value); }
    }

    /// <summary>
    /// Gets or sets the Modules property value.
    /// </summary>
    public List<Module> Modules
    {
        get => GetValue<List<Module>>();
        set => SetValue(value);
    }

    /// <summary>
    /// Gets or sets the SelectedModules property value.
    /// </summary>
    /// <value>The registration modules.</value>
    public List<Module> SelectedModules
    {
        get { return GetValue<List<Module>>(); }
        set { SetValue(value); }
    }

    /// <summary>
    /// Gets or sets the Countries property value.
    /// </summary>
    public List<Country> Countries
    {
        get => GetValue<List<Country>>();
        set => SetValue(value);
    }

    /// <summary>
    /// Gets or sets the SelectedCountry property value.
    /// </summary>
    public Country SelectedCountry
    {
        get => GetValue<Country>();
        set => SetValue(value);
    }

    /// <summary>
    /// Gets or sets the ArePickersAvailable property value.
    /// </summary>
    public bool ArePickersAvailable
    {
        get => GetValue<bool>();
        set => SetValue(value);
    }

    public AsyncRelayCommand SignUpCommand { get; private set; }
    public AsyncRelayCommand ValidateMailCommand { get; private set; }
    public AsyncRelayCommand SignInCommand { get; private set; }
    public AsyncRelayCommand SelectModulesCommand { get; private set; }

    public SignUpViewModel(
        ICommonServices commonServices,
        IDialogService dialogService,
        INavigationService navigationService,
        ILogger<SignUpViewModel> logger)
        : base(commonServices, logger)
    {
        _dialogService = dialogService;
        _navigationService = navigationService;

        this.Validator = new Action<IObservableValidatedClass>(_ => ValidateRegistration());

        SignUpCommand = new AsyncRelayCommand(SignUpAsync);
        ValidateMailCommand = new AsyncRelayCommand(ValidateMailAsync);
        SignInCommand = new AsyncRelayCommand(SignInAsync);
        SelectModulesCommand = new AsyncRelayCommand(SelectModulesAsync);

        ArePickersAvailable = false;
    }

    /// <summary>
    /// Validates the registration form.
    /// </summary>
    private void ValidateRegistration()
    {
        ValidateAccountDetails();
        ValidatePasswords();
        ValidateSelections();
    }

    /// <summary>
    /// Validates the account name, mail address and time zone.
    /// </summary>
    private void ValidateAccountDetails()
    {
        if (string.IsNullOrEmpty(Name) || (Name.Length <= 3))
        {
            AddValidationError(nameof(Name), _commonServices.LanguageService.GetString("WarningLicenseNameSize"));
        }

        if (string.IsNullOrEmpty(Mail) || !NetworkUtility.IsValidEMail(Mail))
        {
            AddValidationError(nameof(Mail), _commonServices.LanguageService.GetString("WarningInvalidEmail"));
        }

        if (string.IsNullOrEmpty(SelectedTimeZone))
        {
            AddValidationError(nameof(SelectedTimeZone), _commonServices.LanguageService.GetString("WarningNoTimeZoneSelected"));
        }
    }

    /// <summary>
    /// Validates the password and its confirmation.
    /// </summary>
    private void ValidatePasswords()
    {
        if (string.IsNullOrEmpty(Password) || (Password.Length <= 6))
        {
            AddValidationError(nameof(Password), _commonServices.LanguageService.GetString("WarningPasswordSize"));
        }

        if (string.IsNullOrEmpty(Password) || !Regex.IsMatch(Password, GenericConstants.CredentialStrengthRegEx, RegexOptions.None, TimeSpan.FromMilliseconds(100)))
        {
            AddValidationError(nameof(Password), _commonServices.LanguageService.GetString("WarningPasswordSize"));
        }

        if (string.IsNullOrEmpty(PasswordCheck) || (PasswordCheck.Length <= 6))
        {
            AddValidationError(nameof(PasswordCheck), _commonServices.LanguageService.GetString("WarningPasswordSize"));
        }

        if (!string.IsNullOrEmpty(Password) && !string.IsNullOrEmpty(PasswordCheck) && !Password.Equals(PasswordCheck))
        {
            AddValidationError(nameof(Password), _commonServices.LanguageService.GetString("WarningPasswordMatch"));
            AddValidationError(nameof(PasswordCheck), _commonServices.LanguageService.GetString("WarningPasswordMatch"));
        }
    }

    /// <summary>
    /// Validates the module and country selections.
    /// </summary>
    private void ValidateSelections()
    {
        if (SelectedModules.Count < 1)
        {
            AddValidationError(nameof(SelectedModules), _commonServices.LanguageService.GetString("WarningNoModulesSelected"));
        }

        if (SelectedCountry is null)
            AddValidationError(nameof(SelectedCountry), _commonServices.LanguageService.GetString("WarningNoCountrySelected"));
    }

    private Task SelectModulesAsync()
    {
        return _dialogService.ShowDialogAsync<IMultipleSelectionWindow, ViewModelMultipleSelectionDialog<Module>, List<Module>>(
            SelectedModules,
            selectedItems => { SelectedModules = selectedItems.ToList(); return Task.CompletedTask; },
            initialization: vm => vm.SetItems(Modules));
    }

    private Task ValidateMailAsync()
    {
        if (!string.IsNullOrEmpty(Mail) && NetworkUtility.IsValidEMail(Mail))
        {
            ArePickersAvailable = true;

            var modules = new List<Module>();
            var countries = MasterDataService.Default.Countries.AllOrderedBy(DisplayLanguages.English);

            Modules = modules.OrderBy(o => o.ModuleId).ToList();

            SelectedModules =
            [
                Modules[0]
            ];

            Countries = [.. countries];
        }
        else
            ArePickersAvailable = false;

        return Task.CompletedTask;
    }

    private Task SignInAsync() =>
        _navigationService.NavigateModalAsync<SignInViewModel>();

    public override void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SelectedCountry))
        {
            if (SelectedCountry is not null)
            {
                TimeZones = SelectedCountry.Iso2.ToTimeZoneIds();

                if (TimeZones.Count == 1)
                {
                    SelectedTimeZone = TimeZones[0];
                }
            }
            else
            {
                TimeZones = new List<string>();
                SelectedTimeZone = string.Empty;
            }
        }
    }

    private async Task SignUpAsync()
    {
        if (Validate() &&
            !HasErrors &&
            PasswordCheck is not null && Password is not null &&
            PasswordCheck.Equals(Password) &&
            Regex.IsMatch(Password, GenericConstants.CredentialStrengthRegEx, RegexOptions.None, TimeSpan.FromMilliseconds(100)))
        {
            _ = new RegistrationData()
            {
                ApplicationId = 1,
                LicenseName = Name,
                Email = Mail,
                Password = Password,
                Modules = Modules,
                UsersAllowed = 1,
                CountryCode = SelectedCountry.Iso2,
                TimeZoneId = SelectedTimeZone
            };

            await _dialogService.ShowInformationAsync(_commonServices.LanguageService.GetString("WarningRegistrationConfirmEmail"));
            await SignInAsync();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SignInCommand?.Dispose();
            SignUpCommand?.Dispose();
            ValidateMailCommand?.Dispose();
            SelectModulesCommand?.Dispose();

            base.Dispose(disposing);
        }
    }
}

