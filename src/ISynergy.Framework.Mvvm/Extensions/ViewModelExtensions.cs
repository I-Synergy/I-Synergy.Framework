using System.Collections.Concurrent;
using ISynergy.Framework.Core.Constants;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.Commands;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Windows.Input;

namespace ISynergy.Framework.Mvvm.Extensions;

/// <summary>
/// Internal registry that maps view type names to their <see cref="Type"/> objects.
/// Populated at application startup via <see cref="ViewModelExtensions.RegisterViewTypes"/>.
/// </summary>
internal static class ViewTypeRegistry
{
    private static readonly ConcurrentDictionary<string, Type> _added = new(StringComparer.Ordinal);

    private static IReadOnlyDictionary<string, Type> _registry =
        new Dictionary<string, Type>(StringComparer.Ordinal);

    private static Func<string, Type?>? _fallback;

    internal static void Register(IReadOnlyDictionary<string, Type> registry)
        => _registry = registry;

    internal static void Add(Type viewType)
    {
        _added[viewType.Name] = viewType;

        if (viewType.FullName is { } fullName)
            _added[fullName] = viewType;
    }

    internal static void SetFallback(Func<string, Type?> fallback)
        => _fallback = fallback;

    internal static Type? TryGet(string name)
    {
        if (_registry.TryGetValue(name, out var type) || _added.TryGetValue(name, out type))
            return type;

        return _fallback?.Invoke(name);
    }
}

/// <summary>
/// ViewModel extensions.
/// </summary>
public static class ViewModelExtensions
{
    private static Func<Assembly, bool> assemblyFilter => // NOSONAR
        (x =>
        !x.IsDynamic &&
        x.FullName is { } name &&
        !name.StartsWith("System", StringComparison.Ordinal) &&
        !name.StartsWith("WinRT", StringComparison.Ordinal) &&
        !name.StartsWith("Microsoft", StringComparison.Ordinal) &&
        !name.StartsWith("Syncfusion", StringComparison.Ordinal) &&
        !name.StartsWith("Snippets", StringComparison.Ordinal) &&
        !name.StartsWith("Xamarin", StringComparison.Ordinal) &&
        !name.StartsWith("netstandard", StringComparison.Ordinal) &&
        !name.StartsWith("mscorlib", StringComparison.Ordinal));

    /// <summary>
    /// In case of an generic viewmodel, this function returns the base name from IViewModel. 
    /// </summary>
    /// <param name="viewModel"></param>
    /// <returns></returns>
    public static string GetViewModelName(this IViewModel viewModel) =>
        viewModel.GetType().GetViewModelName();

    /// <summary>
    /// In case of an generic viewmodel, this function returns the base name from Type.
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public static string GetViewModelName(this Type type)
    {
        var result = type.Name;

        if (type.IsGenericType)
        {
            result = type.GetGenericTypeDefinition().Name.Remove(type.GetGenericTypeDefinition().Name.IndexOf('`'));
        }

        return result;
    }

    /// <summary>
    /// In case of an generic viewmodel, this function returns the base name from IViewModel. 
    /// </summary>
    /// <param name="viewModel"></param>
    /// <returns></returns>
    public static string GetViewModelFullName(this IViewModel viewModel) =>
        viewModel.GetType().GetViewModelFullName();

    /// <summary>
    /// In case of an generic viewmodel, this function returns the base name from Type.
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public static string GetViewModelFullName(this Type type)
    {
        if (type.FullName is null)
            throw new InvalidOperationException($"{type}: FullName is null");

        var result = type.FullName;

        if (type.IsGenericType && !string.IsNullOrEmpty(type.GetGenericTypeDefinition().FullName))
        {
            result = type.GetGenericTypeDefinition().FullName!.Remove(type.GetGenericTypeDefinition().FullName!.IndexOf('`'));
        }

        return result;
    }

    public static string GetRelatedView(this Type viewModelType)
    {
        var result = viewModelType.Name;

        if (viewModelType.IsInterface && result.StartsWith('I'))
            result = result.Substring(1);

        result = result.ReplaceLastOf(GenericConstants.ViewModel, GenericConstants.View);

        return result;
    }

    public static string GetRelatedView(this IViewModel viewModel) =>
        viewModel.GetType().GetRelatedView();

    public static string GetRelatedWindow(this Type viewModelType)
    {
        var result = viewModelType.Name;

        if (viewModelType.IsInterface && result.StartsWith('I'))
            result = result.Substring(1);

        result = result.ReplaceLastOf(GenericConstants.ViewModel, GenericConstants.Window);

        return result;
    }

    public static string GetRelatedWindow(this IViewModel viewModel) =>
        viewModel.GetType().GetRelatedWindow();

    public static string GetRelatedViewModel([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] this Type type)
    {
        var result = type.Name;

        if (type.IsInterface && result.StartsWith('I'))
            result = result.Substring(1);

        if (type.GetInterfaces().Contains(typeof(IWindow)))
            result = result.ReplaceLastOf(GenericConstants.Window, GenericConstants.ViewModel);
        else if (type.GetInterfaces().Contains(typeof(IView)))
            result = result.ReplaceLastOf(GenericConstants.View, GenericConstants.ViewModel);

        return result;
    }

