---
name: isynergy-framework-calculations
description: "I-Synergy Framework: Use when a project calculates financial values (VAT, percentages, the Dutch eleven test), geographic distances and coordinates (GlobalCoordinates, Angle, GeodeticCalculator, UTM, Mercator projections), converts physical units (UnitConversionService), or uses mathematics from ISynergy.Framework.Financial, ISynergy.Framework.Geography, ISynergy.Framework.Mathematics or ISynergy.Framework.Physics. Typical requests - VAT from a gross or net amount, percentage change, margin, geodesic distance between two points in metres, ellipsoids, UTM grids, unit conversion by symbol, descriptive statistics (Mean, StandardDeviation, Variance), distance metrics (Euclidean, Manhattan), matrix decompositions, optimization, integration, random generators, NumPy or MATLAB file readers. Key type names - Vat, Percentage, Banking, GlobalCoordinates, Angle, Ellipsoid, GeodeticCalculator, UtmGrid, UnitConversionService, Measures, Euclidean, CholeskyDecomposition."
---

# Calculations

## Packages

- `ISynergy.Framework.Financial`: VAT, percentage and the bank account eleven test. Static classes.
- `ISynergy.Framework.Geography`: angles, ellipsoids, coordinates, geodesic calculation, UTM and Mercator projections.
- `ISynergy.Framework.Physics`: unit conversion by symbol or enum. `UnitConversionService` is created with `new`.
- `ISynergy.Framework.Mathematics`: a large port of numerical code (statistics, distances, matrices, decompositions, optimization, integration, random numbers, file readers). Covered here only by its entry points; read the XML documentation for the rest.

None of the four registers services. Each targets net10.0 and net11.0. Geography references Globalization, so its messages come in that package.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG before relying on a detail below.

Breaking changes in the `Unreleased` section of CHANGELOG.md that affect these libraries:

- Financial: `VAT` is renamed `Vat`; its members are unchanged.
- Geography: `EuclidianCoordinateBase` rejects a `null` projection with `ArgumentNullException` at construction. `EuclidianCoordinate` is sealed and implements `IEquatable<EuclidianCoordinate>`; its state moved to the new abstract `EuclidianCoordinateBase`, which `UtmCoordinate` derives from.
- Mathematics: the `double[]` `Distance` overloads of `Euclidean`, `Manhattan`, `SquareEuclidean`, `WeightedEuclidean` and `WeightedSquareEuclidean` throw `ArgumentException` for vectors of different lengths. The NumPy readers throw `InvalidDataException` for a negative dimension or for data shorter than the header declares.
- Physics: an unknown unit symbol throws `ArgumentException`, not `InvalidOperationException`.
- Mathematics: `OctaveEnvironment` and `REnvironment` members are renamed (`pi` becomes `Pi`, `eps` becomes `Eps`, the protected `Mat.matrix` becomes `Elements`). `Matrix.GetNumberOfBytes` sizes struct elements by their managed size, so a struct with one `bool` is 1 byte. `NpzDictionary` and `NpzDictionary<T>` carry `RequiresUnreferencedCode` and `RequiresDynamicCode`.
- Mathematics: `MatReader` throws `InvalidDataException` for lengths or dimensions that do not match the data, for nesting deeper than 100 levels and when compressed data exceeds `MatReader.MaxDecompressedBytes` (default 256 MiB). `NpyFormat` rejects a zero element size, more than 32 dimensions, and an empty shape whose other dimensions multiply to more than 1,000,000.
- Physics: no signature change; `EnumExtensions.GetSymbol` reads the member field and is annotated `PublicFields`.

## Financial

<!-- example: calculations.usings -->
```csharp
using ISynergy.Framework.Financial;
using ISynergy.Framework.Geography.Common;
using ISynergy.Framework.Geography.Geodetic;
using ISynergy.Framework.Geography.Global;
using ISynergy.Framework.Mathematics.Distances;
using ISynergy.Framework.Mathematics.Statistics;
using ISynergy.Framework.Physics.Services;
```

