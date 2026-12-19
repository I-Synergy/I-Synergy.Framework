# I-Synergy Framework MasterData

Countries, currencies, continents and cultures as a fixed list in code. No application has to copy the list into its own
database any more: one owner, one release per correction, and every application takes a version update.

- 249 countries and territories (ISO 3166-1), 154 currencies (ISO 4217), 6 continents, 559 cultures.
- No dependency on `ISynergy.Framework.Core` or `ISynergy.Framework.Globalization`. The only package reference is
  `Microsoft.Extensions.DependencyInjection.Abstractions`, for `AddMasterData()`.
- Immutable `sealed record`s, built once on first use, thread-safe, no reflection and no JSON parsed at startup; Native AOT compatible.

## The rule: refer by ISO code, never by an internal number

A country is `NL`, a currency is `EUR`, a culture is `nl-NL`, a continent is `EUR`. The `CountryId`, `CurrencyId`,
`ContinentId` and `CultureId` numbers of the old tables only meant something inside one database and made copies
unmanageable, so they are not part of the data. Store the code. Where a foreign key used to guard a column, check the
code on the write path:

```csharp
if (!MasterDataService.Default.Countries.IsValidCountryCode(request.CountryCode)) { /* reject */ }
```

## Use

```csharp
using ISynergy.Framework.MasterData.Extensions;
using ISynergy.Framework.MasterData.Services;

// Static access, for code without dependency injection
var found = MasterDataService.Default.Countries.TryGetByIso2("nl", out var country);   // case-insensitive
var euroCountries = MasterDataService.Default.Countries.ForCurrency("EUR");
var belgianCultures = MasterDataService.Default.Cultures.CulturesOf("BE");
var ok = MasterDataService.Default.Countries.IsValidPostalCode("NL", "1234 AB");

// Dependency injection
services.AddMasterData();   // IMasterDataService, ICountryLookupService, ICurrencyLookupService, IContinentLookupService, ICultureLookupService
```

| Lookup | Members |
|:---|:---|
| `ICountryLookupService` | `All`, `TryGetByIso2`, `TryGetByIso3`, `TryGetByNumeric`, `ForCurrency`, `ForContinent`, `AllOrderedBy`, `Search`, `IsValidCountryCode`, `IsValidPostalCode` |
| `ICurrencyLookupService` | `All`, `TryGetByCode`, `Search`, `IsValidCurrencyCode` |
| `IContinentLookupService` | `All`, `TryGetByCode` |
| `ICultureLookupService` | `All`, `TryGetByCode`, `CulturesOf`, `Search`, `IsValidCultureCode` |

Lookups ignore the case of a code, do not trim, and give `false` or an empty list for unknown input. They never throw for
ordinary invalid input.

## Searching and ordering

There is no database, so there are no indexes to add: code lookups are `FrozenDictionary` lookups, and the lists are small
enough that LINQ over `All` is also fine for any other filter (`All.Where(c => c.IsEuMember)`).

`Search(text)` on the country, currency and culture services is for pickers and search boxes. It ignores case, accents
(`curacao` finds Curaçao) and surrounding white space, and matches codes (for countries also the numeric code, `528` or
`004`), names (countries in English and Dutch, plus the capital) and, for currencies, the symbol. The best match comes
first: a code, then a whole name, then a name that starts with the text, then a word that starts with it, then a name
that contains it; alphabetical within a rank. A blank text finds nothing; use `All` to show everything. The fold table
does not depend on ICU, so it works the same in an invariant-globalization app and under Native AOT.

`AllOrderedBy(DisplayLanguages.Dutch)` returns the countries sorted by their name in that language, accents ignored;
`Country.GetName(language)` gives the name to show.

`IsValidPostalCode(iso2, value)` matches the country's `PostalCodePattern` with a compiled regex that has a 100 ms match
timeout (the patterns are ours, the value comes from a user). It is `false` for an unknown country, a blank, over-long or
control-character value; a country without a pattern accepts any other non-empty value.

