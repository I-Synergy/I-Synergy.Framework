using ISynergy.Framework.MasterData.Extensions;
using Microsoft.Extensions.DependencyInjection;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Models;
using ISynergy.Framework.MasterData.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.MasterData;

/// <summary>Cross-references between the data sets, the lookup API against <c>All</c>, the validators and the registration.</summary>
[TestClass]
public sealed class MasterDataLookupTests
{
    /// <summary>Every reference (country to currency, country to continent, culture to country) names a code that exists.</summary>
    [TestMethod]
    public void References_PointToExistingCodes()
    {
        foreach (var country in MasterDataService.Default.Countries.All)
        {
            Assert.IsTrue(MasterDataService.Default.Currencies.TryGetByCode(country.CurrencyCode, out _), $"{country.Iso2} -> currency {country.CurrencyCode}");
            Assert.IsTrue(MasterDataService.Default.Continents.TryGetByCode(country.ContinentCode, out _), $"{country.Iso2} -> continent {country.ContinentCode}");
        }

        foreach (var culture in MasterDataService.Default.Cultures.All)
        {
            Assert.IsTrue(MasterDataService.Default.Countries.TryGetByIso2(culture.CountryIso2, out _), $"{culture.Code} -> country {culture.CountryIso2}");
        }
    }

    /// <summary>Every lookup finds exactly the record <c>All</c> holds, in any case.</summary>
    [TestMethod]
    public void Lookups_AreConsistentWithAll()
    {
        foreach (var country in MasterDataService.Default.Countries.All)
        {
            Assert.IsTrue(MasterDataService.Default.Countries.TryGetByIso2(country.Iso2.ToLowerInvariant(), out var byIso2));
            Assert.AreSame(country, byIso2);
            Assert.IsTrue(MasterDataService.Default.Countries.TryGetByIso3(country.Iso3.ToLowerInvariant(), out var byIso3));
            Assert.AreSame(country, byIso3);
            Assert.IsTrue(MasterDataService.Default.Countries.TryGetByNumeric(country.IsoNumeric, out var byNumeric));
            Assert.AreSame(country, byNumeric);
            CollectionAssert.Contains(MasterDataService.Default.Countries.ForCurrency(country.CurrencyCode.ToLowerInvariant()).ToArray(), country);
            CollectionAssert.Contains(MasterDataService.Default.Countries.ForContinent(country.ContinentCode.ToLowerInvariant()).ToArray(), country);
        }

        foreach (var currency in MasterDataService.Default.Currencies.All)
        {
            Assert.IsTrue(MasterDataService.Default.Currencies.TryGetByCode(currency.Code.ToLowerInvariant(), out var found));
            Assert.AreSame(currency, found);
            Assert.AreEqual(
                MasterDataService.Default.Countries.All.Count(c => c.CurrencyCode == currency.Code),
                MasterDataService.Default.Countries.ForCurrency(currency.Code).Count);
        }

        foreach (var continent in MasterDataService.Default.Continents.All)
        {
            Assert.AreEqual(
                MasterDataService.Default.Countries.All.Count(c => c.ContinentCode == continent.Code),
                MasterDataService.Default.Countries.ForContinent(continent.Code).Count);
        }

        foreach (var culture in MasterDataService.Default.Cultures.All)
        {
            Assert.IsTrue(MasterDataService.Default.Cultures.TryGetByCode(culture.Code.ToUpperInvariant(), out var found));
            Assert.AreSame(culture, found);
            CollectionAssert.Contains(MasterDataService.Default.Cultures.CulturesOf(culture.CountryIso2.ToLowerInvariant()).ToArray(), culture);
        }

        Assert.AreEqual(MasterDataService.Default.Cultures.All.Count, MasterDataService.Default.Countries.All.Sum(c => MasterDataService.Default.Cultures.CulturesOf(c.Iso2).Count));
    }

    /// <summary>The documented examples.</summary>
    [TestMethod]
    public void Lookups_FindTheNetherlands()
    {
        Assert.IsTrue(MasterDataService.Default.Countries.TryGetByIso2("nl", out var nl));
        Assert.AreEqual("NLD", nl.Iso3);
        Assert.AreEqual("EUR", nl.CurrencyCode);
        Assert.IsTrue(MasterDataService.Default.Countries.ForCurrency("EUR").Any(c => c.Iso2 == "NL"));
        Assert.IsTrue(MasterDataService.Default.Cultures.CulturesOf("NL").Any(c => c.Code == "nl-NL"));
        Assert.IsTrue(MasterDataService.Default.Countries.TryGetByNumeric(528, out var byNumeric));
        Assert.AreSame(nl, byNumeric);
    }

