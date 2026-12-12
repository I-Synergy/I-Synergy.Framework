using ISynergy.Framework.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Tests.Extensions;

[TestClass]
public class ConfigurationBindingExtensionsTest
{
    private static readonly string[] DefaultScopes = ["default"];
    private static readonly string[] ConfiguredScopes = ["s1", "s2"];

    private enum Mode { None, Fast, Slow }

    [Flags]
    private enum Features { None = 0, A = 1, B = 2 }

    private sealed class Sample
    {
        public string Name { get; set; } = "default-name";
        public string? Optional { get; set; }
        public int Count { get; set; } = 7;
        public bool Enabled { get; set; }
        public double Ratio { get; set; } = 0.5;
        public float? Sample1 { get; set; }
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);
        public Mode Mode { get; set; } = Mode.Fast;
        public Features Features { get; set; }
        public string[] Scopes { get; set; } = ["default"];
    }

    private static IConfigurationSection Section(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>($"Sample:{v.Key}", v.Value)))
            .Build()
            .GetSection("Sample");

    private static void Bind(Sample o, IConfiguration s)
    {
        o.Name = s.GetString(nameof(Sample.Name), o.Name);
        o.Optional = s.GetNullableString(nameof(Sample.Optional), o.Optional);
        o.Count = s.GetParsable(nameof(Sample.Count), o.Count);
        o.Enabled = s.GetParsable(nameof(Sample.Enabled), o.Enabled);
        o.Ratio = s.GetParsable(nameof(Sample.Ratio), o.Ratio);
        o.Sample1 = s.GetNullableParsable(nameof(Sample.Sample1), o.Sample1);
        o.Timeout = s.GetParsable(nameof(Sample.Timeout), o.Timeout);
        o.Mode = s.GetEnum(nameof(Sample.Mode), o.Mode);
        o.Features = s.GetEnum(nameof(Sample.Features), o.Features);
        o.Scopes = s.GetStringArray(nameof(Sample.Scopes), o.Scopes);
    }

    private static Sample Resolve(IConfigurationSection section, bool watch = false)
    {
        var services = new ServiceCollection();
        services.ConfigureFromSection<Sample>(section, Bind, watch);
        return services.BuildServiceProvider().GetRequiredService<IOptions<Sample>>().Value;
    }

    [TestMethod]
    public void AbsentKeys_KeepDefaults()
    {
        var o = Resolve(Section());

        Assert.AreEqual("default-name", o.Name);
        Assert.IsNull(o.Optional);
        Assert.AreEqual(7, o.Count);
        Assert.AreEqual(0.5, o.Ratio);
        Assert.IsNull(o.Sample1);
        Assert.AreEqual(TimeSpan.FromSeconds(5), o.Timeout);
        Assert.AreEqual(Mode.Fast, o.Mode);
        Assert.AreSequenceEqual(DefaultScopes, o.Scopes);
    }

    [TestMethod]
    public void PresentKeys_AreConverted_WithInvariantCultureAndCaseInsensitiveKeys()
    {
        var o = Resolve(Section(
            ("name", "x"), ("OPTIONAL", "y"), ("Count", "42"), ("Enabled", "true"), ("Ratio", "1.25"),
            ("Sample1", "2.5"), ("Timeout", "00:01:30"), ("Mode", "slow"), ("Features", "A, B"),
            ("Scopes:0", "s1"), ("Scopes:1", "s2")));

        Assert.AreEqual("x", o.Name);
        Assert.AreEqual("y", o.Optional);
        Assert.AreEqual(42, o.Count);
        Assert.IsTrue(o.Enabled);
        Assert.AreEqual(1.25, o.Ratio);
        Assert.AreEqual(2.5f, o.Sample1);
        Assert.AreEqual(TimeSpan.FromSeconds(90), o.Timeout);
        Assert.AreEqual(Mode.Slow, o.Mode);
        Assert.AreEqual(Features.A | Features.B, o.Features);
        Assert.AreSequenceEqual(ConfiguredScopes, o.Scopes);
    }

    [TestMethod]
    public void EmptyValue_ForNonStringType_KeepsFallback_ButStringKeepsEmpty()
    {
        var o = Resolve(Section(("Count", ""), ("Name", "")));

        Assert.AreEqual(7, o.Count);
        Assert.AreEqual(string.Empty, o.Name);
    }

    [TestMethod]
    public void InvalidValue_ThrowsWithPathInMessage()
    {
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => Resolve(Section(("Count", "abc"))));

        Assert.Contains("Sample:Count", ex.Message);
    }

    [TestMethod]
    public void UnknownEnumName_Throws()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Resolve(Section(("Mode", "bogus"))));
    }

    [TestMethod]
    public void WatchChanges_RegistersChangeTokenSource_OnlyWhenRequested()
    {
        var without = new ServiceCollection().ConfigureFromSection<Sample>(Section(), Bind);
        var with = new ServiceCollection().ConfigureFromSection<Sample>(Section(), Bind, watchChanges: true);

        Assert.DoesNotContain(d => d.ServiceType == typeof(IOptionsChangeTokenSource<Sample>), without);
        Assert.Contains(d => d.ServiceType == typeof(IOptionsChangeTokenSource<Sample>), with);
    }
}
