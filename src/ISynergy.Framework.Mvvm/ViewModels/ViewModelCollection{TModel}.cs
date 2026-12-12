using System.Text.Json.Serialization;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.Mvvm.Events;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;

namespace ISynergy.Framework.Mvvm.ViewModels;

/// <summary>
/// Base class for view models that present a selectable collection with the standard
/// add/edit/delete/refresh/search command set.
/// </summary>
/// <typeparam name="TModel">The type of the items in the collection.</typeparam>
/// <seealso cref="ViewModelSelectable{TModel}" />
public abstract class ViewModelCollection<TModel> : ViewModelSelectable<TModel>, ICollectionViewModel
{
    /// <summary>
    /// Gets or sets the items.
    /// </summary>
    public ObservableCollection<TModel>? Items
    {
        get => GetValue<ObservableCollection<TModel>?>();
        set => SetValue(value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether refreshing during initialization is disabled.
    /// </summary>
    public bool DisableRefreshOnInitialization { get; set; }

    /// <summary>
    /// Gets the add command.
    /// </summary>
    public AsyncRelayCommand AddCommand { get; private set; }

    /// <summary>
    /// Gets the edit command.
    /// </summary>
    public AsyncRelayCommand<TModel> EditCommand { get; private set; }

    /// <summary>
    /// Gets the delete command.
    /// </summary>
    public AsyncRelayCommand<TModel> DeleteCommand { get; private set; }

    /// <summary>
    /// Gets the refresh command.
    /// </summary>
    public AsyncRelayCommand RefreshCommand { get; private set; }

    /// <summary>
    /// Gets the search command.
    /// </summary>
    public AsyncRelayCommand<object> SearchCommand { get; private set; }

    ICommand? ICollectionViewModel.AddCommand => AddCommand;

    ICommand? ICollectionViewModel.EditCommand => EditCommand;

    ICommand? ICollectionViewModel.DeleteCommand => DeleteCommand;

    ICommand? ICollectionViewModel.RefreshCommand => RefreshCommand;

    /// <summary>
    /// Initializes a new instance of the <see cref="ViewModelCollection{TModel}"/> class.
    /// </summary>
    /// <param name="commonServices">The common services.</param>
    /// <param name="logger">The logger.</param>
    /// <remarks>
    /// The edit command clones the selected item through reflection-based JSON, which does not work in a trimmed
    /// application. Use the overload that accepts a <see cref="JsonSerializerContext"/> there.
    /// </remarks>
    [RequiresUnreferencedCode("The edit command clones the selected item with reflection-based JSON serialization; use the constructor that accepts a JsonSerializerContext when trimming.")]
    [RequiresDynamicCode("The edit command clones the selected item with reflection-based JSON serialization; use the constructor that accepts a JsonSerializerContext when publishing with Native AOT.")]
    protected ViewModelCollection(
        ICommonServices commonServices,
        ILogger<ViewModelCollection<TModel>> logger)
        : this(commonServices, logger, (Func<TModel, TModel>)CloneByReflection)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ViewModelCollection{TModel}"/> class.
    /// </summary>
    /// <param name="commonServices">The common services.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="jsonSerializerContext">The source-generated context that describes <typeparamref name="TModel"/>.</param>
    /// <remarks>Trim- and AOT-safe: the edit command clones the selected item with source-generated metadata.</remarks>
    protected ViewModelCollection(
        ICommonServices commonServices,
        ILogger<ViewModelCollection<TModel>> logger,
        JsonSerializerContext jsonSerializerContext)
        : this(commonServices, logger, CloneWith(jsonSerializerContext))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ViewModelCollection{TModel}"/> class.
    /// </summary>
    /// <param name="commonServices">The common services.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="cloneItem">Creates the copy of the selected item that the edit command works on.</param>
    /// <remarks>Trim- and AOT-safe when <paramref name="cloneItem"/> is.</remarks>
    protected ViewModelCollection(
        ICommonServices commonServices,
        ILogger<ViewModelCollection<TModel>> logger,
        Func<TModel, TModel> cloneItem)
        : base(commonServices, logger)
    {
        ArgumentNullException.ThrowIfNull(cloneItem);

        Items = new ObservableCollection<TModel>();

        AddCommand = new AsyncRelayCommand(AddAsync);
        EditCommand = new AsyncRelayCommand<TModel>(async (e) => await EditAsync(cloneItem(e)), e => e is not null);
        DeleteCommand = new AsyncRelayCommand<TModel>(RemoveAsync, e => e is not null);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        SearchCommand = new AsyncRelayCommand<object>(SearchAsync);
    }

    [RequiresUnreferencedCode("The edit command clones the selected item with reflection-based JSON serialization; use the constructor that accepts a JsonSerializerContext when trimming.")]
    [RequiresDynamicCode("The edit command clones the selected item with reflection-based JSON serialization; use the constructor that accepts a JsonSerializerContext when publishing with Native AOT.")]
    private static TModel CloneByReflection(TModel item) => item.Clone();

    private static Func<TModel, TModel> CloneWith(JsonSerializerContext jsonSerializerContext)
    {
        ArgumentNullException.ThrowIfNull(jsonSerializerContext);
        return item => item.Clone(jsonSerializerContext);
    }

    /// <inheritdoc />
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        if (!IsInitialized && !DisableRefreshOnInitialization)
        {
            await RefreshAsync();
            IsInitialized = true;
        }
    }

    /// <summary>
    /// Adds an item.
    /// </summary>
    public abstract Task AddAsync();

    /// <summary>
    /// Edits the specified item.
    /// </summary>
    /// <param name="e">The item to edit.</param>
    public abstract Task EditAsync(TModel e);

    /// <summary>
    /// Removes the specified item.
    /// </summary>
    /// <param name="e">The item to remove.</param>
    public abstract Task RemoveAsync(TModel e);

    /// <summary>
    /// Searches using the specified term.
    /// </summary>
    /// <param name="e">The search term.</param>
    public abstract Task SearchAsync(object e);

    /// <summary>
    /// Refreshes the collection.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    public virtual Task RefreshAsync(CancellationToken cancellationToken = default) =>
        RetrieveItemsAsync(cancellationToken);

    /// <summary>
    /// Retrieves the items.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    public virtual Task RetrieveItemsAsync(CancellationToken cancellationToken)
    {
        Items?.AddNewRange(Enumerable.Empty<TModel>());
        return Task.CompletedTask;
    }

    /// <summary>
    /// Submits the specified item without closing the view model.
    /// </summary>
    /// <param name="e">The item to submit.</param>
    /// <param name="validateUnderlayingProperties">Whether to validate underlying properties.</param>
    public new virtual Task SubmitAsync(TModel e, bool validateUnderlayingProperties = true)
    {
        if (Validate(validateUnderlayingProperties))
            OnSubmitted(new SubmitEventArgs<TModel>(e));

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void Cleanup(bool isClosing = true)
    {
        try
        {
            IsInCleanup = true;
            Items = null;
            base.Cleanup(isClosing);
        }
        finally
        {
            IsInCleanup = false;
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AddCommand?.Dispose();
            EditCommand?.Dispose();
            DeleteCommand?.Dispose();
            RefreshCommand?.Dispose();
            SearchCommand?.Dispose();
            base.Dispose(disposing);
        }
    }
}
