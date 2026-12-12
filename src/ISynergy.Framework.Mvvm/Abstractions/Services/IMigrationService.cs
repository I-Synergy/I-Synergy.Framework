using ISynergy.Framework.Core.Abstractions;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Mvvm.Abstractions.Services;

public interface IMigrationService
{
    Task ApplyMigrationAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TMigration>()
        where TMigration : class, IMigration;

    Task RevertMigrationAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TMigration>()
        where TMigration : class, IMigration;
}
