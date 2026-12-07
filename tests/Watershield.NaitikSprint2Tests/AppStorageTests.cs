using System.IO;
using Watershield.App;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class AppStorageTests
{
    [TestMethod]
    public void UsesLocalApplicationDataByDefault()
    {
        string resolved = AppStorage.ResolveRootDirectory(null, @"C:\Users\tester\AppData\Local");
        Assert.AreEqual(Path.GetFullPath(@"C:\Users\tester\AppData\Local\WATERSHIELD"), resolved);
    }

    [TestMethod]
    public void UsesConfiguredDirectoryForPortableRuns()
    {
        string resolved = AppStorage.ResolveRootDirectory(@"C:\temp\ws-data", @"C:\Users\tester\AppData\Local");
        Assert.AreEqual(Path.GetFullPath(@"C:\temp\ws-data"), resolved);
    }
}
