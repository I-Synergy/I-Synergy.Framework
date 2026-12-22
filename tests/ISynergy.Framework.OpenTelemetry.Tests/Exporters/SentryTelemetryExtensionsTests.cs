using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.OpenTelemetry.Models;
using ISynergy.Framework.OpenTelemetry.Sentry.Converters;
using ISynergy.Framework.OpenTelemetry.Sentry.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OpenTelemetry;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.OpenTelemetry.Exporters.Tests;

/// <summary>
/// Regression tests for <see cref="SentryTelemetryExtensions.AddSentryExporter(TelemetryBuilder, Action{SentryOptions}?)"/>.
/// </summary>
/// <remarks>
/// Registering the KeyValuePair converter on <see cref="JsonSerializerOptions.Default"/> threw
/// <see cref="InvalidOperationException"/> ("This JsonSerializerOptions instance is read-only or
/// has already been used in serialization or deserialization") on every host startup that had a
/// DSN configured, taking down both the application and the build-time OpenAPI document
/// generation that boots the host.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class SentryTelemetryExtensionsTests
{
    private static readonly JsonSerializerOptions CachedJsonOptions = new();

    private const string TestDsn = "https://test@sentry.io/1";

    private static TelemetryBuilder CreateBuilder(string? dsn)
    {
        var data = new Dictionary<string, string?>();

        if (dsn is not null)
            data["Telemetry:Dsn"] = dsn;

        var source = new MemoryConfigurationSource { InitialData = data };
        var configuration = new ConfigurationRoot([new MemoryConfigurationProvider(source)]);

        var services = new ServiceCollection();

        return new TelemetryBuilder(services.AddOpenTelemetry(), configuration, new Mock<IInfoService>().Object);
    }

    /// <summary>
    /// SentrySdk is a process-wide singleton, so it must not leak between tests.
    /// </summary>
    [TestCleanup]
    public void Cleanup() => SentrySdk.Close();

    [TestMethod]
    public void AddSentryExporter_WithConfiguredDsn_DoesNotThrow()
    {
        var builder = CreateBuilder(TestDsn);

        var result = builder.AddSentryExporter();

        Assert.AreSame(builder, result, "The builder should be returned for chaining.");
    }

    [TestMethod]
    public void AddSentryExporter_CalledTwice_DoesNotThrow()
    {
        // Tooling such as dotnet-getdocument builds the host more than once in a
        // single process, so registration must tolerate repeat calls.
        var builder = CreateBuilder(TestDsn);

        var first = builder.AddSentryExporter();
        var second = builder.AddSentryExporter();

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
    }

    [TestMethod]
    public void AddSentryExporter_WithoutDsn_ReturnsBuilderWithoutInitialising()
    {
        var builder = CreateBuilder(dsn: null);

        var result = builder.AddSentryExporter();

        Assert.AreSame(builder, result);
        Assert.IsFalse(SentrySdk.IsEnabled, "Sentry must stay disabled when no DSN is configured.");
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, true)]
    [DataRow(false, true, true)]
    public void AddSentryExporter_LoggedError_RunsBeforeSendAndTagsAttributesOnlyWhenAsked(
        bool includeAttributes, bool sendDefaultPii, bool expectTag)
    {
        var services = new ServiceCollection();
        var builder = new TelemetryBuilder(
            services.AddOpenTelemetry(), new ConfigurationBuilder().Build(), new Mock<IInfoService>().Object);
        var events = new List<SentryEvent>();

        builder.AddSentryExporter(
            options =>
            {
                options.Dsn = TestDsn;
                options.SendDefaultPii = sendDefaultPii;
                options.SetBeforeSend(e =>
                {
                    events.Add(e);
                    return null; // Drop the event, so nothing leaves the process.
                });
            },
            includeAttributes);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<ILoggerFactory>().CreateLogger("test").LogError("Order {OrderNumber} failed", "A-1");

        var sent = events.Single(e => e.Logger == "test");
        Assert.AreEqual(expectTag, sent.Tags.ContainsKey("OrderNumber"));
    }

    [TestMethod]
    public void AddSentryExporter_WithNullBuilder_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ((TelemetryBuilder)null!).AddSentryExporter());
    }

    /// <summary>
    /// Guards the reason the original implementation could never work, so the
    /// <c>JsonSerializerOptions.Default.Converters.Add(...)</c> approach is not reintroduced.
    /// </summary>
    [TestMethod]
    [RequiresUnreferencedCode("The test exercises the reflection-based System.Text.Json serializer and its default options.")]
    [RequiresDynamicCode("The test exercises the reflection-based System.Text.Json serializer and its default options.")]
    public void JsonSerializerOptionsDefault_IsReadOnly_AndRejectsConverterRegistration()
    {
        Assert.IsTrue(JsonSerializerOptions.Default.IsReadOnly);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => JsonSerializerOptions.Default.Converters.Add(new KeyValuePairJsonConverterFactory()));
    }

    /// <summary>
    /// The converter exists to stop Sentry's iOS device context (which contains
    /// <c>KeyValuePair&lt;string, bool&gt;</c>) from failing serialization, so verify it still does that.
    /// </summary>
    [TestMethod]
    [RequiresUnreferencedCode("The test exercises the reflection-based System.Text.Json serializer and its default options.")]
    [RequiresDynamicCode("The test exercises the reflection-based System.Text.Json serializer and its default options.")]
    public void KeyValuePairJsonConverterFactory_SerializesKeyValuePair()
    {
        var options = CachedJsonOptions;
        options.Converters.Add(new KeyValuePairJsonConverterFactory());

        var json = JsonSerializer.Serialize(new KeyValuePair<string, bool>("simulator", true), options);

        Assert.Contains("simulator", json, $"Key missing from payload: {json}");
        Assert.Contains("true", json, $"Value missing from payload: {json}");
    }

    [TestMethod]
    public void KeyValuePairJsonConverterFactory_CanConvert_OnlyKeyValuePairTypes()
    {
        var factory = new KeyValuePairJsonConverterFactory();

        Assert.IsTrue(factory.CanConvert(typeof(KeyValuePair<string, bool>)));
        Assert.IsTrue(factory.CanConvert(typeof(KeyValuePair<string, string>)));
        Assert.IsFalse(factory.CanConvert(typeof(string)));
        Assert.IsFalse(factory.CanConvert(typeof(Dictionary<string, bool>)));
    }
}
