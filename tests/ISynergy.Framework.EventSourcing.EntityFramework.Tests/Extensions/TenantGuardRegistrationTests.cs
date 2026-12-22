using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.EntityFramework.Options;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Extensions;

[TestClass]
public class TenantGuardRegistrationTests
{
    [TestMethod]
    public void ConfigureEventSourcingTenantGuard_NullAction_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentNullException>(() => services.ConfigureEventSourcingTenantGuard(null!));
    }

    [TestMethod]
    public void ConfigureEventSourcingTenantGuard_Configured_AppliesModeAndRegistersGuardOnce()
    {
        var services = new ServiceCollection();

        var result = services
            .ConfigureEventSourcingTenantGuard(o => o.Mode = TenantGuardModes.Strict)
            .ConfigureEventSourcingTenantGuard(o => o.Mode = TenantGuardModes.Strict);

        Assert.AreSame(services, result);
        Assert.ContainsSingle(services.Where(d => d.ServiceType == typeof(EventSourcingTenantGuard)));
        using var provider = services.BuildServiceProvider();
        Assert.AreEqual(TenantGuardModes.Strict, provider.GetRequiredService<IOptions<EventSourcingTenantGuardOptions>>().Value.Mode);
    }

    [TestMethod]
    public void EventSourcingTenantGuardOptions_Default_IsStrict()
    {
        Assert.AreEqual(TenantGuardModes.Strict, new EventSourcingTenantGuardOptions().Mode);
    }
}
