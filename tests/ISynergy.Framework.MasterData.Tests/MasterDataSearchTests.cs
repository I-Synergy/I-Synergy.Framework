using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Enumerations;
using ISynergy.Framework.MasterData.Models;
using ISynergy.Framework.MasterData.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.MasterData;

/// <summary>Searching, ordering by language and the text folding behind them.</summary>
[TestClass]
public sealed class MasterDataSearchTests
{
    private static readonly IMasterDataService Service = MasterDataService.Default;

    private static string[] Iso2(IEnumerable<Country> countries) => [.. countries.Select(c => c.Iso2)];

    /// <summary>Case, diacritics and ligatures fold away; decomposed accents and null are handled.</summary>
    [TestMethod]
    [DataRow(null, "")]
    [DataRow("", "")]
    [DataRow("Curaçao", "curacao")]
    [DataRow("CÔTE D'IVOIRE", "cote d'ivoire")]
    [DataRow("Åland", "aland")]
    [DataRow("Straße", "strasse")]
    [DataRow("Œuvre Æsir", "oeuvre aesir")]
    [DataRow("Curaçao", "curacao")]
    [DataRow("São Tomé", "sao tome")]
    [DataRow("Ελλάδα", "ελλάδα")]
    [DataRow("Paʻanga ’s", "pa'anga 's")]
    public void Fold_RemovesCaseAndDiacritics(string? value, string expected)
    {
        Assert.AreEqual(expected, SearchText.Fold(value));
    }

    /// <summary>The fold table covers every letter that occurs in the data: no name keeps a non-ASCII letter.</summary>
    [TestMethod]
    public void Fold_LeavesNoAccentedLetterInAnyName()
    {
        var texts = Service.Countries.All.SelectMany(c => new[] { c.NameEnglish, c.NameDutch, c.Capital, c.Nationality })
            .Concat(Service.Currencies.All.Select(c => c.Name))
            .Concat(Service.Cultures.All.Select(c => c.Language));

        foreach (var text in texts)
        {
            var left = SearchText.Fold(text).Where(c => char.IsLetter(c) && c > 127).ToArray();
            Assert.AreEqual(0, left.Length, $"'{text}' keeps {string.Join(",", left)} after folding");
        }
    }

    /// <summary>A country is found by a code, in either alpha form or as a number with or without leading zeros.</summary>
    [TestMethod]
    [DataRow("nl", "NL")]
    [DataRow("NLD", "NL")]
    [DataRow("528", "NL")]
    [DataRow("004", "AF")]
    [DataRow("4", "AF")]
    [DataRow("  de  ", "DE")]
    public void Countries_Search_FindsByCode(string text, string expectedFirst)
    {
        Assert.AreEqual(expectedFirst, Service.Countries.Search(text)[0].Iso2);
    }

    /// <summary>A country is found by a part of its name in either language, without accents.</summary>
    [TestMethod]
    [DataRow("belg", "BE")]
    [DataRow("curacao", "CW")]
    [DataRow("nederl", "NL")]
    [DataRow("zwitser", "CH")]
    [DataRow("switzer", "CH")]
    [DataRow("côte", "CI")]
    [DataRow("brussel", "BE")]
    [DataRow("erlands", "NL")]
    public void Countries_Search_FindsByName(string text, string expected)
    {
        CollectionAssert.Contains(Iso2(Service.Countries.Search(text)), expected);
    }

    /// <summary>A whole name ranks above a prefix, a prefix above a later word, and a word above the middle of a word.</summary>
    [TestMethod]
    public void Countries_Search_RanksTheBestMatchFirst()
    {
        var result = Iso2(Service.Countries.Search("guinea"));

        Assert.AreEqual("GN", result[0], "the whole name");
        Assert.AreEqual("GW", result[1], "Guinea-Bissau starts with it");
        Assert.IsTrue(Array.IndexOf(result, "PG") > 1, "Papua New Guinea has it as a later word");
        Assert.IsTrue(Array.IndexOf(result, "GQ") > 1, "Equatorial Guinea has it as a later word");
    }

    /// <summary>Nothing, blank or unknown text finds nothing, and the placeholder capital is not searchable.</summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("qqqqqq")]
    public void Countries_Search_FindsNothingForBlankOrUnknownText(string? text)
    {
        Assert.AreEqual(0, Service.Countries.Search(text).Count);
    }