    /// <summary>A code that is not known gives <c>false</c> or an empty list, never an exception.</summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("XK")]
    [DataRow("ZZZ")]
    [DataRow(" NL")]
    public void Lookups_DoNotThrowForUnknownInput(string? code)
    {
        Assert.IsFalse(MasterDataService.Default.Countries.TryGetByIso2(code, out var country));
        Assert.IsNull(country);
        Assert.IsFalse(MasterDataService.Default.Countries.TryGetByIso3(code, out _));
        Assert.IsFalse(MasterDataService.Default.Currencies.TryGetByCode(code, out _));
        Assert.IsFalse(MasterDataService.Default.Continents.TryGetByCode(code, out _));
        Assert.IsFalse(MasterDataService.Default.Cultures.TryGetByCode(code, out _));
        Assert.AreEqual(0, MasterDataService.Default.Countries.ForCurrency(code).Count);
        Assert.AreEqual(0, MasterDataService.Default.Countries.ForContinent(code).Count);
        Assert.AreEqual(0, MasterDataService.Default.Cultures.CulturesOf(code).Count);
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidCountryCode(code));
        Assert.IsFalse(MasterDataService.Default.Currencies.IsValidCurrencyCode(code));
        Assert.IsFalse(MasterDataService.Default.Cultures.IsValidCultureCode(code));
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidPostalCode(code, "1234 AB"));
    }

    /// <summary>Unknown numeric codes are not found.</summary>
    [TestMethod]
    public void Lookups_UnknownNumericCode_IsNotFound()
    {
        Assert.IsFalse(MasterDataService.Default.Countries.TryGetByNumeric(0, out _));
        Assert.IsFalse(MasterDataService.Default.Countries.TryGetByNumeric(999, out _));
    }

    /// <summary>The validators accept known codes in any case.</summary>
    [TestMethod]
    public void Validators_AcceptKnownCodes()
    {
        Assert.IsTrue(MasterDataService.Default.Countries.IsValidCountryCode("NL"));
        Assert.IsTrue(MasterDataService.Default.Countries.IsValidCountryCode("nl"));
        Assert.IsTrue(MasterDataService.Default.Currencies.IsValidCurrencyCode("eur"));
        Assert.IsTrue(MasterDataService.Default.Cultures.IsValidCultureCode("nl-NL"));
        Assert.IsTrue(MasterDataService.Default.Cultures.IsValidCultureCode("NL-nl"));
        Assert.IsFalse(MasterDataService.Default.Cultures.IsValidCultureCode("nl"));
    }

    /// <summary>Postal code validation: unknown country, blank and over-long values are refused; a country without a pattern accepts a non-empty value.</summary>
    [TestMethod]
    public void PostalCodes_EdgeCases()
    {
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidPostalCode("ZZ", "1234 AB"));
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidPostalCode("NL", null));
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidPostalCode("NL", "  "));
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidPostalCode("NL", new string('1', 5000)));
        Assert.IsTrue(MasterDataService.Default.Countries.IsValidPostalCode("nl", "1234 AB"));
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidPostalCode("NL", "1234 AB\n"));

        var withoutPattern = MasterDataService.Default.Countries.All.First(c => c.PostalCodePattern.Length == 0);
        Assert.IsTrue(MasterDataService.Default.Countries.IsValidPostalCode(withoutPattern.Iso2, "anything"));
    }

    /// <summary>The data is immutable and the static access is one data set; concurrent first use is safe.</summary>
    [TestMethod]
    public void StaticAccess_IsOneThreadSafeDataSet()
    {
        var results = new System.Collections.Concurrent.ConcurrentBag<bool>();
        Parallel.For(0, 64, _ => results.Add(
            ReferenceEquals(MasterDataService.Default.Countries, MasterDataService.Default.Countries)
            && MasterDataService.Default.Countries.IsValidPostalCode("NL", "1234 AB")));

        Assert.IsTrue(results.All(r => r));
    }

    /// <summary>AddMasterData registers every interface over the same instances, and keeps a registration that exists.</summary>
    [TestMethod]
    public void AddMasterData_RegistersTheLookups()
    {
        var services = new ServiceCollection().AddMasterData();
        using var provider = services.BuildServiceProvider();

        var service = provider.GetRequiredService<IMasterDataService>();
        Assert.AreSame(MasterDataService.Default.Countries, service.Countries, "every service shares the fixed lists");
        Assert.AreSame(MasterDataService.Default.Countries, provider.GetRequiredService<ICountryLookupService>());
        Assert.AreSame(MasterDataService.Default.Currencies, provider.GetRequiredService<ICurrencyLookupService>());
        Assert.AreSame(MasterDataService.Default.Continents, provider.GetRequiredService<IContinentLookupService>());
        Assert.AreSame(MasterDataService.Default.Cultures, provider.GetRequiredService<ICultureLookupService>());

        var count = services.Count;
        services.AddMasterData();
        Assert.AreEqual(count, services.Count);
        Assert.ThrowsExactly<ArgumentNullException>(() => ServiceCollectionExtensions.AddMasterData(null!));
    }

    /// <summary>A value that makes a pattern backtrack until the match timeout is refused, not allowed to stall the caller.</summary>
    [TestMethod]
    public void PostalCodes_ThatExceedTheMatchTimeout_AreRefused()
    {
        var country = MasterDataService.Default.Countries.All.First(c => c.Iso2 == "NL") with { PostalCodePattern = "^(a+)+$" };
        var service = new CountryLookupService([country], TimeSpan.FromMilliseconds(1));

        Assert.IsFalse(service.IsValidPostalCode("NL", new string('a', 30) + "!"));
        Assert.IsTrue(service.IsValidPostalCode("NL", "aaa"));
    }
}