## Dynamic collections (VAT codes, units, titles, ...)

`IMasterDataService` also serves data that the application loads from its own store. The application writes a provider; the
library never reads a database.

```csharp
public sealed class VatCodeProvider(IVatCodeStore store) : IMasterDataProvider<VatCode>
{
    public Task<IReadOnlyList<VatCode>> LoadAsync(CancellationToken cancellationToken = default) =>
        store.GetAllAsync(cancellationToken);
}

services.AddMasterData(builder => builder
    .AddCollection<VatCode, Guid, VatCodeProvider>(vat => vat.Id, expiry: TimeSpan.FromHours(1), searchTexts: vat => [vat.Name]));

await masterData.EnsureLoadedAsync(cancellationToken);
var percentage = masterData.GetCollection<VatCode, Guid>().TryGetByKey(id, out var vat) ? vat.Percentage : null;
```

- **One shared service.** There is no tenant isolation: the service is a singleton and everyone sees the same data. A provider that needs a scoped dependency (an Entity Framework context) takes an `IServiceScopeFactory` and creates a scope for each load.
- **Load explicitly.** `LoadAsync()` loads every collection (the old `LoadMasterItemsAsync`), `EnsureLoadedAsync()` loads what is missing or expired, `Clear()` discards the snapshots (the old `ClearMasterItems`). Reading a collection that was never loaded throws `InvalidOperationException`, so "not loaded yet" cannot be mistaken for "there are no VAT codes".
- **Snapshots.** A load builds an immutable snapshot and swaps it in at once; readers never lock and never see a half-built list. Concurrent loads share one load. A failed load keeps the previous snapshot and rethrows. Two items with the same key, a null item or a null key fail the load. `string` keys ignore case.
- **Expiry is advice, not a timer.** With an expiry, `IsExpired` turns true after that time, but reads keep serving the snapshot; the application calls `EnsureLoadedAsync` where it already refreshes (startup, sign-in, a job it owns). The library starts no background work. `LoadedAt` and `IsLoaded` show the state.
- **Search** over a collection needs `searchTexts` at registration (`IsSearchable`), and follows the same rules as the fixed lists.
- Registering the same item and key type twice keeps the first registration; a service registered before `AddMasterData` is kept.

## What is not in here

Only lists that are the same for every application and change by release are built into the package. Master data that an application maintains itself (VAT codes, for example) is not, but the same service serves it: see below. The fixed lists cannot be overridden, extended or hidden by an application.

No exchange rates (a rate does not belong in a static list), no time zones, no currency formatting (that is
`ISynergy.Framework.Globalization`), no coordinates (`ISynergy.Framework.Geography`), no web API, and no database provider: the
application supplies its own.

## Correcting the data

The data files in `Data/` are generated; do not edit them by hand.

1. Correct the source, or the generator `tools/MasterData/generate_masterdata.py`.
2. Run it: `python tools/MasterData/generate_masterdata.py <path to ISynergy.Identity.Entities>`. The header of each file records the SHA-256 of the source it came from.
3. Run `dotnet test tests/ISynergy.Framework.MasterData.Tests`. The tests hold facts independent of the data (the 249 ISO codes, the EU member states, dial prefixes, currencies, postal code examples) and fail on a regression.
4. Add a `CHANGELOG.md` entry and release the package; applications take a version update.

## Open points

- **Kosovo (`XK`)** is not included: it is not an ISO 3166-1 country. Whether applications need a user-assigned code for it is undecided.
- **Cultures with a script in the code** (for example `bgc-Deva-IN`) are largely not included. `en-US-posix` and `ca-ES-valencia` are, as exceptions.
- **`Capital` of Tokelau (`TK`) is `-`**: Tokelau has no capital. `Nationality` is `-` where a territory has no inhabitants.
- **`Culture.TwoLetterLanguageCode`** holds the three-letter code for languages without a two-letter code, as in the source.
