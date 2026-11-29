using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DashboardPermissionTests
{
    [TestMethod]
    public void SessionWithoutPermissionCannotOpenControls()
    {
        var model = new DashboardViewModel();

        model.SetSession("Field crew", false);
        model.PageIndex = 3;

        Assert.AreEqual(0, model.PageIndex);
        Assert.IsFalse(model.CanAccessControls);
    }
}
