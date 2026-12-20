# Master data service: fixed lists from the package, dynamic data loaded by the application

Status: IMPLEMENTED in the Framework (steps 1-7, 2026-12-20). Step 8, the application migration, is listed at the end and happens in `I-Synergy`.

## Decisions (owner, 2026-12-19)

1. The application's `IMasterDataService` is **replaced** by the framework's. The framework service combines the fixed lists
   (countries, currencies, continents, cultures, from this package) with dynamic collections that the application loads.
2. **No tenant isolation.** All data is available to everyone, so the service is a singleton. No tenant concept in the library.
3. Refresh strategy is left to the implementer: **explicit refresh, plus an optional expiry** (decided below).
4. **The fixed ISO lists cannot be overridden, added to or hidden.** A country, currency, continent or culture is what the
   package says it is. (This removes the layer-and-override model of the first draft.)
5. **No EF Core provider in this repository.** Applications write their own provider.
6. The removed `Core.Models.Country`, `Culture` and `Currency` **stay removed**.

## Goal

One `IMasterDataService` for every application: `Countries`, `Currencies`, `Continents`, `Cultures` (fixed, already there)
and typed dynamic collections (VAT codes, units, titles, salutations, ...) that an application loads from its own store.
This replaces the application's `LoadMasterItemsAsync` / `ClearMasterItems` / `MasterItems` / `Get...ById` members.

## What already exists (reused, not duplicated)

- `IMasterDataService`, `MasterDataService.Default`, the four lookup services, `SearchIndex<T>` and `SearchText`.
- `AddMasterData()` with `TryAdd`.
- The application's `IMasterDataService` (`I-Synergy/src/ISynergy.ViewModels/Abstractions/Services/IMasterDataService.cs`) is
  the thing being replaced: id-based getters for countries and currencies, `Guid`-based getters for VAT and units, `int`
  getters for titles and salutations, a database load and a clear.

## Design

### Dynamic collection

`IMasterDataCollection<TItem, TKey>`: an immutable, read-only keyed list.

- `All`, `TryGetByKey(TKey, out TItem)`, `IsValidKey(TKey)`, and `Search(text)` when the registration supplies searchable text.
- `IsLoaded`, `LoadedAt`, `IsExpired`.
- `LoadAsync(ct)` (first load and reload), `Clear()`.
- String keys compare case-insensitively; other key types use their default equality.

`IMasterDataProvider<TItem>`: `Task<IReadOnlyList<TItem>> LoadAsync(CancellationToken)`. Written by the application (EF Core,
HTTP, whatever it uses). The library never touches a database.

### Snapshot rules

- A load builds a new immutable snapshot (`FrozenDictionary` plus search index) and swaps it atomically. Readers never lock
  and never see a half-built list.
- Loads are single-flight: concurrent `LoadAsync` calls wait for one load.
- A **failed load keeps the previous snapshot** and rethrows to the caller. A first load that fails leaves the collection not loaded.
- Duplicate keys in the provider result are an error (`InvalidOperationException` naming the key), not a silent overwrite.
- Reading a collection that was never loaded throws `InvalidOperationException` ("call LoadAsync"). It fails loudly instead of
  returning an empty list that looks like "no VAT codes exist".

### Refresh (my call)

Explicit, with an optional expiry per collection:

- `IMasterDataService.LoadAsync(ct)` loads every registered collection (the equivalent of `LoadMasterItemsAsync`);
  `Clear()` clears them (the equivalent of `ClearMasterItems`); `GetCollection<TItem, TKey>()` returns one.
- A collection can be registered with an expiry `TimeSpan`. Reads never block and never reload: an expired snapshot is still
  served, `IsExpired` is true, and `EnsureLoadedAsync(ct)` (also on the service) reloads what is missing or expired. The
  application calls it where it already refreshes (startup, login, a periodic job it owns). **No timers inside the library.**
- Reason: dynamic master data changes rarely and by a user action in the application, which can call `LoadAsync`; hidden
  background refresh is the part that is hard to reason about and to test.

### Registration