<!-- example: calculations.vat -->
```csharp
return Vat.CalculateAmountFromAmountIncludingVAT(21m, gross);
```

The VAT methods take the percentage first, then the amount. `CalculateAmountFromAmountIncludingVAT` returns the net amount; `CalculateVATFromAmountIncludingVAT` returns the tax part of a gross amount; the `...ExcludingVAT` variants start from a net amount. Results are not rounded.

<!-- example: calculations.percentage -->
```csharp
return Percentage.CalculatePercentageAmountOfAmount(previous, actual);
```

- `CalculatePercentageAmountOfAmount` returns a fraction: `100` to `125` gives `0.25`, which is +25%. Multiply by 100 for display.
- `CalculateMarginPercentage(salesPrice, purchasePrice)` divides by the purchase price, so it is a markup on cost, not a margin on sales. For a margin on sales, compute `(sales - purchase) / sales` yourself.
- When the base is zero, both methods return `0` if the two amounts are equal and `1` otherwise. `1` is a fraction (100%), not an error.
- `CalculateAmountOfPercentage(amount, percentage)` is `amount * percentage / 100`.

<!-- example: calculations.eleven-test -->
```csharp
return Banking.ElevenTest(account);
```

`Banking.ElevenTest` checks the eleven test (elfproef) of a nine-digit Dutch bank account number. It returns `false` for any other length, and for any input that has a non-digit character, including a leading sign or space.

## Geography

<!-- example: calculations.geodesic -->
```csharp
var amsterdam = new GlobalCoordinates(new Angle(52.3676), new Angle(4.9041));
var paris = new GlobalCoordinates(new Angle(48.8566), new Angle(2.3522));

var calculator = new GeodeticCalculator(Ellipsoid.WGS84);
GeodeticCurve curve = calculator.CalculateGeodeticCurve(amsterdam, paris);
return curve.EllipsoidalDistance;
```

- `Angle` holds degrees. It converts implicitly from `double`; `Radians` gives radians. `Angle(int degrees, double minutes)` and `Angle(int, int, double)` require minutes in `[0, 60)` and seconds in `[0, 60)`, and carry the sign on the degrees only. Negative zero degrees cannot be written that way: `new Angle(0, 30)` is +0.5 degrees, so pass a decimal angle for a value such as -0°30′.
- `GlobalCoordinates(latitude, longitude)` normalizes its values on construction. `ToString()` gives `N`/`S` and `E`/`W` suffixes.
- `GeodeticCalculator` uses Vincenty's method on an `Ellipsoid` (`WGS84`, `GRS80`, `Clarke1880`, `Sphere`, and others).
  - `CalculateGeodeticCurve(start, end)` is the inverse problem. It stops after 20 iterations. When it does not converge, it returns an approximate azimuth and throws nothing, so check results for points that are nearly antipodal.
  - `CalculateEndingGlobalCoordinates(start, azimuth, distance)` is the direct problem. A negative distance throws `ArgumentOutOfRangeException`.
  - `CalculateGeodeticMeasurement` adds elevation change; `CalculateGeodeticPath` needs at least two points.
- `UtmGrid(projection, coordinates)` finds the zone and band of a point and throws `ArgumentOutOfRangeException` for a latitude outside the UTM range. `UtmCoordinate.DistanceTo` throws `ArgumentException` when the two coordinates are in different grids.
- Projections are `MercatorProjection`, `SphericalMercatorProjection`, `EllipticalMercatorProjection`, `UtmProjection` and `GlobalMesh` (a numbered grid of UTM cells).

## Physics

<!-- example: calculations.units -->
```csharp
var service = new UnitConversionService();
return service.Convert("ft", feet, "m");
```

