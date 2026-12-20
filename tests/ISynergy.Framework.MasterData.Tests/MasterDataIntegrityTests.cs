using System.Text.RegularExpressions;
using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Models;
using ISynergy.Framework.MasterData.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.MasterData;

/// <summary>
/// Audits the master data against facts that do not come from the data itself: the ISO 3166-1 alpha-2 list, the EU's
/// membership, and the shape every code, name and dial prefix must have.
/// </summary>
/// <remarks>
/// The data had been carried over unaudited and the audit of 2026-12-19 found, among other things, every
/// country on the euro, the United Kingdom and the United States flagged as EU members, Caribbean dial codes
/// evaluated as arithmetic (<c>1-268</c> stored as <c>-267</c>), Dutch names that were the name of an island of
/// the country (Büsingen for Switzerland, Comino for Malta), and a Swedish postcode pattern that demanded
/// a literal backslash. Each of those is a test here, so the next edit cannot bring one back.
/// </remarks>
[TestClass]
public sealed partial class MasterDataIntegrityTests
{
    private static readonly string[] ContinentCodes = ["EUR", "AME", "ASI", "AFR", "AUS", "ANT"];
    private static readonly string[] AntarcticTerritories = ["AQ", "BV", "HM", "TF", "GS"];
    private static readonly string[] CountriesWithoutCulture = ["AQ", "BV", "HM", "TF", "GS", "PN", "IO", "UM", "SJ", "CX", "CC", "NF", "NU", "TK", "BQ", "BL", "EH", "MF"];

    [GeneratedRegex("^[1-9][0-9]{0,5}$")]
    private static partial Regex DialPrefixPattern();

    [GeneratedRegex("-([A-Z]{2})$")]
    private static partial Regex CultureRegionPattern();

    /// <summary>The 249 officially assigned ISO 3166-1 alpha-2 codes. Independent of the data, on purpose.</summary>
    private static readonly string[] Iso3166Alpha2 =
        ("AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN BO BQ BR BS BT BV BW BY BZ " +
         "CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR " +
         "GA GB GD GE GF GG GH GI GL GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM JO JP " +
         "KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME MF MG MH MK ML MM MN MO MP MQ MR MS MT " +
         "MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW " +
         "SA SB SC SD SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO TR TT TV TW TZ " +
         "UA UG UM US UY UZ VA VC VE VG VI VN VU WF WS YE YT ZA ZM ZW").Split(' ');

    /// <summary>The 27 member states of the European Union.</summary>
    private static readonly string[] EuMemberStates =
        "AT BE BG HR CY CZ DK EE FI FR DE GR HU IE IT LV LT LU MT NL PL PT RO SK SI ES SE".Split(' ');

    /// <summary>Territories that are part of the Union without being a member state (outermost regions, Åland).</summary>
    private static readonly string[] EuTerritories = "AX GF GP MQ RE YT MF".Split(' ');

    private static IReadOnlyList<Country> Countries => MasterDataService.Default.Countries.All;

    private static Country Country(string iso2)
    {
        Assert.IsTrue(MasterDataService.Default.Countries.TryGetByIso2(iso2, out var country), $"{iso2} is not a country");
        return country;
    }

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex TwoLetters();

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex ThreeLetters();

    /// <summary>Every ISO 3166-1 country is present, and nothing else is: no dissolved state, no invented code.</summary>
    [TestMethod]
    public void Countries_AreExactlyTheIso3166Entries()
    {
        var present = Countries.Select(c => c.Iso2).OrderBy(c => c, StringComparer.Ordinal).ToArray();

        Assert.AreSequenceEqual(
            Iso3166Alpha2.OrderBy(c => c, StringComparer.Ordinal).ToArray(),
            present,
            "Missing: " + string.Join(",", Iso3166Alpha2.Except(present)) + "; not in ISO 3166-1: " + string.Join(",", present.Except(Iso3166Alpha2)));
        Assert.HasCount(249, Countries);
    }

    /// <summary>Kosovo is not an ISO country and is deliberately not included; see the README.</summary>
    [TestMethod]
    public void Kosovo_IsNotIncluded()
    {
        Assert.IsFalse(MasterDataService.Default.Countries.IsValidCountryCode("XK"));
    }

