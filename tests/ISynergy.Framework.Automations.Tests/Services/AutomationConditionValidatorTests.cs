using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Conditions;
using ISynergy.Framework.Automations.Enumerations;
using ISynergy.Framework.Automations.Services;
using ISynergy.Framework.Automations.Services.Operators;
using ISynergy.Framework.Automations.Tests.Fixtures;
using Moq;

namespace ISynergy.Framework.Automations.Tests.Services;

/// <summary>
/// Tests for <see cref="AutomationConditionValidator"/>.
/// </summary>
[TestClass]
public class AutomationConditionValidatorTests
{
    private AutomationConditionValidator _validator = null!;
    private Customer _customer = null!;

    [TestInitialize]
    public void Initialize()
    {
        var factory = new Mock<IOperatorStrategyFactory>();
        factory.Setup(f => f.GetStrategy(OperatorTypes.And)).Returns(new AndOperatorStrategy());
        factory.Setup(f => f.GetStrategy(OperatorTypes.Or)).Returns(new OrOperatorStrategy());
        _validator = new AutomationConditionValidator(factory.Object);
        _customer = new Customer { Name = "Test", Email = "test@demo.com", Age = 18 };
    }

    private static Condition<Customer> Cond(bool result, OperatorTypes op) =>
        new(Guid.NewGuid(), _ => result) { Operator = op };

    private async Task<bool> ValidateAsync(params Condition<Customer>[] conditions)
    {
        var automation = new Automation();
        foreach (var condition in conditions)
            automation.Conditions.Add(condition);

        return await _validator.ValidateConditionsAsync(automation, _customer);
    }

    [TestMethod]
    public async Task ValidateConditionsAsync_SingleOrConditionThatFails_ReturnsFalse()
    {
        Assert.IsFalse(await ValidateAsync(Cond(false, OperatorTypes.Or)));
    }

    [TestMethod]
    public async Task ValidateConditionsAsync_SingleOrConditionThatHolds_ReturnsTrue()
    {
        Assert.IsTrue(await ValidateAsync(Cond(true, OperatorTypes.Or)));
    }

    [TestMethod]
    public async Task ValidateConditionsAsync_AndConditionsWithOneFailing_ReturnsFalse()
    {
        Assert.IsFalse(await ValidateAsync(Cond(true, OperatorTypes.And), Cond(false, OperatorTypes.And)));
    }

    [TestMethod]
    public async Task ValidateConditionsAsync_OrAfterFailingCondition_ReturnsTrueWhenAnyHolds()
    {
        Assert.IsTrue(await ValidateAsync(Cond(false, OperatorTypes.And), Cond(true, OperatorTypes.Or)));
    }

    [TestMethod]
    public async Task ValidateConditionsAsync_NoConditions_ReturnsTrue()
    {
        Assert.IsTrue(await ValidateAsync());
    }
}
