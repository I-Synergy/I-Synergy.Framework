using System.ComponentModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Services;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class NotStoredRoamingSettingsTests
{
    [TestMethod]
    public void PropertyChanged_HandlerAddedAndRemoved_IsNeverInvoked()
    {
        var settings = new NotStoredRoamingSettings();
        var invoked = false;
        PropertyChangedEventHandler handler = (_, _) => invoked = true;

        settings.PropertyChanged += handler;
        settings.PropertyChanged -= handler;

        Assert.IsFalse(invoked);
    }
}