    /// <summary>Codes are unique and shaped as ISO defines them.</summary>
    [TestMethod]
    public void Countries_CarryUniqueWellFormedCodes()
    {
        foreach (var country in Countries)
        {
            Assert.IsTrue(TwoLetters().IsMatch(country.Iso2), $"alpha-2: '{country.Iso2}'");
            Assert.IsTrue(ThreeLetters().IsMatch(country.Iso3), $"alpha-3 of {country.Iso2}: '{country.Iso3}'");
            Assert.IsTrue(country.IsoNumeric is > 0 and < 1000, $"numeric code of {country.Iso2}: {country.IsoNumeric}");
        }

        foreach (var (name, values) in new (string, IEnumerable<object>)[]
        {
            ("Iso2", Countries.Select(c => (object)c.Iso2)),
            ("Iso3", Countries.Select(c => (object)c.Iso3)),
            ("IsoNumeric", Countries.Select(c => (object)c.IsoNumeric)),
            ("NameDutch", Countries.Select(c => (object)c.NameDutch)),
            ("NameEnglish", Countries.Select(c => (object)c.NameEnglish)),
        })
        {
            var duplicates = values.GroupBy(v => v).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            Assert.IsEmpty(duplicates, $"{name} has duplicates: {string.Join(", ", duplicates)}");
        }
    }

    /// <summary>Spot checks of codes that were wrong or are easy to get wrong.</summary>
    [TestMethod]
    [DataRow("SD", 729, "Sudan after South Sudan seceded; 736 was its code before 2011")]
    [DataRow("SS", 728, "South Sudan")]
    [DataRow("BJ", 204, "Benin")]
    [DataRow("MA", 504, "Morocco")]
    [DataRow("NL", 528, "Netherlands")]
    public void Countries_CarryTheKnownNumericCode(string iso2, int expected, string because)
    {
        Assert.AreEqual(expected, Country(iso2).IsoNumeric, because);
    }

    /// <summary>
    /// EU membership is the 27 member states and the territories that are part of the Union: not the United
    /// Kingdom (left 2020), not the United States, and not a state that joined and was left out.
    /// </summary>
    [TestMethod]
    public void IsEuMember_IsTheMemberStatesAndTheUnionsTerritories()
    {
        var flagged = Countries.Where(c => c.IsEuMember).Select(c => c.Iso2).OrderBy(c => c, StringComparer.Ordinal).ToArray();
        var expected = EuMemberStates.Concat(EuTerritories).OrderBy(c => c, StringComparer.Ordinal).ToArray();

        Assert.AreSequenceEqual(
            expected,
            flagged,
            "Wrongly flagged: " + string.Join(",", flagged.Except(expected)) + "; not flagged: " + string.Join(",", expected.Except(flagged)));
        Assert.IsFalse(Country("GB").IsEuMember);
        Assert.IsFalse(Country("US").IsEuMember);
    }

    /// <summary>The dial prefix is digits only. Caribbean codes were once stored as arithmetic (1-268 = -267).</summary>
    [TestMethod]
    public void DialPrefixes_AreDigitsOnly()
    {
        foreach (var country in Countries)
        {
            Assert.IsTrue(DialPrefixPattern().IsMatch(country.DialPrefix), $"dial prefix of {country.Iso2}: '{country.DialPrefix}'");
        }
    }

    /// <summary>The North American numbering plan: +1 and the area code, written as digits.</summary>
    [TestMethod]
    [DataRow("AG", "1268")]
    [DataRow("JM", "1876")]
    [DataRow("DO", "1809")]
    [DataRow("TT", "1868")]
    [DataRow("US", "1")]
    [DataRow("CA", "1")]
    [DataRow("NL", "31")]
    [DataRow("RU", "7")]
    public void DialPrefixes_AreTheKnownOnes(string iso2, string expected)
    {
        Assert.AreEqual(expected, Country(iso2).DialPrefix);
    }