    public static string GetRelatedViewModel(this IView view) =>
        view.GetType().GetRelatedViewModel();

    public static string GetRelatedViewModel(this IWindow window) =>
        window.GetType().GetRelatedViewModel();

    /// <summary>
    /// Registers the application's view type map for AOT-compatible view resolution.
    /// Call this at application startup before any navigation occurs.
    /// </summary>
    /// <param name="viewTypeMap">
    /// A dictionary mapping view type names (e.g. <c>"UserView"</c>) to their <see cref="Type"/> objects.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="viewTypeMap"/> is <c>null</c>.</exception>
    /// <remarks>
    /// Registering a view type map enables AOT-safe view resolution in <see cref="GetRelatedViewType"/>.
    /// Without a registered map the method falls back to a runtime assembly scan that is not AOT-compatible.
    /// </remarks>
    public static void RegisterViewTypes(IReadOnlyDictionary<string, Type> viewTypeMap)
    {
        ArgumentNullException.ThrowIfNull(viewTypeMap);
        ViewTypeRegistry.Register(viewTypeMap);
    }

    /// <summary>
    /// Gets the view type with the given name.
    /// </summary>
    /// <param name="name">The short or full name of the view type.</param>
    /// <returns>The view type, or <c>null</c> when it is not known.</returns>
    /// <remarks>
    /// Trim-safe. Looks up the types registered with <see cref="RegisterViewTypes"/> and <see cref="RegisterViewType"/>.
    /// Loaded assemblies are only searched after <see cref="EnableReflectionViewResolution"/> has been called, which the
    /// assembly-scanning registration does.
    /// </remarks>
    public static Type? GetRelatedViewType(this string name) => ViewTypeRegistry.TryGet(name);

    /// <summary>
    /// Adds one view type to the registry used by <see cref="GetRelatedViewType"/>, under its short and full name.
    /// </summary>
    /// <param name="viewType">The view type.</param>
    public static void RegisterViewType(Type viewType)
    {
        ArgumentNullException.ThrowIfNull(viewType);
        ViewTypeRegistry.Add(viewType);
    }

    /// <summary>
    /// Lets <see cref="GetRelatedViewType"/> search the loaded assemblies for view names that are not registered.
    /// </summary>
    [RequiresUnreferencedCode("Searches the loaded assemblies for a view type by name; not trim-compatible. Register view types with RegisterViewType or RegisterViewTypes instead.")]
    public static void EnableReflectionViewResolution() => ViewTypeRegistry.SetFallback(FindViewTypeByScanning);

    [RequiresUnreferencedCode("Searches the loaded assemblies for a view type by name.")]
    private static Type? FindViewTypeByScanning(string name) =>
        AppDomain.CurrentDomain.GetAssemblies()
            .Where(assemblyFilter)
            .Reverse()
            .Select(assembly => assembly.GetType(name))
            .FirstOrDefault(t => t is not null)
        ??
        AppDomain.CurrentDomain.GetAssemblies()
            .Where(assemblyFilter)
            .Reverse()
            .SelectMany(assembly => assembly.GetExportedTypes())
            .FirstOrDefault(t => t.Name.Equals(name));

    /// <summary>
    /// Finds and cancels all cancelable commands in the ViewModel.
    /// </summary>
    /// <param name="viewModel">The ViewModel.</param>
    /// <remarks>
    /// Enumerates the public properties of the ViewModel. Trim-safe: <see cref="IViewModel"/> preserves the public
    /// properties of every implementation.
    /// </remarks>
    public static void CancelAllCommands(this IViewModel viewModel)
    {
        if (viewModel == null) return;

        // Get all properties that are ICancellationAwareCommand
        var commandProperties = viewModel.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => typeof(ICancellationAwareCommand).IsAssignableFrom(p.PropertyType));

        foreach (var property in commandProperties)
        {
            if (property.GetValue(viewModel) is ICancellationAwareCommand command &&
                command.IsCancellationSupported)
            {
                command.Cancel();
            }
        }
    }

    /// <summary>
    /// Resets the state of all commands in the ViewModel.
    /// </summary>
    /// <param name="viewModel">The ViewModel.</param>
    /// <remarks>
    /// Enumerates the public properties of the ViewModel. Trim-safe: <see cref="IViewModel"/> preserves the public
    /// properties of every implementation.
    /// </remarks>
    public static void ResetAllCommandStates(this IViewModel viewModel)
    {
        if (viewModel == null) return;

        // Get all properties that are ICommand
        var commandProperties = viewModel.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => typeof(ICommand).IsAssignableFrom(p.PropertyType));

        foreach (var property in commandProperties)
        {
            if (property.GetValue(viewModel) is IAsyncRelayCommand command)
            {
                command.NotifyCanExecuteChanged();
            }
        }
    }
}
