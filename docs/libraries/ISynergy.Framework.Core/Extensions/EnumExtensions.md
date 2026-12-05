# EnumExtensions description methods

`GetDescription` and `GetLocalizedDescription` return a human-readable text for an enum value: the text of its
`DescriptionAttribute` or `LocalizedDescriptionAttribute`, or the member name when the member has no such attribute.

There are two forms, and they differ in when they can read the attribute.

## Statically known enum type

```csharp
public static string GetDescription<TEnum>(this TEnum enumerationValue) where TEnum : struct, Enum
public static string GetLocalizedDescription<TEnum>(this TEnum enumerationValue) where TEnum : struct, Enum
```

The attribute is read from `typeof(TEnum)`. No registration is needed, and the result is the same on JIT and Native AOT.
The type parameter carries `DynamicallyAccessedMembers(PublicFields)`, so the trimmer keeps the enum's fields.

```csharp
string text = OrderStatus.Pending.GetDescription();
```

## Enum-typed value

```csharp
public static string GetDescription(this Enum enumerationValue)
public static string GetLocalizedDescription(this Enum enumerationValue)
public static bool TryGetDescription(this Enum enumerationValue, out string description)
public static bool TryGetLocalizedDescription(this Enum enumerationValue, out string description)
```

A value whose type is only known as `System.Enum`, or that is boxed, is what converters receive at run time. The attribute
is read only when its enum type is registered with `EnumTypeRegistry.Register<TEnum>()`, on JIT as well as Native AOT. For
an unregistered enum type the methods return the member name. `TryGet...` returns `true` when the type is registered and
`false` otherwise; the `out` value is the same text the plain method returns.

```csharp
EnumTypeRegistry.Register<OrderStatus>();          // once, at startup

Enum value = OrderStatus.Pending;
string text = value.GetDescription();              // attribute text
```

`Themes` is registered by the framework. Registration is explicit: a typed call does not register the enum.

## Migration from earlier versions

Earlier versions read the attribute from the value's runtime type for every `Enum`-typed value. An application that shows
such values through the converters or `EnumCollection` must register each described enum at startup, or it shows the member
name.
