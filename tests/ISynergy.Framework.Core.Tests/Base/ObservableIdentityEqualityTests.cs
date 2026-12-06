using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Extensions;

namespace ISynergy.Framework.Core.Base;

/// <summary>
/// Equality, hash code, change detection and explicit value comparison of observable models.
/// </summary>
[TestClass]
public class ObservableIdentityEqualityTests
{
    private class GuidModel : ObservableClass
    {
        [Identity]
        public Guid Id
        {
            get => GetValue<Guid>();
            set => SetValue(value);
        }

        public string? Name
        {
            get => GetValue<string?>();
            set => SetValue(value);
        }
    }

    private sealed class GuidModelDerived : GuidModel
    {
    }

    private class IntModel : ObservableClass
    {
        [Identity]
        public int Number
        {
            get => GetValue<int>();
            set => SetValue(value);
        }
    }

    private class NullableStringModel : ObservableClass
    {
        [Identity]
        public string? Code
        {
            get => GetValue<string?>();
            set => SetValue(value);
        }
    }

    private class NoIdentityModel : ObservableClass
    {
        public string? Name
        {
            get => GetValue<string?>();
            set => SetValue(value);
        }
    }

    private class Holder : ObservableClass
    {
        public GuidModel? Item
        {
            get => GetValue<GuidModel?>();
            set => SetValue(value);
        }
    }

    private static GuidModel Saved(Guid id, string? name = null) => new() { Id = id, Name = name };

    [TestMethod]
    public void Equals_SameIdentity_IsSymmetric()
    {
        var id = Guid.NewGuid();
        var a = Saved(id, "first");
        var b = Saved(id, "second");

        Assert.IsTrue(a.Equals(b));
        Assert.IsTrue(b.Equals(a));
    }

    [TestMethod]
    public void Equals_DifferentIdentity_IsFalseBothWays()
    {
        var a = Saved(Guid.NewGuid());
        var b = Saved(Guid.NewGuid());

        Assert.IsFalse(a.Equals(b));
        Assert.IsFalse(b.Equals(a));
    }

    [TestMethod]
    public void Equals_SameReference_IsTrueForTransientInstance()
    {
        var a = Saved(Guid.Empty);

        Assert.IsTrue(a.Equals(a));
    }

    [TestMethod]
    public void Equals_NullOrOtherType_IsFalse()
    {
        var a = Saved(Guid.NewGuid());

        Assert.IsFalse(a.Equals(null));
        Assert.IsFalse(a.Equals("not a model"));
    }

    [TestMethod]
    public void Equals_DifferentRuntimeTypeWithSameIdentity_IsFalseBothWays()
    {
        var id = Guid.NewGuid();
        var baseInstance = Saved(id);
        var derived = new GuidModelDerived { Id = id };

        Assert.IsFalse(baseInstance.Equals(derived));
        Assert.IsFalse(derived.Equals(baseInstance));
    }

    [TestMethod]
    public void Equals_EmptyGuidIdentity_IsTransient()
    {
        var a = Saved(Guid.Empty);
        var b = Saved(Guid.Empty);

        Assert.IsFalse(a.Equals(b));
        Assert.IsFalse(b.Equals(a));
    }

    [TestMethod]
    public void Equals_ZeroIntIdentity_IsTransient()
    {
        var a = new IntModel { Number = 0 };
        var b = new IntModel { Number = 0 };

        Assert.IsFalse(a.Equals(b));
    }

    [TestMethod]
    public void Equals_NonZeroIntIdentity_ComparesIdentity()
    {
        var a = new IntModel { Number = 7 };
        var b = new IntModel { Number = 7 };
        var c = new IntModel { Number = 8 };

        Assert.IsTrue(a.Equals(b));
        Assert.IsTrue(b.Equals(a));
        Assert.IsFalse(a.Equals(c));
    }

    [TestMethod]
    public void Equals_NullStringIdentity_IsTransient()
    {
        var a = new NullableStringModel { Code = null };
        var b = new NullableStringModel { Code = null };

        Assert.IsFalse(a.Equals(b));
    }

    [TestMethod]
    public void Equals_WithoutIdentity_IsReferenceEquality()
    {
        var a = new NoIdentityModel { Name = "same" };
        var b = new NoIdentityModel { Name = "same" };

        Assert.IsFalse(a.Equals(b));
        Assert.IsFalse(b.Equals(a));
        Assert.IsTrue(a.Equals(a));
    }

    [TestMethod]
    public void GetHashCode_SavedIdentityEquality_ReturnsEqualHashCodes()
    {
        var id = Guid.NewGuid();
        var a = Saved(id, "first");
        var b = Saved(id, "second");

        Assert.IsTrue(a.Equals(b));
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
    }

    [TestMethod]
    public void GetHashCode_IsStableForTheSameInstance()
    {
        var a = Saved(Guid.NewGuid());
        var first = a.GetHashCode();

        a.Name = "changed";

        Assert.AreEqual(first, a.GetHashCode());
    }

    [TestMethod]
    public void GetHashCode_TransientInstances_UseReferenceHash()
    {
        var a = new NoIdentityModel();
        var b = new NoIdentityModel();

        Assert.AreEqual(a.GetHashCode(), a.GetHashCode());
        Assert.AreNotEqual(a.GetHashCode(), b.GetHashCode());
    }

