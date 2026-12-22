---
name: isynergy-framework-core
description: "I-Synergy Framework: Use when a project uses the general-purpose ISynergy.Framework.Core, ISynergy.Framework.IO or ISynergy.Framework.Globalization packages, or the ISynergy.Framework.MasterData country, currency, continent and culture lists. Typical requests - Result and IResult responses, Argument checks, ObservableClass models, configuration binding without reflection (ConfigureFromSection, GetParsable), JSON defaults (DefaultJsonSerializers, Clone), enum descriptions (EnumTypeRegistry, GetDescription), paging (ToPage, CountPages), query string and URL helpers, GenerateSecret, network probes, file type detection (FileTypeAnalyzer), drive and file watchers, LocalizedStrings, LanguageService, ApplyCulture, date helpers, currency formatting. Key type names - Result, Result<T>, Argument, ObservableClass, DefaultJsonSerializers, FileTypeAnalyzer, LanguageService, LocalizedStrings, CultureInfoExtensions."
---

# Core, IO and Globalization

## Packages

- `ISynergy.Framework.Core`: shared types and extensions. It registers no services; its only registration helper is `ConfigureFromSection` on `IServiceCollection`.
- `ISynergy.Framework.IO`: file type detection, file system watchers, drive helpers. It registers nothing.
- `ISynergy.Framework.MasterData`: countries, currencies, continents and cultures as a fixed list in code, keyed by ISO code. No dependency on Core. `AddMasterData()` registers the lookup services; `MasterDataService.Default` is the static route.
- `ISynergy.Framework.Globalization`: `LanguageService`, `LocalizedStrings`, culture and date helpers, formatters. It registers nothing; the services are created directly, with `Default` singletons.

Each package targets net10.0 and net11.0; IO and Globalization reference Core. MasterData references nothing of ours.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`, for example `2026.11207.11459`). Check the installed package's CHANGELOG before relying on a detail below.

Breaking changes in the `Unreleased` section of CHANGELOG.md:

- Core: `ObservableValidatedClass` is removed (`ObservableClass` carries validation); `FileResult.File` and `GetStream()` are removed; the sync `NetworkUtility.GetInternetIPAddress` is removed; `PasswordRegEx` is renamed `CredentialStrengthRegEx`.
- Core no longer references Globalization. Projects that got it only through Core must reference it.
- Core: `NetworkUtility.GetInternetIPAddressAsync`, `IsInternetConnectionAvailable` and `IsUrlReachableAsync` throw `OperationCanceledException` when the caller cancels; `IsUrlReachableAsync` throws `ArgumentException` for an invalid method.
- Core: `ToDataTable` carries `RequiresUnreferencedCode`; `DefaultJsonSerializers.WithContext` no longer adds a string enum converter.
- Globalization: the `ToStartOf*`, `ToEndOf*` and `ToStartOfDay` helpers keep the `DateTimeKind` of the input; a UTC value stays UTC.
- Core: `ExceptionExtensions.SanitizeSensitiveData` also redacts input of any length and more credential formats. `StringOperations.ToCsv` doubles embedded quotes and prefixes formula-like items with an apostrophe.
- IO: `DetectType` and `GetMimeTypeByExtension` match an extension or alias exactly; a partial one no longer matches.

## Register

Namespaces used below: `ISynergy.Framework.Core` (`Abstractions`, `Attributes`, `Base`, `Extensions`, `Models.Results`, `Serializers`, `Utilities`, `Validation`), `ISynergy.Framework.Globalization` (`Extensions`, `Formatters`, `Services`), `ISynergy.Framework.IO` (`Analyzers`, `Models`), plus `Microsoft.Extensions.Configuration`, `Microsoft.Extensions.DependencyInjection` and `System.Text.Json`.

### Configuration without reflection

`ConfigureFromSection` registers `IOptions<T>` and fills it with a hand-written binder. Use it when the application is trimmed or published with Native AOT, where `Bind` silently leaves properties at their defaults.

<!-- example: core.configuration -->
```csharp
services.ConfigureFromSection<ExportOptions>(
    configuration.GetSection("Export"),
    (options, section) =>
    {
        options.Folder = section.GetString("Folder", options.Folder);
        options.MaxFiles = section.GetParsable("MaxFiles", options.MaxFiles);
    },
    watchChanges: true);
