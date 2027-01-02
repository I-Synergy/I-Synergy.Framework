using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.UI.Services;
using System.Windows;

namespace ISynergy.Framework.UI.WPF.Services;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class DialogServiceDefaultResultTests
{
    [TestMethod]
    [DataRow(MessageBoxResults.None, MessageBoxResult.Cancel)]
    [DataRow(MessageBoxResults.OK, MessageBoxResult.OK)]
    [DataRow(MessageBoxResults.Cancel, MessageBoxResult.Cancel)]
    [DataRow(MessageBoxResults.Yes, MessageBoxResult.Yes)]
    [DataRow(MessageBoxResults.No, MessageBoxResult.No)]
    public void GetDefaultResult_MapsTheDefaultAnswer(MessageBoxResults defaultResult, MessageBoxResult expected)
    {
        Assert.AreEqual(expected, DialogService.GetDefaultResult(defaultResult));
    }
}