    /// <summary>A name is a name: no truncation marks, no stray quote characters, no padding, nothing blank.</summary>
    [TestMethod]
    public void CountryText_IsCleanAndComplete()
    {
        foreach (var country in Countries)
        {
            foreach (var (field, value) in new[]
            {
                ("NameDutch", country.NameDutch), ("NameEnglish", country.NameEnglish), ("Capital", country.Capital),
                ("Nationality", country.Nationality),
            })
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"{field} of {country.Iso2} is blank");
                Assert.AreEqual(value.Trim(), value, $"{field} of {country.Iso2} is padded");
                Assert.IsFalse(value.Contains("..", StringComparison.Ordinal), $"{field} of {country.Iso2} is truncated: '{value}'");
                Assert.IsFalse(value.Contains('`'), $"{field} of {country.Iso2} carries a backtick: '{value}'");
                Assert.IsFalse(value.Contains('�'), $"{field} of {country.Iso2} carries a replacement character");
            }
        }
    }

    /// <summary>
    /// Names that were wrong (an island or region of the country, a former name, a typo) are the name of the
    /// country now.
    /// </summary>
    [TestMethod]
    [DataRow("CH", "Zwitserland", "Switzerland")]
    [DataRow("MT", "Malta", "Malta")]
    [DataRow("NO", "Noorwegen", "Norway")]
    [DataRow("AE", "Verenigde Arabische Emiraten", "United Arab Emirates")]
    [DataRow("MK", "Noord-Macedonië", "North Macedonia")]
    [DataRow("SZ", "Eswatini", "Eswatini")]
    [DataRow("GI", "Gibraltar", "Gibraltar")]
    [DataRow("CI", "Ivoorkust", "Côte d'Ivoire")]
    [DataRow("GB", "Verenigd Koninkrijk", "United Kingdom")]
    [DataRow("CN", "China (Volksrepubliek)", "China")]
    public void CountryNames_AreTheCountrysOwn(string iso2, string dutch, string english)
    {
        var country = Country(iso2);

        Assert.AreEqual(dutch, country.NameDutch);
        Assert.AreEqual(english, country.NameEnglish);
    }

    /// <summary>The United Kingdom's domain is <c>.uk</c> and every other country's is its alpha-2 code.</summary>
    [TestMethod]
    public void TopLevelDomains_FollowTheAlpha2Code_ExceptTheUnitedKingdom()
    {
        foreach (var country in Countries)
        {
            var expected = country.Iso2 == "GB" ? ".uk" : "." + country.Iso2.ToLowerInvariant();
            Assert.AreEqual(expected, country.TopLevelDomain, $"top-level domain of {country.Iso2}");
        }
    }

    /// <summary>A country's currency is its own, not the euro for everyone.</summary>
    [TestMethod]
    [DataRow("NL", "EUR")]
    [DataRow("BG", "EUR")]
    [DataRow("HR", "EUR")]
    [DataRow("US", "USD")]
    [DataRow("GB", "GBP")]
    [DataRow("CH", "CHF")]
    [DataRow("JP", "JPY")]
    [DataRow("MD", "MDL")]
    [DataRow("MA", "MAD")]
    [DataRow("ZW", "ZWG")]
    [DataRow("CW", "XCG")]
    [DataRow("SE", "SEK")]
    [DataRow("SA", "SAR")]
    public void Countries_UseTheirOwnCurrency(string iso2, string currency)
    {
        Assert.AreEqual(currency, Country(iso2).CurrencyCode);
    }

    /// <summary>The countries are spread over many currencies, and the euro is among them.</summary>
    [TestMethod]
    public void Currencies_AreNotOneForEveryone()
    {
        var distinct = Countries.Select(c => c.CurrencyCode).Distinct().Count();

        Assert.IsGreaterThan(100, distinct, $"only {distinct} distinct currencies are in use");
        Assert.IsTrue(MasterDataService.Default.Currencies.IsValidCurrencyCode("EUR"));
    }

    /// <summary>Currency codes are unique ISO 4217 shaped codes with a name and a short symbol, and every one is used.</summary>
    [TestMethod]
    public void Currencies_AreWellFormedAndUsed()
    {
        var currencies = MasterDataService.Default.Currencies.All;

        foreach (var currency in currencies)
        {
            Assert.IsTrue(ThreeLetters().IsMatch(currency.Code), $"currency code '{currency.Code}'");
            Assert.IsFalse(string.IsNullOrWhiteSpace(currency.Name), $"name of {currency.Code}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(currency.Symbol) || currency.Symbol.Length > 3, $"symbol of {currency.Code}: '{currency.Symbol}'");
        }

        Assert.AreEqual(currencies.Count, currencies.Select(c => c.Code).Distinct().Count(), "currency codes are not unique");

        var used = Countries.Select(c => c.CurrencyCode).ToHashSet();
        var unused = currencies.Where(c => !used.Contains(c.Code)).Select(c => c.Code).ToArray();
        Assert.IsEmpty(unused, "currencies no country uses: " + string.Join(",", unused));
    }

    /// <summary>Continents: the six that exist, Antarctica for the territories around the pole, every country on one.</summary>
    [TestMethod]
    public void Continents_AreSixAndEveryCountryHasOne()
    {
        var codes = MasterDataService.Default.Continents.All.Select(c => c.Code).ToArray();

        Assert.AreSequenceEqual(ContinentCodes.Order(StringComparer.Ordinal).ToArray(), codes.Order(StringComparer.Ordinal).ToArray());
        Assert.IsTrue(Countries.All(c => codes.Contains(c.ContinentCode)), "a country names a continent that does not exist");
        foreach (var iso2 in AntarcticTerritories)
        {
            Assert.AreEqual("ANT", Country(iso2).ContinentCode, $"{iso2} is on the Antarctic continent");
        }

        Assert.AreEqual("EUR", Country("NL").ContinentCode);
        Assert.AreEqual("ASI", Country("JP").ContinentCode);
    }

    /// <summary>Every postcode pattern accepts the shapes its country writes and refuses the ones it does not.</summary>
    [TestMethod]
    [DataRow("NL", "1234 AB", true)]
    [DataRow("NL", "1234AB", true)]
    [DataRow("NL", "0123 AB", false)]
    [DataRow("SE", "123 45", true)]
    [DataRow("SE", "12345", true)]
    [DataRow("SE", "123\\45", false)]
    [DataRow("CA", "K1A 0B1", true)]
    [DataRow("CA", "K1A0B1", true)]
    [DataRow("CA", "K1A 0B", false)]
    [DataRow("US", "90210", true)]
    [DataRow("US", "90210-1234", true)]
    [DataRow("US", "9021", false)]
    [DataRow("GB", "SW1A 1AA", true)]
    [DataRow("DE", "10115", true)]
    [DataRow("PT", "1000-001", true)]
    [DataRow("IE", "D02 X285", true)]
    [DataRow("IE", "123 4567", false)]
    [DataRow("JP", "100-0001", true)]
    [DataRow("JP", "1000001", true)]
    [DataRow("BR", "01310-100", true)]
    [DataRow("BR", "0131-100", false)]
    [DataRow("PL", "00-001", true)]
    [DataRow("PL", "00001", false)]
    [DataRow("IN", "110001", true)]
    [DataRow("IN", "110 001", true)]
    [DataRow("IN", "010001", false)]
    [DataRow("RU", "101000", true)]
    [DataRow("CN", "100000", true)]
    [DataRow("AU", "2000", true)]
    [DataRow("FI", "00100", true)]
    [DataRow("NO", "0150", true)]
    [DataRow("CZ", "110 00", true)]
    [DataRow("CZ", "11000", true)]
    [DataRow("SK", "811 01", true)]
    [DataRow("TR", "34000", true)]
    [DataRow("MX", "06000", true)]
    [DataRow("AR", "C1425ABC", true)]
    [DataRow("AR", "1425", true)]
    [DataRow("KR", "03187", true)]
    [DataRow("ZA", "0002", true)]
    [DataRow("ZA", "00022", false)]
    [DataRow("AT", "1010", true)]
    [DataRow("GG", "GY1 1AA", true)]
    [DataRow("IM", "IM1 1AA", true)]
    [DataRow("JE", "JE2 3AB", true)]
    [DataRow("GI", "GX11 1AA", true)]
    [DataRow("FK", "FIQQ 1ZZ", true)]
    [DataRow("SH", "STHL 1ZZ", true)]
    [DataRow("MT", "VLT 1117", true)]
    [DataRow("LV", "LV-1050", true)]
    [DataRow("LT", "LT-01100", true)]
    [DataRow("LU", "L-1111", true)]
    [DataRow("PR", "00901", true)]
    [DataRow("GU", "96910", true)]
    [DataRow("PH", "1000", true)]
    [DataRow("TH", "10110", true)]
    [DataRow("ID", "10110", true)]
    [DataRow("VN", "100000", true)]
    [DataRow("SA", "11564", true)]
    [DataRow("EG", "11511", true)]
    [DataRow("UA", "01001", true)]
    public void PostalCodes_AcceptTheirCountrysShape(string iso2, string postcode, bool expected)
    {
        Assert.IsFalse(string.IsNullOrEmpty(Country(iso2).PostalCodePattern), $"{iso2} has no postcode pattern");
        Assert.AreEqual(expected, MasterDataService.Default.Countries.IsValidPostalCode(iso2, postcode), $"'{postcode}' against {iso2}'s pattern {Country(iso2).PostalCodePattern}");
        Assert.AreEqual(expected, Regex.IsMatch(postcode, Country(iso2).PostalCodePattern), $"'{postcode}' against the raw pattern of {iso2}");
    }

    /// <summary>Most countries carry a postcode pattern; the rest have no postal code system or none the data is sure of.</summary>
    [TestMethod]
    public void PostalCodePatterns_CoverMostCountries()
    {
        var withPattern = Countries.Count(c => c.PostalCodePattern.Length > 0);

        Assert.IsGreaterThanOrEqualTo(175, withPattern, $"only {withPattern} of {Countries.Count} countries carry a postcode pattern");
    }

    /// <summary>A pattern is anchored, so a postcode with trailing text is not accepted by its prefix.</summary>
    [TestMethod]
    public void PostalCodePatterns_AreAnchored()
    {
        foreach (var country in Countries.Where(c => c.PostalCodePattern.Length > 0))
        {
            Assert.IsTrue(country.PostalCodePattern.StartsWith('^') && country.PostalCodePattern.EndsWith('$'), $"{country.Iso2}: {country.PostalCodePattern}");
        }
    }

    /// <summary>Every pattern the data carries compiles.</summary>
    [TestMethod]
    public void PostalCodePatterns_AllCompile()
    {
        foreach (var country in Countries.Where(c => c.PostalCodePattern.Length > 0))
        {
            Assert.IsNotNull(new Regex(country.PostalCodePattern), country.Iso2);
        }
    }

    /// <summary>
    /// Every culture belongs to the country its code names and appears once; every country has at least one
    /// culture except the ones nobody lives in.
    /// </summary>
    [TestMethod]
    public void Cultures_BelongToTheCountryTheirCodeNames()
    {
        var cultures = MasterDataService.Default.Cultures.All;

        Assert.AreEqual(cultures.Count, cultures.Select(c => c.Code).Distinct().Count(), "culture codes are not unique");

        foreach (var culture in cultures)
        {
            Assert.IsTrue(MasterDataService.Default.Countries.IsValidCountryCode(culture.CountryIso2), $"{culture.Code} names country {culture.CountryIso2}, which does not exist");
            Assert.IsFalse(string.IsNullOrWhiteSpace(culture.TwoLetterLanguageCode), $"two-letter language of {culture.Code}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(culture.ThreeLetterLanguageCode), $"three-letter language of {culture.Code}");

            var region = CultureRegionPattern().Match(culture.Code);
            if (region.Success)
            {
                Assert.AreEqual(region.Groups[1].Value, culture.CountryIso2, $"{culture.Code} belongs to {culture.CountryIso2}");
            }
        }

        var withoutCulture = Countries
            .Where(c => MasterDataService.Default.Cultures.CulturesOf(c.Iso2).Count == 0)
            .Select(c => c.Iso2)
            .Except(CountriesWithoutCulture)
            .ToArray();
        Assert.IsEmpty(withoutCulture, "countries with no culture: " + string.Join(",", withoutCulture));
    }
}