```

```json
{
  "Export": {
    "Folder": "exports",
    "MaxFiles": 20
  }
}
```

- Helpers: `GetString`, `GetNullableString`, `GetParsable<T>` (any `IParsable<T>`, invariant culture), `GetNullableParsable<T>`, `GetEnum<TEnum>` (name or number, case-insensitive), `GetStringArray` (indexed keys `Key:0`, `Key:1`).
- Pass the property's current value as the fallback. An absent key keeps it; an empty value for a non-string type also keeps it.
- A value that cannot be converted throws `InvalidOperationException` when the options are resolved, not at registration.
- `watchChanges: true` makes `IOptionsMonitor<T>` observe reloads. Arrays are replaced, not appended.

### Results

<!-- example: core.result -->
```csharp
Result.Success("Saved");
Result<Customer>.Success(customer);
Result.NotFound("Customer not found");
```

`Result` and `Result<T>` carry `Succeeded`, `Messages` and an optional `HttpStatusCode`, with `Fail`, `Success`, `NotFound` and similar factories. `Result<T>.Data` is `null` on failure.

### Argument checks

<!-- example: core.argument -->
```csharp
return Argument.IsNotNullOrWhitespace(name);
```

`Argument` checks (`IsNotNull`, `IsNotNullOrWhitespace`, `IsNotOutOfRange`, `Condition` and others) return the checked value; the parameter name comes from `CallerArgumentExpression`.

### Models and observable classes

`ObservableClass` is the base for view models and observable models. Its `GetValue<T>` and `SetValue<T>` raise `PropertyChanged` and track dirty state. Equality is by reference; a type with an `[Identity]` value compares by that value.

<!-- example: core.observable -->
```csharp
public string Name
{
    get => GetValue<string>();
    set => SetValue(value);
}
```

### Cloning and JSON

Use the overload with a source-generated context. The parameterless `Clone<T>()` is a reflection round trip and is marked `RequiresUnreferencedCode`/`RequiresDynamicCode`.

<!-- example: core.clone -->
```csharp
return customer.Clone(CoreJsonContext.Default);
```

<!-- example: core.json -->
```csharp
JsonTypeInfo<Customer> typeInfo = CoreJsonContext.Default.Customer;
string json = JsonSerializer.Serialize(customer, typeInfo);
return JsonSerializer.Deserialize(json, typeInfo);
```

- `DefaultJsonSerializers.CreateDefault()` and `CreateWeb()` use reflection and add a string enum converter. Use `WithContext(context, web)` for trimmed or AOT apps. Enums are then written as numbers unless the context opts in to string enums.
- The context must be `partial` and list each type in `[JsonSerializable(typeof(...))]`.
- The generic `JsonSerializer.Serialize<T>(value, options)` and `Deserialize<T>(json, options)` overloads are marked `RequiresUnreferencedCode` even with a context. Pass the `JsonTypeInfo<T>` that the context generates (`CoreJsonContext.Default.Customer`), as in the example, to stay trim- and AOT-safe.

### Enum descriptions

<!-- example: core.enum -->
```csharp
EnumTypeRegistry.Register<OrderStatus>();
return OrderStatus.Shipped.GetDescription();
```

`GetDescription()` and `GetLocalizedDescription()` read `ISynergy.Framework.Core.Attributes.DescriptionAttribute`. On a value typed as `Enum` (or boxed), the text comes only for enum types registered with `EnumTypeRegistry.Register<TEnum>()`; otherwise the member name is returned. Calls typed with the enum itself need no registration. Give persisted enums explicit values.

### Paging

<!-- example: core.paging -->
```csharp
int pages = customers.CountPages(pageSize);
return (customers.ToPage(customer => customer.Name, pageIndex, pageSize), pages);
```

`pageIndex` is zero-based. Pass an `orderBy` selector so that paging is stable. A page past the end is empty.

### Secrets and network

<!-- example: core.secret -->
```csharp
return SecretUtility.GenerateSecret();
```

`GenerateSecret()` returns 64 uppercase hex characters (256 bits) from `RandomNumberGenerator`. It is suitable for keys and API keys.

<!-- example: core.network -->
```csharp
return await NetworkUtility.IsInternetConnectionAvailable(cancellationToken);
```

- The probe pings `dns.google` and `one.one.one.one`; it returns `false` when ICMP is blocked, even if the network works.
- `GetInternetIPAddressAsync` returns `"127.0.0.1"` when every service fails. Treat that as "unknown".
- The three methods throw `OperationCanceledException` when the caller cancels. `IsUrlReachableAsync` returns `false` when the request fails or times out.

### URLs and query strings

<!-- example: core.uri -->
```csharp
return uri.AddQueryParameter("page", "2");
```

<!-- example: core.query -->
```csharp
Dictionary<string, string> parameters = query.ParseQueryString();
return parameters.TryGetValue("page", out var page) ? page : null;
```

- `AddQueryParameter` replaces every value of the key with the new one and keeps the other parameters, including their repeated values.
- `ParseQueryString` keys are case-insensitive, a later duplicate replaces an earlier one, and a value keeps any `=` after the first. `+` is not decoded to a space.
- `ExtractQueryParameter` returns the text after the first `=`, so base64 padding and `=` inside the value are kept. An empty value returns `null`.

### Redaction and CSV

- `ExceptionExtensions.SanitizeSensitiveData(text)` redacts connection string values, passwords, tokens and API keys (also as quoted or JSON values), bearer headers, storage account keys, shared access signatures and user names in file paths. It is pattern based: do not rely on it for secrets in other formats.
- `StringOperations.ToCsv(items)` quotes every item, doubles embedded quotes and prefixes an item that starts with `=`, `+`, `-`, `@`, a tab or a carriage return, and is not a number, with an apostrophe. `ToCsv(false, items)` keeps such items unchanged; use it only for output that no spreadsheet opens or for trusted items.

### Files

<!-- example: core.file-type -->
```csharp
FileTypeAnalyzer analyzer = new();
FileTypeInfo? type = analyzer.DetectType(content, "pdf");
return type is not null && analyzer.IsType(content, "pdf");
```

- `FileTypeAnalyzer` loads the embedded definitions. `CustomFileTypeAnalyzer` takes the JSON definitions as a `string` or `Stream`, or a file path with an `Encoding`. A custom definition with an empty signature never matches.
- `DetectType` reports readable content that matches no signature as `text/plain` only when the requested extension is a text type (such as `txt`, `csv`, `json`, `xml`, `html`, `md`, or a defined `text/*` type); otherwise it returns `null`. Set `AllowTextFallbackForAnyExtension = true` on the analyzer for the earlier behavior.
- `DetectType(byte[], extension)` checks the signature of matching types, then, for a text extension only, falls back to ASCII or UTF-8 text, and returns `null` when nothing matches. An empty array throws `ArgumentException`.
- `DetectType(Stream, ...)` accepts non-seekable streams. It reads the stream to its end and refuses more than 50 MB; a seekable stream is rewound before and after.
- `IsType` accepts an extension, an alias or a MIME type. `DetectType` and `GetMimeTypeByExtension` accept an extension or an alias; all three compare exactly, ignoring case.

- `DriveInformation.IsFreeSpaceAvailable(path, size)` compares the space available to the user. It returns `true` for any UNC path without measuring it.
- `Watcher` and `WatcherEx` wrap `FileSystemWatcher`; call `Start()` and `Dispose()`. `FileSystemWatcherEx.StartFolderMonitor()` starts the monitor thread, and calling it again while the monitor runs has no effect. `StopFolderMonitor()` or `Dispose()` stops it.

### Culture and localized strings

<!-- example: core.globalization -->
```csharp
CultureInfo.GetCultureInfo("nl-NL").ApplyCulture();
return LocalizedStrings.Default["PleaseWait"];
```

- `ApplyCulture` clones the culture, sets `DefaultThreadCurrentCulture` and `DefaultThreadCurrentUICulture`, sets `CurrentCulture` and `CurrentUICulture` on the calling thread, and refreshes `LocalizedStrings`. Call it on the UI thread for a runtime language change; other existing threads keep their culture. `ApplyCulture(messenger)` also sends a `LanguageChangedMessage` (carrying the new `CultureInfo`) after the strings are refreshed; view models subscribe to it to reload language-dependent data.
- `LanguageService.Default` is the process singleton. Its `GetString(key)` returns `"[key]"` for a missing key, never `null`. `AddResourceManager(type)` adds resources; the most recently added set is searched first.
- Creating a `LanguageService` sets `LanguageServiceProvider.Default`, the ambient provider that Core uses. Create it once, before services that read the provider are constructed.

### Master data: countries, currencies, continents, cultures

<!-- example: core.masterdata -->
```csharp
if (!countries.TryGetByIso2(countryCode, out var country))
{
    return false;
}

return country.CurrencyCode.Length == 3 && countries.IsValidPostalCode(country.Iso2, postalCode);
```

- Refer to a country, currency or culture by its ISO code (`NL`, `EUR`, `nl-NL`), never by a number from a database. Use `IsValidCountryCode`, `IsValidCurrencyCode` and `IsValidCultureCode` on write paths in place of a foreign key.
- Lookups ignore case, do not trim, and return `false` or an empty list for unknown input; they never throw. `IsValidPostalCode` uses the country's pattern with a match timeout and refuses control characters.
- Take `ICountryLookupService` (or `IMasterDataService`) from DI; `MasterDataService.Default` is the same data for code without DI. `AddMasterData()` keeps a registration that already exists, so an application can register its own service first.
- `Search(text)` on the country, currency and culture lookup services is for pickers: it ignores case and accents, ranks a code first, then a whole name, a prefix, a word start and a substring, and returns nothing for blank text. `AllOrderedByName()` sorts countries by name. Other filters are LINQ over `All`; code lookups are already hashed.
- The records carry no exchange rate, no time zone and no database id. Kosovo (`XK`) is not included, because it is not an ISO country. The database-shaped `Country`, `Culture` and `Currency` models of Core are removed; bind a view model to the records of this package.

### Master data: dynamic collections (VAT codes, units, titles)

Data that an application maintains itself is loaded through a provider and read through the same service as the fixed lists.

<!-- example: core.masterdata-provider -->
```csharp
public sealed record VatCode(Guid Id, string Name, int Percentage);

public sealed class VatCodeProvider(IVatCodeStore store) : IMasterDataProvider<VatCode>
{
    public Task<IReadOnlyList<VatCode>> LoadAsync(CancellationToken cancellationToken = default) =>
        store.GetAllAsync(cancellationToken);
}
```

<!-- example: core.masterdata-register -->
```csharp
services.AddMasterData(builder => builder
    .AddCollection<VatCode, Guid, VatCodeProvider>(vat => vat.Id, expiry: TimeSpan.FromHours(1), searchTexts: vat => [vat.Name]));
```

<!-- example: core.masterdata-read -->
```csharp
await masterData.EnsureLoadedAsync(cancellationToken);

return masterData.GetCollection<VatCode, Guid>().TryGetByKey(vatCodeId, out var vat) ? vat.Percentage : null;
```

- The service is a singleton and shared by everyone: there is no tenant isolation. A provider that needs a scoped dependency (an Entity Framework context) takes an `IServiceScopeFactory` and creates a scope for each load; the library never reads a store itself.
- Load before reading: `LoadAsync()` loads every collection, `EnsureLoadedAsync()` only what is missing or expired, `Clear()` discards them. Reading a collection that is not loaded throws `InvalidOperationException`, so "not loaded" never looks like "no items".
- Reads never block and never reload. An expired snapshot (`IsExpired`) is still served until the application calls `EnsureLoadedAsync` or `LoadAsync`; there are no timers in the library.
- A failed load keeps the previous snapshot and rethrows; a provider that returns a null item, a null key or two items with the same key fails the load. A `string` key ignores case. `Search` needs `searchTexts` at registration (`IsSearchable`).
- The fixed ISO lists cannot be overridden, extended or hidden. A second `AddCollection` for the same item and key type keeps the first.

### Dates and formatting

<!-- example: core.dates -->
```csharp
DateTime start = DateTime.Today.ToStartOfMonth();
return (start, start.ToEndOfMonth());
```

<!-- example: core.currency -->
```csharp
return new CurrencyFormatter(CultureInfo.GetCultureInfo("nl-NL")).FormatValue(amount);
```

- The `ToStartOf*`, `ToEndOf*` and `ToStartOfDay` helpers keep the `DateTimeKind` of the input. `ToJsonString` converts an Unspecified value as local time, so give such values a kind before converting.
- `Age()` uses `DateTime.Now`, so the result depends on the machine clock and time zone.
- `CurrencyFormatter`, `DecimalFormatter` and `IntegerFormatter` take a `CultureInfo`; `LocalizedStrings` raises `Changed` on `Refresh()`.

## Behavior that surprises

- `Result` reports failure through `Succeeded` and `Messages`, not an exception.
- The reflection JSON factories can miss members in a trimmed or AOT app; use `WithContext`.
- `NumericRange.Intersection` of two disjoint ranges returns a range whose `Min` is greater than its `Max`; check the result before using it.
- `DelayTimer.StartAsync` stops its loop when the step throws; the exception is only traced.

Not exhaustive: see the installed package's XML documentation for collections, weak events, timers, messenger and busy services.