```csharp
services.AddMasterData(builder =>
{
    builder.AddCollection<VatCode, Guid, VatCodeProvider>(vat => vat.Id, expiry: TimeSpan.FromHours(1));
});
```

`AddMasterData()` without arguments stays as it is. The provider is resolved from DI, so it can use the application's scoped
`DbContext` through a scope factory (documented, not solved by the library). The service remains a singleton.

### What does not change

The four fixed lookup services keep their API and tests. There is no layering, override, add or hide for them (decision 4).

## Application migration (separate session, in `I-Synergy`; not done here)

The Framework change is breaking for that repository (it uses the removed Core models). Mapping of the members:

| Application member | Becomes |
|:---|:---|
| `GetCountry(int)`, `GetCountryByCode`, `GetCountryIsoById`, `GetCountryPrefix` | `Countries.TryGetByIso2(code)`, `DialPrefix`; stored `CountryId` is converted to the ISO code by a data migration |
| `GetCurrency(int)`, `GetCurrencyCodeById` | `Currencies.TryGetByCode(code)`; stored `CurrencyId` converted to the code |
| `GetVATPercentageById(Guid)`, unit description and code by `Guid` | `GetCollection<VatCode, Guid>().TryGetByKey(id)` with an application provider |
| `GetTitle(int)`, `GetSalutation(int)` | dynamic collections, unless they are fixed (open question A) |
| `CheckIfSalesVATIsAvailable` / `Purchase` | application logic over the VAT collection |
| `LoadMasterItemsAsync`, `ClearMasterItems`, `MasterItems` | `LoadAsync`, `Clear`, `GetCollection` |

## Steps

- [ ] 1. Abstractions: `IMasterDataCollection<TItem, TKey>`, `IMasterDataProvider<TItem>`, builder interface; one type per file in `Abstractions/Services`
- [ ] 2. `MasterDataCollection<TItem, TKey>`: snapshot, single-flight load, failure handling, duplicate-key error, expiry, search
- [ ] 3. Extend `IMasterDataService` and `MasterDataService`: `GetCollection`, `LoadAsync`, `EnsureLoadedAsync`, `Clear`
- [ ] 4. `AddMasterData(Action<MasterDataBuilder>)`, `AddCollection<TItem, TKey, TProvider>`; `TryAdd` semantics kept
- [ ] 5. Tests to 100% line and branch coverage of the new code: first load, reload, failure with and without a previous snapshot, duplicate keys, concurrency, expiry with a fake `TimeProvider`, not-loaded read, case-insensitive string keys, unregistered collection
- [ ] 6. README, consumer skill (compiled example), CHANGELOG (additive)
- [ ] 7. Release build 0 warnings, AOT claim check, `check-consumer-skills.py`, vulnerable and deprecated checks, Core and MasterData tests
- [ ] 8. Report the application migration list above to the owner (the work itself happens in `I-Synergy`)

`TimeProvider` is used for expiry so tests need no sleeping. The library needs no new package reference.

## Risks

- **Not-loaded exception** surprises a view model that reads before startup loading. Mitigation: loud message, documented startup call.
- **Singleton plus scoped `DbContext`** in the provider: documented pattern with a scope factory; an example in the skill.
- **Stale data** until the next `LoadAsync` or `EnsureLoadedAsync`. Accepted by decision 3.
- **Data migration** of stored `CountryId`/`CurrencyId` in the application is the real cost of the replacement and is outside this repository.

## Open questions

- A. Are titles, salutations and units fixed lists (they could ship in this package like countries) or edited per installation? Fixed lists are cheaper and need no provider.
- B. Is `Guid` the only dynamic key type, or are `int` keys also in use? (The design supports both; it only affects the examples.)

## Council

Not convened. The change is additive in this repository; decisions 4 and 5 keep it small. The breaking part (removed Core
models) was decided by the owner and is recorded in the CHANGELOG.

## Appendix: application migration list (step 8, read from `I-Synergy/src` on 2026-12-20)

