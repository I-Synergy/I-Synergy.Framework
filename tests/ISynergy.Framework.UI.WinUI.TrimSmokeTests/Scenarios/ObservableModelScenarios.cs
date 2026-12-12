using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios for observable models: nested validation, identity equality, hashing and change detection.
/// </summary>
public static class ObservableModelScenarios
{
    /// <summary>
    /// Returns the observable model scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Observable: nested validation reports an invalid child", false, NestedInvalidChildAsync);
        yield return new SmokeScenario("Observable: nested validation accepts a valid child and ignores an excluded one", false, NestedValidChildAsync);
        yield return new SmokeScenario("Observable: saved identities are equal, hash alike and collapse in a HashSet", false, SavedIdentityAsync);
        yield return new SmokeScenario("Observable: transient instances are equal only to themselves", false, TransientIdentityAsync);
        yield return new SmokeScenario("Observable: a different instance with the same identity is stored and raises PropertyChanged", false, SameIdentityAssignmentAsync);
    }

    private static Task<string> NestedInvalidChildAsync()
    {
        var parent = new SmokeNestedParentModel { Child = new SmokeNestedChildModel() };

        SmokeAssert.True(!parent.Validate(), "a parent with an invalid child is invalid");
        SmokeAssert.True(parent.Errors!.Any(e => e.Key == nameof(SmokeNestedChildModel.Name)), "the child error is copied to the parent");
        return Task.FromResult($"errors={parent.Errors!.Count}");
    }

    private static Task<string> NestedValidChildAsync()
    {
        var parent = new SmokeNestedParentModel
        {
            Child = new SmokeNestedChildModel { Name = "valid" },
            Ignored = new SmokeNestedChildModel(),
        };

        SmokeAssert.True(parent.Validate(), "a parent with a valid child and an ignored invalid child is valid");
        SmokeAssert.Equal(0, parent.Errors!.Count, "no errors are copied");
        return Task.FromResult("valid=true");
    }

    private static Task<string> SavedIdentityAsync()
    {
        var id = Guid.NewGuid();
        var loaded = new SmokeIdentityModel { Id = id, Name = "loaded" };
        var reloaded = new SmokeIdentityModel { Id = id, Name = "reloaded" };
        var other = new SmokeIdentityModel { Id = Guid.NewGuid() };

        SmokeAssert.True(loaded.Equals(reloaded) && reloaded.Equals(loaded), "the same identity is equal in both directions");
        SmokeAssert.True(!loaded.Equals(other), "a different identity is not equal");
        SmokeAssert.Equal(loaded.GetHashCode(), reloaded.GetHashCode(), "equal identities share a hash code");

        var set = new HashSet<SmokeIdentityModel> { loaded, reloaded };
        SmokeAssert.Equal(1, set.Count, "the HashSet keeps one saved identity");
        return Task.FromResult($"set={set.Count}");
    }

    private static Task<string> TransientIdentityAsync()
    {
        var first = new SmokeIdentityModel();
        var second = new SmokeIdentityModel();

        SmokeAssert.True(!first.Equals(second), "transient instances are not equal");
        SmokeAssert.True(first.Equals(first), "an instance equals itself");
        return Task.FromResult("transient=distinct");
    }

    private static Task<string> SameIdentityAssignmentAsync()
    {
        var holder = new SmokeIdentityHolder();
        var id = Guid.NewGuid();
        var first = new SmokeIdentityModel { Id = id, Name = "first" };
        var second = new SmokeIdentityModel { Id = id, Name = "second" };
        var raised = 0;

        holder.Item = first;
        holder.PropertyChanged += (_, _) => raised++;

        holder.Item = second;

        SmokeAssert.True(ReferenceEquals(holder.Item, second), "the new instance is stored");
        SmokeAssert.Equal(1, raised, "PropertyChanged is raised once");
        return Task.FromResult($"raised={raised}");
    }
}
