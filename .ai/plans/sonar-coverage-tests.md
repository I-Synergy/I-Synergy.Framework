# Tests for the SonarCloud new-code coverage gate (PR 183)

Status: APPROVED by the user 2026-12-06 ("write as many tests as possible, at least for the logic that can be tested without windows"). Excluding UI code that cannot run without a window from the coverage gate is allowed only afterwards, after we see how far tests get.

## Problem
SonarCloud quality gate on PR 183: 66.1% coverage on new code (required 80%). 379 of 755 lines to cover are uncovered (snapshot of the PR at 6408ec8a6, taken from the public SonarCloud API; the WinUI test run had a failing test then, fixed in 8ccdf1776).

## Rules for the tests
- MSTest (and Moq/Reqnroll only where the project already uses them); naming `MethodName_Condition_ExpectedResult`; one test project per library under tests/ (see .claude/rules/testing.instructions.md and .ai/patterns/testing-patterns.md).
- Tests assert behaviour. No test that only executes code to raise coverage, no reflection tricks to reach private members, no assertion-free tests.
- Code that needs a live window or device (WinUI/MAUI controls, views) is not forced; list it for the exclusion decision.
- Bugs found while testing are reported, not hidden.

## Order (one agent at a time, no parallel builds)
1. Core, Mvvm, UI (base), AspNetCore, Blazor, Automations
2. MessageBus.*, Mail.*, KeyVault.*, EventSourcing.*, Monitoring, Documents, OpenTelemetry.Sentry, Storage.*
3. UI.WinUI logic that does not need a window (ErrorMessageList, SelectionItemList, SelectionCommand, converters, host builder, extensions)
4. UI.Maui and UI.WPF logic (MAUI Windows tests project)
5. Measure again (local opencover per file; Sonar after the push), then decide on the exclusion.