- Symbols are case-sensitive and come from the `Units` enum's `[Symbol]` attributes, for example `s`, `m`, `kg`, `K`, `N`, `J`, `Hz`, `nm`, `mm`, `cm`, `in`, `ft`, `yd`, `au`, `min`, `h`, `d`, `L`, `ha`, `kgf`. There is no `km`; convert to `m` and scale.
- `Convert` also accepts two `IUnit` values or two `Units` members. Converting a unit to itself returns the value unchanged.
- Two SI units, or units with no shared unit type (for example length to time), throw `ArgumentException`.
- An unknown symbol throws `ArgumentException`.
- `Units` is a public, mutable `List<IUnit>`. Each instance defines its own list.

## Mathematics

Entry points most consumers use, all in `ISynergy.Framework.Mathematics.*`:

- `Statistics.Measures`: extension methods on arrays (`Mean`, `GeometricMean`, `StandardDeviation`, `Variance`, `Covariance`, `Mode`, quantiles, histograms, pooled variances).
- `Distances`: `Euclidean`, `Manhattan`, `Mahalanobis`, `Cosine`, `Hamming`, `Levenshtein` and others, as structs with instance `Distance` and `Similarity` methods.
- `Matrices.Matrix` (extension methods on `double[,]` and jagged arrays) and `Vectors`.
- `Decompositions`: `LuDecomposition`, `QrDecomposition`, `CholeskyDecomposition`, `EigenvalueDecomposition`, `SingularValueDecomposition`, each with a `Solve` method.
- `Optimization` (for example `Unconstrained.NelderMead`, `LevenbergMarquardt`, `ConjugateGradient`), `Integration` (`RombergMethod`, `TrapezoidalRule`, Gauss–Kronrod rules) and `Common.Special` (`Erf`, `Erfc`, `Gamma`, `Beta`).
- `Transforms` (`FourierTransform`, `HartleyTransform`, `SineTransform`), `Wavelets` (`Haar`, `Cdf`).
- `Random.Generator`, `Environments.OctaveEnvironment` and `REnvironment`, `Formats` and `IO` (NumPy `.npy`/`.npz`, MATLAB `.mat`).

<!-- example: calculations.statistics -->
```csharp
double mean = samples.Mean();
double standardDeviation = samples.StandardDeviation(unbiased: false);
return (mean, standardDeviation);
```

- `StandardDeviation` and `Variance` take `unbiased` (default `true`, the sample estimate that divides by `n - 1`). Pass `false` for the population value.
- An empty array returns `NaN` from `Mean` and from the variance without an exception. A single sample has no sample variance (`NaN`).

<!-- example: calculations.distance -->
```csharp
var euclidean = new Euclidean();
return euclidean.Distance(first, second);
```

The `double[]` overloads throw `ArgumentException` when the two vectors have different lengths.

Further behavior that surprises:

- `Generator.Random` is a `System.Random`, not a cryptographic generator; use `SecretUtility` from the Core package for secrets. `Generator.Seed` is process-wide and changes the seed of every thread's generator.
- `CholeskyDecomposition` reads only the triangle named by its `valueType` argument (upper by default) and does not check symmetry, so a non-symmetric matrix decomposes without an error. Check symmetry yourself.
- The NumPy readers support only version 1.0 headers, little-endian data and C order. A seekable stream is bounded by the bytes it still holds; a stream that cannot seek (such as a zip entry) is capped by the process-wide `NpyFormat.MaxNonSeekableStreamBytes` (default 256 MiB), and the setter rejects values of zero or less. An `NpzDictionary` key is the entry name with the extension, so `"arr_0.npy"`, not `"arr_0"`.
- `MatReader` checks every declared length and dimension against the data before allocating. It decompresses at most `MatReader.MaxDecompressedBytes` per reader (default 256 MiB, process-wide setting); raise it only for trusted files.
- Load `.npy`, `.npz` and `.mat` files only from sources you trust.
- The NumPy dictionaries carry trim and Native AOT attributes; do not use them in a trimmed or Native AOT app.

## Not exhaustive

The Mathematics port has hundreds of types. The list above is the set that consumers reach first; check the installed XML documentation before relying on another one.
