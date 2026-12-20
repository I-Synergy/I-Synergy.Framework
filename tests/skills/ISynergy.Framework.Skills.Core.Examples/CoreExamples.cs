using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Base;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Core.Serializers;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Globalization.Extensions;
using ISynergy.Framework.Globalization.Formatters;
using ISynergy.Framework.Globalization.Services;
using ISynergy.Framework.IO.Analyzers;
using ISynergy.Framework.IO.Models;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.Skills.Core.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-core/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class CoreExamples
{
    public static void RegisterExportOptions(IServiceCollection services, IConfiguration configuration)
    {
#region core.configuration
        services.ConfigureFromSection<ExportOptions>(
            configuration.GetSection("Export"),
            (options, section) =>
            {
                options.Folder = section.GetString("Folder", options.Folder);
                options.MaxFiles = section.GetParsable("MaxFiles", options.MaxFiles);
            },
            watchChanges: true);
#endregion
    }

    public static void Results(Customer customer)
    {
#region core.result
        Result.Success("Saved");
        Result<Customer>.Success(customer);
        Result.NotFound("Customer not found");
#endregion
    }

    public static string Validate(string name)
    {
#region core.argument
        return Argument.IsNotNullOrWhitespace(name);
#endregion
    }

    public static Customer Copy(Customer customer)
    {
#region core.clone
        return customer.Clone(CoreJsonContext.Default);
#endregion
    }

    public static Customer? RoundTrip(Customer customer)
    {
#region core.json
        JsonTypeInfo<Customer> typeInfo = CoreJsonContext.Default.Customer;
        string json = JsonSerializer.Serialize(customer, typeInfo);
        return JsonSerializer.Deserialize(json, typeInfo);
#endregion
    }

    public static (IEnumerable<Customer> Items, int Pages) PageOf(IEnumerable<Customer> customers, int pageIndex, int pageSize)
    {
#region core.paging
        int pages = customers.CountPages(pageSize);
        return (customers.ToPage(customer => customer.Name, pageIndex, pageSize), pages);
#endregion
    }

    public static string Label()
    {
#region core.enum
        EnumTypeRegistry.Register<OrderStatus>();
        return OrderStatus.Shipped.GetDescription();
#endregion
    }

    public static async Task<bool> CheckOnlineAsync(CancellationToken cancellationToken = default)
    {
#region core.network
        return await NetworkUtility.IsInternetConnectionAvailable(cancellationToken);
#endregion
    }

    public static string CreateApiKey()
    {
#region core.secret
        return SecretUtility.GenerateSecret();
#endregion
    }

    public static Uri NextPage(Uri uri)
    {
#region core.uri
        return uri.AddQueryParameter("page", "2");
#endregion
    }

    public static string? ReadParameter(string query)
    {
#region core.query
        Dictionary<string, string> parameters = query.ParseQueryString();
        return parameters.TryGetValue("page", out var page) ? page : null;
#endregion
    }

    public static bool IsPdf(byte[] content)
    {
#region core.file-type
        FileTypeAnalyzer analyzer = new();
        FileTypeInfo? type = analyzer.DetectType(content, "pdf");
        return type is not null && analyzer.IsType(content, "pdf");
#endregion
    }

    public static string Localize()
    {
#region core.globalization
        CultureInfo.GetCultureInfo("nl-NL").ApplyCulture();
        return LocalizedStrings.Default["PleaseWait"];
#endregion
    }

    public static (DateTime Start, DateTime End) CurrentMonth()
    {
#region core.dates
        DateTime start = DateTime.Today.ToStartOfMonth();
        return (start, start.ToEndOfMonth());
#endregion
    }

    public static string FormatPrice(decimal amount)
    {
#region core.currency
        return new CurrencyFormatter(CultureInfo.GetCultureInfo("nl-NL")).FormatValue(amount);
#endregion
    }

    public static void RegisterMasterData(IServiceCollection services)
    {
#region core.masterdata-register
        services.AddMasterData(builder => builder
            .AddCollection<VatCode, Guid, VatCodeProvider>(vat => vat.Id, expiry: TimeSpan.FromHours(1), searchTexts: vat => [vat.Name]));
#endregion
    }

    public static async Task<int?> VatPercentageAsync(IMasterDataService masterData, Guid vatCodeId, CancellationToken cancellationToken)
    {
#region core.masterdata-read
        await masterData.EnsureLoadedAsync(cancellationToken);

        return masterData.GetCollection<VatCode, Guid>().TryGetByKey(vatCodeId, out var vat) ? vat.Percentage : null;
#endregion
    }

    public static bool AcceptAddress(ICountryLookupService countries, string? countryCode, string? postalCode)
    {
#region core.masterdata
        if (!countries.TryGetByIso2(countryCode, out var country))
        {
            return false;
        }

        return country.CurrencyCode.Length == 3 && countries.IsValidPostalCode(country.Iso2, postalCode);
#endregion
    }
}

public interface IVatCodeStore
{
    Task<IReadOnlyList<VatCode>> GetAllAsync(CancellationToken cancellationToken);
}

#region core.masterdata-provider
public sealed record VatCode(Guid Id, string Name, int Percentage);

public sealed class VatCodeProvider(IVatCodeStore store) : IMasterDataProvider<VatCode>
{
    public Task<IReadOnlyList<VatCode>> LoadAsync(CancellationToken cancellationToken = default) =>
        store.GetAllAsync(cancellationToken);
}
#endregion

public sealed class ExportOptions
{
    public string Folder { get; set; } = "exports";

    public int MaxFiles { get; set; } = 10;
}

public sealed class Customer
{
    public Guid CustomerId { get; set; }

    public string Name { get; set; } = string.Empty;
}

[JsonSerializable(typeof(Customer))]
internal partial class CoreJsonContext : JsonSerializerContext
{
}

public enum OrderStatus
{
    // values are persisted, never renumber
    [Description("Waiting for payment")]
    Pending = 0,

    [Description("Sent to the carrier")]
    Shipped = 1,
}

public sealed class CustomerModel : ObservableClass
{
#region core.observable
    public string Name
    {
        get => GetValue<string>();
        set => SetValue(value);
    }
#endregion
}