    [TestMethod]
    public void HashSet_SavedEntitiesWithSameIdentity_ContainOneItem()
    {
        var id = Guid.NewGuid();
        var set = new HashSet<GuidModel> { Saved(id, "loaded") };

        Assert.IsFalse(set.Add(Saved(id, "reloaded")));
        Assert.HasCount(1, set);
        Assert.IsTrue(set.Contains(Saved(id)));
    }

    [TestMethod]
    public void HashSet_TransientInstances_AreAllKept()
    {
        var set = new HashSet<GuidModel>
        {
            Saved(Guid.Empty),
            Saved(Guid.Empty),
        };

        Assert.HasCount(2, set);
    }

    [TestMethod]
    public void HashSet_SameInstanceAddedTwice_ContainsOneItem()
    {
        var instance = Saved(Guid.Empty);
        var set = new HashSet<GuidModel> { instance };

        Assert.IsFalse(set.Add(instance));
        Assert.HasCount(1, set);
    }

    [TestMethod]
    public void SetValue_DifferentInstanceWithSameIdentity_StoresInstanceAndRaisesPropertyChanged()
    {
        var id = Guid.NewGuid();
        var holder = new Holder();
        var first = Saved(id, "loaded");
        var second = Saved(id, "reloaded");
        var raised = new List<string?>();
        holder.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        holder.Item = first;
        raised.Clear();

        holder.Item = second;

        Assert.IsTrue(ReferenceEquals(second, holder.Item));
        CollectionAssert.AreEqual(new[] { nameof(Holder.Item) }, raised);
    }

    [TestMethod]
    public void SetValue_SameReference_DoesNotRaisePropertyChanged()
    {
        var holder = new Holder();
        var item = Saved(Guid.NewGuid());
        var count = 0;
        holder.PropertyChanged += (_, _) => count++;

        holder.Item = item;
        count = 0;

        holder.Item = item;

        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void SetValue_NullToInstance_RaisesPropertyChanged()
    {
        var holder = new Holder();
        var count = 0;
        holder.PropertyChanged += (_, _) => count++;

        holder.Item = Saved(Guid.NewGuid());

        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void HasEqualValues_SameValuesDifferentInstances_IsTrue()
    {
        var a = new NoIdentityModel { Name = "same" };
        var b = new NoIdentityModel { Name = "same" };

        Assert.IsTrue(a.HasEqualValues(b));
        Assert.IsTrue(b.HasEqualValues(a));
    }

    [TestMethod]
    public void HasEqualValues_DifferentValues_IsFalse()
    {
        var a = new NoIdentityModel { Name = "one" };
        var b = new NoIdentityModel { Name = "two" };

        Assert.IsFalse(a.HasEqualValues(b));
    }

    [TestMethod]
    public void HasEqualValues_Null_IsFalse()
    {
        var a = new NoIdentityModel { Name = "one" };

        Assert.IsFalse(a.HasEqualValues(null));
    }

    [TestMethod]
    public void HasEqualValues_IsNotUsedByEquals()
    {
        var a = new NoIdentityModel { Name = "same" };
        var b = new NoIdentityModel { Name = "same" };

        Assert.IsTrue(a.HasEqualValues(b));
        Assert.IsFalse(a.Equals(b));
    }

    private sealed class IdentityModel<T> : ObservableClass
        where T : struct
    {
        [Identity]
        public T Id
        {
            get => GetValue<T>();
            set => SetValue(value);
        }
    }

    private static void AssertZeroIsTransientAndNonZeroIsSaved<T>(T zero, T nonZero, T other)
        where T : struct
    {
        var zeroA = new IdentityModel<T> { Id = zero };
        var zeroB = new IdentityModel<T> { Id = zero };
        var savedA = new IdentityModel<T> { Id = nonZero };
        var savedB = new IdentityModel<T> { Id = nonZero };
        var savedOther = new IdentityModel<T> { Id = other };

        Assert.IsFalse(zeroA.Equals(zeroB), "A zero identity is not saved yet.");
        Assert.IsFalse(zeroA.Equals(savedA));
        Assert.IsTrue(zeroA.Equals(zeroA));
        Assert.IsTrue(savedA.Equals(savedB));
        Assert.IsFalse(savedA.Equals(savedOther));
        Assert.AreEqual(savedA.GetHashCode(), savedB.GetHashCode());
    }

    [TestMethod]
    public void Equals_ByteIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<byte>(0, 1, 2);

    [TestMethod]
    public void Equals_SByteIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<sbyte>(0, -1, 2);

    [TestMethod]
    public void Equals_ShortIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<short>(0, 1, 2);

    [TestMethod]
    public void Equals_UShortIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<ushort>(0, 1, 2);

    [TestMethod]
    public void Equals_UIntIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<uint>(0, 1, 2);

    [TestMethod]
    public void Equals_LongIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<long>(0, 1, 2);

    [TestMethod]
    public void Equals_ULongIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<ulong>(0, 1, 2);

    [TestMethod]
    public void Equals_NativeIntIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<nint>(0, 1, 2);

    [TestMethod]
    public void Equals_NativeUIntIdentity_ZeroIsTransient() =>
        AssertZeroIsTransientAndNonZeroIsSaved<nuint>(0, 1, 2);

    [TestMethod]
    public void Equals_NonIntegralIdentity_ZeroIsNotTransient()
    {
        var a = new IdentityModel<double> { Id = 0d };
        var b = new IdentityModel<double> { Id = 0d };

        Assert.IsTrue(a.Equals(b), "Only Guid and the built-in integral types have a transient zero value.");
    }
}