## Uncovered new lines per file (uncovered, to cover, path)
23	23	src/ISynergy.Framework.UI.WinUI/Views/SingleSelectionView.xaml.cs
23	23	src/ISynergy.Framework.UI.WinUI/Views/MultipleSelectionView.xaml.cs
19	19	src/ISynergy.Framework.UI.WinUI/Controls/ErrorPresenter/ErrorPresenter.xaml.cs
17	17	src/ISynergy.Framework.UI.WinUI/Controls/LoadingView.cs
17	17	src/ISynergy.Framework.UI.Blazor/Extensions/ServiceCollectionExtensions.cs
15	15	src/ISynergy.Framework.UI.WinUI/Controls/ErrorPresenter/ErrorMessageList.cs
14	35	src/ISynergy.Framework.OpenTelemetry.Sentry/Converters/KeyValuePairJsonConverter.cs
14	14	src/ISynergy.Framework.UI.WinUI/Views/SelectionItemList.cs
14	14	src/ISynergy.Framework.MessageBus.Azure/Extensions/ServiceCollectionExtensions.cs
13	13	src/ISynergy.Framework.UI.Maui/Services/BladeService.cs
12	14	src/ISynergy.Framework.MessageBus.RabbitMQ/Extensions/ServiceCollectionExtensions.cs
12	12	src/ISynergy.Framework.UI.WinUI/Views/SelectionCommand.cs
10	22	src/ISynergy.Framework.Core/Base/ObservableIdentity.cs
9	13	src/ISynergy.Framework.AspNetCore/Extensions/JsonSerializerExtensions.cs
9	9	src/ISynergy.Framework.UI.Maui/Controls/TemplatedParentSizedBorder.cs
8	127	src/ISynergy.Framework.UI.Maui/Services/PreferencesSettingsService.cs
7	7	src/ISynergy.Framework.UI.Maui/Services/NavigationService.cs
7	7	src/ISynergy.Framework.Mail.SendGrid/Extensions/ServiceCollectionExtensions.cs
7	7	src/ISynergy.Framework.KeyVault.OpenBao/Extensions/ServiceCollectionExtensions.cs
6	35	src/ISynergy.Framework.EventSourcing.EntityFramework/Extensions/ServiceCollectionExtensions.cs
6	6	src/ISynergy.Framework.Core/Extensions/BinaryReaderExtensions.cs
5	17	src/ISynergy.Framework.UI.Maui/Extensions/MauiAppBuilderExtensions.cs
5	8	src/ISynergy.Framework.UI.WinUI/Converters/EnumConverters.cs
4	48	src/ISynergy.Framework.UI/Services/Base/BaseBladeService.cs
4	21	src/ISynergy.Framework.UI/Services/Base/BaseNavigationService.cs
4	14	src/ISynergy.Framework.UI.WinUI/Extensions/WindowsAppBuilderExtensions.cs
4	7	src/ISynergy.Framework.UI.WinUI/Hosting/WindowsAppSdkHostBuilder.cs
4	4	src/ISynergy.Framework.UI.Maui/Markup/LocalizedStringsExtension.cs
4	4	src/ISynergy.Framework.UI.Maui/Controls/BusyIndicator.cs
3	12	src/ISynergy.Framework.AspNetCore/Extensions/ResultExtensions.cs
3	10	src/ISynergy.Framework.UI/Extensions/ReflectionExtensions.cs
3	8	src/ISynergy.Framework.Mvvm/ViewModels/ViewModelSummary{TModel}.cs
3	8	src/ISynergy.Framework.Mvvm/ViewModels/ViewModelBladeView{TModel}.cs
3	8	src/ISynergy.Framework.Core/Base/ObservableValidatedClass.cs
3	5	src/ISynergy.Framework.EventSourcing.Storage/Services/EventArchiver.cs
3	3	tests/ISynergy.Framework.AotCompatibility/Program.cs
3	3	src/ISynergy.Framework.UI.WinUI/Services/NavigationService.cs
3	3	src/ISynergy.Framework.UI.WinUI/Markup/EnumCollection.cs
3	3	src/ISynergy.Framework.UI.WinUI/Controls/Window.cs
3	3	src/ISynergy.Framework.UI.WinUI/Controls/Menu/BaseMenu.xaml.cs
3	3	src/ISynergy.Framework.UI.WinUI/Controls/ImageBrowser/ImageBrowser.xaml.cs
3	3	src/ISynergy.Framework.UI.WPF/Services/NavigationService.cs
3	3	src/ISynergy.Framework.Core/Extensions/EnumerableExtensions.cs
2	13	src/ISynergy.Framework.Core/Extensions/ObservableClassExtensions.cs
2	11	src/ISynergy.Framework.EventSourcing.EntityFramework/Services/EventStore.cs
2	7	src/ISynergy.Framework.UI.Maui/Services/DialogService.cs
2	4	src/ISynergy.Framework.MessageBus.RabbitMQ/Services/Queue/SubscriberServiceBus{TEntity,TOption}.cs
2	3	src/ISynergy.Framework.MessageBus.RabbitMQ/Services/Queue/PublisherServiceBus{TQueueMessage}.cs
2	2	src/ISynergy.Framework.UI.WinUI/Windows/NoteWindow.xaml.cs
2	2	src/ISynergy.Framework.UI.WinUI/Controls/Buttons/BaseDialogButtons.xaml.cs
2	2	src/ISynergy.Framework.UI.Maui/Extensions/PreferencesExtensions.cs
2	2	src/ISynergy.Framework.Monitoring.Client/Extensions/ServiceCollectionExtensions.cs
2	2	src/ISynergy.Framework.EventSourcing.Storage.S3/Services/S3EventArchiveStorage.cs
2	2	src/ISynergy.Framework.EventSourcing.Storage.Azure/Services/AzureBlobEventArchiveStorage.cs
2	2	src/ISynergy.Framework.Documents.Syncfusion/Extensions/ServiceCollectionExtensions.cs
1	13	src/ISynergy.Framework.Mvvm/ViewModels/ViewModelCollection{TModel}.cs
1	11	src/ISynergy.Framework.UI.WinUI/ViewModels/SplashScreenViewModel.cs
1	8	src/ISynergy.Framework.UI.Maui/Markup/LocalizedStringEntry.cs
1	7	src/ISynergy.Framework.Core/Utilities/EnumUtility.cs
1	3	src/ISynergy.Framework.MessageBus.Azure/Services/Queue/SubscriberServiceBus{TEntity,TOption}.cs
1	3	src/ISynergy.Framework.MessageBus.Azure/Services/Queue/PublisherServiceBus{TQueueMessage}.cs
1	1	src/ISynergy.Framework.UI/ViewModels/BladeHostViewModel.cs
1	1	src/ISynergy.Framework.UI.WinUI/ViewModels/Base/BaseShellViewModel.cs
1	1	src/ISynergy.Framework.UI.WinUI/Markup/EnumKeyValueCollection.cs
1	1	src/ISynergy.Framework.UI.WPF/Converters/EnumConverters.cs
1	1	src/ISynergy.Framework.UI.Maui/Controls/Window.cs
1	1	src/ISynergy.Framework.UI.Maui/Controls/TabbedView.cs
1	1	src/ISynergy.Framework.UI.Maui/Application/Application.cs
1	1	src/ISynergy.Framework.UI.Blazor/Application/Application.cs
1	1	src/ISynergy.Framework.EventSourcing.EntityFramework/Abstractions/IEventTypeResolver.cs
1	1	src/ISynergy.Framework.Core/Utilities/TypeActivator.cs
1	1	src/ISynergy.Framework.Automations/Extensions/ServiceCollectionExtensions.cs