    /// <summary>A territory without a capital (stored as a dash) does not match a dash.</summary>
    [TestMethod]
    public void Countries_Search_IgnoresThePlaceholderCapital()
    {
        var withoutCapital = Service.Countries.All
            .Where(c => c.Capital == "-" && !c.NameEnglish.Contains('-') && !c.NameDutch.Contains('-'))
            .Select(c => c.Iso2)
            .ToArray();
        var found = Iso2(Service.Countries.Search("-"));

        Assert.IsTrue(withoutCapital.Length > 0, "the data has a territory without a capital");
        Assert.IsTrue(found.Length > 0);
        Assert.AreEqual(0, withoutCapital.Intersect(found).Count());
    }

    /// <summary>The picker order: by the name in the chosen language, ignoring accents.</summary>
    [TestMethod]
    [DataRow(DisplayLanguages.English)]
    [DataRow(DisplayLanguages.Dutch)]
    public void Countries_AllOrderedBy_IsSortedByTheFoldedName(DisplayLanguages language)
    {
        var ordered = Service.Countries.AllOrderedBy(language);

        Assert.AreEqual(Service.Countries.All.Count, ordered.Count);
        for (var i = 1; i < ordered.Count; i++)
        {
            Assert.IsTrue(
                string.CompareOrdinal(SearchText.Fold(ordered[i - 1].GetName(language)), SearchText.Fold(ordered[i].GetName(language))) <= 0,
                $"{ordered[i - 1].GetName(language)} before {ordered[i].GetName(language)}");
        }
    }

    /// <summary>The two orders differ, and an unknown language is refused.</summary>
    [TestMethod]
    public void Countries_AllOrderedBy_UsesTheLanguageAndRefusesUnknownOnes()
    {
        CollectionAssert.AreNotEqual(
            Iso2(Service.Countries.AllOrderedBy(DisplayLanguages.English)),
            Iso2(Service.Countries.AllOrderedBy(DisplayLanguages.Dutch)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Service.Countries.AllOrderedBy((DisplayLanguages)99));
    }

    /// <summary>GetName returns the name in the language and refuses an unknown one.</summary>
    [TestMethod]
    public void Country_GetName_ReturnsTheNameInTheLanguage()
    {
        Assert.IsTrue(Service.Countries.TryGetByIso2("DE", out var germany));
        Assert.AreEqual("Germany", germany.GetName(DisplayLanguages.English));
        Assert.AreEqual("Duitsland", germany.GetName(DisplayLanguages.Dutch));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => germany.GetName((DisplayLanguages)99));
    }

    /// <summary>Currencies are found by code, name or symbol.</summary>
    [TestMethod]
    public void Currencies_Search_FindsByCodeNameAndSymbol()
    {
        Assert.AreEqual("EUR", Service.Currencies.Search("eur")[0].Code);
        Assert.AreEqual("EUR", Service.Currencies.Search("euro")[0].Code);
        Assert.IsTrue(Service.Currencies.Search("dollar").Count > 5);
        Assert.IsTrue(Service.Currencies.Search("€").Any(c => c.Code == "EUR"));
        Assert.AreEqual(0, Service.Currencies.Search(" ").Count);
    }

    /// <summary>Cultures are found by language code, culture code or language name.</summary>
    [TestMethod]
    public void Cultures_Search_FindsByCodeAndLanguage()
    {
        var dutch = Service.Cultures.Search("nl");

        Assert.IsTrue(dutch.Count > 1);
        Assert.IsTrue(dutch.Take(dutch.Count(c => c.TwoLetterLanguageCode == "nl")).All(c => c.TwoLetterLanguageCode == "nl"), "language matches come first");
        Assert.AreEqual("nl-NL", Service.Cultures.Search("nl-nl")[0].Code);
        Assert.IsTrue(Service.Cultures.Search("dutch").Any(c => c.Code == "nl-NL"));
        Assert.IsTrue(Service.Cultures.Search("nld").Any(c => c.Code == "nl-NL"));
        Assert.AreEqual(0, Service.Cultures.Search(null).Count);
    }

    /// <summary>The ranking inside one item: the best occurrence and the best name count, whatever the order of the names.</summary>
    [TestMethod]
    public void SearchIndex_UsesTheBestOccurrenceAndTheBestName()
    {
        var items = new[] { "banana an", "an banana", "none" };
        var index = new SearchIndex<string>(items, i => [], i => [i], i => i);

        // "banana an": first occurrences are in the middle of a word, the last starts a word (rank improves).
        // "an banana": the first occurrence starts the name, later ones in the middle do not replace it.
        CollectionAssert.AreEqual(new[] { "an banana", "banana an" }, index.Search("an").ToArray());

        var names = new SearchIndex<string[]>(
            [["xan", "an"], ["an", "xan"], ["zzz", "qq"]], i => [], i => i, i => string.Concat(i));

        Assert.AreEqual(2, names.Search("an").Count);
        Assert.AreEqual(0, names.Search("   ").Count);
    }
}
