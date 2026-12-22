using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Azure.Messaging.ServiceBus;
using ISynergy.Framework.MessageBus.Azure.Options.Queue;
using ISynergy.Framework.MessageBus.Azure.Services.Queue;
using ISynergy.Framework.MessageBus.Azure.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.MessageBus.Azure.Tests.Services;

/// <summary>
/// Settlement of received messages and the processor lifecycle, driven without a namespace.
/// </summary>
[TestClass]
public class SubscriberServiceBusHandlingTests
{
    // The .invalid top-level domain never resolves (RFC 2606); the processor is replaced by a mock, so nothing is sent.
    private const string UnreachableConnectionString =
        "Endpoint=sb://unreachable.invalid/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==";

    private static ScriptedServiceBusSubscriber CreateSubscriber() =>
        new(
            OptionsX.Create(new AzureSubscriberOptions { QueueName = "queue", ConnectionString = UnreachableConnectionString }),
            NullLogger<SubscriberServiceBus<TestMessage, AzureSubscriberOptions>>.Instance,
            TestJsonContext.Default.TestMessage);

    private static (ProcessMessageEventArgs Args, Mock<ServiceBusReceiver> Receiver) Delivery(byte[] body)
    {
        var receiver = new Mock<ServiceBusReceiver>();
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(BinaryData.FromBytes(body));
        var args = new ProcessMessageEventArgs(message, receiver.Object, CancellationToken.None);
        return (args, receiver);
    }

    private static int DeadLetterCount(Mock<ServiceBusReceiver> receiver) =>
        receiver.Invocations.Count(i => i.Method.Name == nameof(ServiceBusReceiver.DeadLetterMessageAsync));

    private static byte[] ValidBody() =>
        JsonSerializer.SerializeToUtf8Bytes(new TestMessage { Tag = "payload" }, TestJsonContext.Default.TestMessage);

    [TestMethod]
    public async Task MessageHandler_ValidMessageProcessed_CompletesIt()
    {
        var (args, receiver) = Delivery(ValidBody());

        await CreateSubscriber().HandleMessageAsync(args);

        receiver.Verify(r => r.CompleteMessageAsync(It.IsAny<ServiceBusReceivedMessage>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task MessageHandler_ProcessingReturnsFalse_DeadLettersIt()
    {
        var subscriber = CreateSubscriber();
        subscriber.Process = _ => Task.FromResult(false);
        var (args, receiver) = Delivery(ValidBody());

        await subscriber.HandleMessageAsync(args);

        Assert.AreEqual(1, DeadLetterCount(receiver));
    }

    [TestMethod]
    public async Task MessageHandler_ProcessingThrows_RethrowsSoTheProcessorAbandonsIt()
    {
        var subscriber = CreateSubscriber();
        subscriber.Process = _ => throw new InvalidOperationException("downstream unavailable");
        var (args, receiver) = Delivery(ValidBody());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => subscriber.HandleMessageAsync(args));

        receiver.Verify(r => r.CompleteMessageAsync(It.IsAny<ServiceBusReceivedMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.AreEqual(0, DeadLetterCount(receiver));
    }

    [TestMethod]
    public async Task MessageHandler_BodyIsNotJson_DeadLettersInsteadOfRedelivering()
    {
        var (args, receiver) = Delivery("not json"u8.ToArray());

        await CreateSubscriber().HandleMessageAsync(args);

        Assert.AreEqual(1, DeadLetterCount(receiver));
    }

    [TestMethod]
    public async Task MessageHandler_NullMessage_DeadLettersInsteadOfRedelivering()
    {
        var subscriber = CreateSubscriber();
        subscriber.Validate = _ => false;
        var (args, receiver) = Delivery(ValidBody());

        await subscriber.HandleMessageAsync(args);

        Assert.AreEqual(1, DeadLetterCount(receiver));
    }

    [TestMethod]
    public async Task ErrorHandler_ProcessorError_DoesNotCloseTheProcessor()
    {
        var processor = new Mock<ServiceBusProcessor>();
        var subscriber = CreateSubscriber();
        subscriber.ProcessorFactory = () => processor.Object;
        await subscriber.SubscribeToMessageBusAsync(CancellationToken.None);
        var error = new ProcessErrorEventArgs(
            new InvalidOperationException("handler failed"), ServiceBusErrorSource.Receive,
            "namespace.servicebus.windows.net", "queue", "identifier", CancellationToken.None);

        await subscriber.HandleErrorAsync(error);

        processor.Verify(p => p.CloseAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SubscribeToMessageBusAsync_AfterUnsubscribe_DoesNotCloseTheDisposedProcessor()
    {
        var first = new Mock<ServiceBusProcessor>();
        var second = new Mock<ServiceBusProcessor>();
        var processors = new Queue<ServiceBusProcessor>([first.Object, second.Object]);
        var subscriber = CreateSubscriber();
        subscriber.ProcessorFactory = processors.Dequeue;
        await subscriber.SubscribeToMessageBusAsync(CancellationToken.None);
        await subscriber.UnSubscribeFromMessageBusAsync(CancellationToken.None);
        var closesBeforeResubscribe = first.Invocations.Count(i => i.Method.Name == nameof(ServiceBusProcessor.CloseAsync));

        await subscriber.SubscribeToMessageBusAsync(CancellationToken.None);

        // The disposed processor is not closed again.
        Assert.AreEqual(closesBeforeResubscribe, first.Invocations.Count(i => i.Method.Name == nameof(ServiceBusProcessor.CloseAsync)));
    }

    [TestMethod]
    public async Task SubscribeToMessageBusAsync_CalledTwice_DisposesThePreviousProcessor()
    {
        var first = new Mock<ServiceBusProcessor>();
        var second = new Mock<ServiceBusProcessor>();
        var processors = new Queue<ServiceBusProcessor>([first.Object, second.Object]);
        var subscriber = CreateSubscriber();
        subscriber.ProcessorFactory = processors.Dequeue;

        await subscriber.SubscribeToMessageBusAsync(CancellationToken.None);
        await subscriber.SubscribeToMessageBusAsync(CancellationToken.None);

        // The processor's own DisposeAsync also closes it, so only "at least once" is asserted for the first one.
        first.Verify(p => p.CloseAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        second.Verify(p => p.CloseAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task MessageHandler_ValidationThrows_DeadLettersIt()
    {
        var subscriber = CreateSubscriber();
        subscriber.Validate = _ => throw new NullReferenceException();
        var (args, receiver) = Delivery(ValidBody());

        await subscriber.HandleMessageAsync(args);

        Assert.AreEqual(1, DeadLetterCount(receiver));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Test-only type info with a custom factory; the tests are not trimmed or AOT published.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test-only type info with a custom factory; the tests are not trimmed or AOT published.")]
    [TestMethod]
    public async Task MessageHandler_DeserializationThrowsNonJsonException_DeadLettersIt()
    {
        var typeInfo = JsonTypeInfo.CreateJsonTypeInfo<TestMessage>(new JsonSerializerOptions());
        typeInfo.CreateObject = () => throw new ArgumentNullException("content");
        var subscriber = new ScriptedServiceBusSubscriber(
            OptionsX.Create(new AzureSubscriberOptions { QueueName = "queue", ConnectionString = UnreachableConnectionString }),
            NullLogger<SubscriberServiceBus<TestMessage, AzureSubscriberOptions>>.Instance,
            typeInfo);
        var (args, receiver) = Delivery("{}"u8.ToArray());

        await subscriber.HandleMessageAsync(args);

        Assert.AreEqual(1, DeadLetterCount(receiver));
    }
}
