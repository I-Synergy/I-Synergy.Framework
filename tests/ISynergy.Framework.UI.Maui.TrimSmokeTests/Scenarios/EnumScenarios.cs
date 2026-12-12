using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.UI.Converters;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Markup;
using System.Collections;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios for the enum converters, the <c>EnumCollection</c> markup extension and the enum description methods on
/// enums known only at run time.
/// </summary>
public static class EnumScenarios
{
    /// <summary>
    /// Returns the enum scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Enum: EnumUtility lists every value of a run-time enum", false, UtilityListsValuesAsync);
        yield return new SmokeScenario("Enum: EnumToStringConverter converts a value", false, ToStringConvertsAsync);
        yield return new SmokeScenario("Enum: EnumToArrayConverter lists every value with its key", false, ToArrayListsValuesAsync);
        yield return new SmokeScenario("Enum: EnumCollection markup provides every value", false, CollectionProvidesValuesAsync);
        yield return new SmokeScenario("Enum: GetDescription on a typed value returns the attribute text without registration", false, TypedDescriptionAsync);
        yield return new SmokeScenario("Enum: an unregistered enum through an Enum-typed caller returns the member name", false, UnregisteredMemberNameAsync);
        yield return new SmokeScenario("Enum: a registered boxed-only enum returns the attribute text", false, RegisteredBoxedOnlyAsync);
        yield return new SmokeScenario("Enum: a registered enum through an Enum-typed caller returns the attribute text", false, RegisteredEnumTypedDescriptionAsync);
        yield return new SmokeScenario("Enum: a registered enum through an Enum-typed caller matches the typed localized call", false, RegisteredEnumTypedLocalizedDescriptionAsync);
    }

    private static Task<string> UnregisteredMemberNameAsync()
    {
        // SmokeUndeclaredStatus is never registered: the Enum-typed overloads return the member name, the typed overload keeps its attribute.
        Enum value = SmokeUndeclaredStatus.Ready;
        var text = value.GetDescription();
        SmokeAssert.Equal("Ready", text, "unregistered Enum-typed GetDescription");
        SmokeAssert.Equal("Ready", value.GetLocalizedDescription(), "unregistered Enum-typed GetLocalizedDescription");
        SmokeAssert.True(!value.TryGetDescription(out _), "unregistered TryGetDescription");
        SmokeAssert.Equal("Declared text", SmokeUndeclaredStatus.Ready.GetDescription(), "unregistered typed GetDescription");
        return Task.FromResult(text);
    }

    private static Task<string> RegisteredBoxedOnlyAsync()
    {
        // Boxed as object and reached only as an Enum: no typed call names this enum, so it must be registered.
        EnumTypeRegistry.Register<SmokeBoxedOnlyStatus>();
        object boxed = SmokeBoxedOnlyStatus.Ready;
        var text = ((Enum)boxed).GetDescription();
        SmokeAssert.Equal("Boxed ready", text, "registered boxed-only GetDescription");
        SmokeAssert.True(((Enum)boxed).TryGetDescription(out _), "registered boxed-only TryGetDescription");
        return Task.FromResult(text);
    }

    private static Task<string> TypedDescriptionAsync()
    {
        var text = SmokeDescribedStatus.NotStarted.GetDescription();
        SmokeAssert.Equal("Not started", text, "typed GetDescription");
        return Task.FromResult(text);
    }

    private static Task<string> RegisteredEnumTypedDescriptionAsync()
    {
        EnumTypeRegistry.Register<SmokeDescribedStatus>();
        Enum value = SmokeDescribedStatus.NotStarted;
        var text = value.GetDescription();
        SmokeAssert.Equal("Not started", text, "registered Enum-typed GetDescription");
        return Task.FromResult(text);
    }

    private static Task<string> RegisteredEnumTypedLocalizedDescriptionAsync()
    {
        EnumTypeRegistry.Register<SmokeDescribedStatus>();
        Enum value = SmokeDescribedStatus.Searching;
        var viaEnum = value.GetLocalizedDescription();
        var typed = SmokeDescribedStatus.Searching.GetLocalizedDescription();
        SmokeAssert.Equal(typed, viaEnum, "registered Enum-typed GetLocalizedDescription");
        SmokeAssert.True(viaEnum != nameof(SmokeDescribedStatus.Searching), "the localized attribute is read, not ToString()");
        return Task.FromResult(viaEnum);
    }

    private static Task<string> UtilityListsValuesAsync()
    {
        var names = string.Join(",", EnumUtility.GetValues(typeof(SmokeStatus)).Cast<object>().Select(value => value.ToString()));
        SmokeAssert.Equal("None,Active,Retired", names, "EnumUtility.GetValues names");
        return Task.FromResult(names);
    }

    private static Task<string> ToStringConvertsAsync()
    {
        var converted = new EnumToStringConverter().Convert(SmokeStatus.Active, typeof(string), string.Empty, CultureInfo.InvariantCulture);
        SmokeAssert.Equal("Active", converted?.ToString(), "EnumToStringConverter result");
        return Task.FromResult(converted?.ToString() ?? "null");
    }

    private static Task<string> ToArrayListsValuesAsync()
    {
        var items = (IEnumerable)new EnumToArrayConverter().Convert(SmokeStatus.Active, typeof(object), string.Empty, CultureInfo.InvariantCulture)!;
        var keys = string.Join(",", items.Cast<object>().Select(item => ((System.Collections.Generic.KeyValuePair<int, string>)item).Key));
        SmokeAssert.Equal("0,1,2", keys, "EnumToArrayConverter keys");
        return Task.FromResult(keys);
    }

    private static Task<string> CollectionProvidesValuesAsync()
    {
        var markup = new EnumCollectionExtension { EnumType = typeof(SmokeStatus) };
        var values = string.Join(",", markup.ProvideValue(null!).Select(value => value.ToString()));
        SmokeAssert.Equal("None,Active,Retired", values, "EnumCollection values");
        return Task.FromResult(values);
    }
}