Nothing in `I-Synergy` was changed. The service to replace is `ISynergy.Abstractions.Services.IMasterDataService`; 12 files use
its members, and `ISynergy.Models.MasterData.MasterItem` holds the data.

**1. Compile break to fix first.** `MasterItem` and `IMasterDataService` use `ISynergy.Framework.Core.Models.Continent`,
`Country`, `Culture` and `Currency`. `Country`, `Culture` and `Currency` no longer exist in Core. Replace them with
`ISynergy.Framework.MasterData.Models`.

**2. What `MasterItem` holds, and where each list goes**

| `MasterItem` list | Becomes | Needs a decision |
|:---|:---|:---|
| `Continents`, `Countries`, `Cultures`, `Currencies` | the fixed lists of this package; drop them from `MasterItem` | none |
| `VATCodes`, `Units`, `AssemblyCosts`, `AdministrativeCosts`, `DeliveryCosts`, `PaymentConditions`, `WarrantyConditions`, `DeliveryConditions`, `Motives` | dynamic collections, one `AddCollection<TItem, TKey, TProvider>` each, keyed by their `Guid` | none; these are edited per installation |
| `Titles`, `MaritalStates`, `LegalForms`, `Industries` | either dynamic collections now, or fixed lists in this package later | **question A**: are they the same in every installation? If yes they can ship as code and need no provider |
| `FileTypes` | already hard-coded in `MasterItem`; keep as code, or move to a fixed list | trivial |
| `Employees` (`User`) | not master data: a user list. Take it out of this service | decide who owns it |

**3. Members of the old interface**

| Old member | New |
|:---|:---|
| `LoadMasterItemsAsync()` | `IMasterDataService.LoadAsync(ct)`, or `EnsureLoadedAsync(ct)` where it is called repeatedly |
| `ClearMasterItems()` | `Clear()` |
| `MasterItems` | `GetCollection<TItem, TKey>()` per list |
| `GetCountry(int)`, `GetCountryIsoById`, `GetCountryPrefix` | `Countries.TryGetByIso2(code)` and `DialPrefix`; callers hold the ISO code instead of `CountryId` |
| `GetCountryByCode(string)` | `Countries.TryGetByIso2(code)` |
| `GetCurrency(int)`, `GetCurrencyCodeById` | `Currencies.TryGetByCode(code)`; callers hold the currency code |
| `GetVATPercentageById(Guid)` | `GetCollection<VatCode, Guid>().TryGetByKey(id)` |
| `GetUnitDescriptionById`, `GetUnitCodeById` | `GetCollection<Unit, Guid>().TryGetByKey(id)` |
| `GetTitle(int)`, `GetSalutation(int)` | the `Titles` collection (or fixed list, question A); salutation needs the same decision |
| `CheckIfSalesVATIsAvailable`, `CheckIfPurchaseVATIsAvailable` | a small application helper over the VAT collection; not framework logic |

**4. Data migration (the real cost).** Stored `CountryId` and `CurrencyId` values (customer addresses, invoices, orders,
settings) point at the old seed numbers. Convert them to ISO codes with a one-off migration that maps old id to `ISO2Code`
and `Code` using the seed in `I-Synergy.Identity` (the same source the package was generated from), then drop the foreign
keys to the old `masterdata.*` tables and validate with `IsValidCountryCode` and `IsValidCurrencyCode` on the write path. The
old seed had wrong data (every country on the euro, the UK and US flagged as EU members, broken dial codes); rows that
were saved with a wrong currency or flag are not corrected by the conversion and need a separate decision.

**5. Wiring.** Register the nine or so dynamic providers in `AddMasterData(builder => ...)`. Providers are singletons: they
create a scope per load for the application's `DbContext`. Call `LoadAsync()` after sign-in where `LoadMasterItemsAsync()`
is called today, and `Clear()` on sign-out. The `ISynergy.Services.MasterData` endpoints that serve the old lists to clients
without the package can stay; they should read from the same service.

**6. Remove from the application** once nothing uses them: the application-side `Continent`, `Country`, `Culture` and
`Currency` seed tables and entities (`ISynergy.Entities.MasterData`), after the data migration.
