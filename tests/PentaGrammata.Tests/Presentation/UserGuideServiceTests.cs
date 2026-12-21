using System.Text;
using NSubstitute;
using PentaGrammata.Presentation;

namespace PentaGrammata.Tests.Presentation;

[TestClass]
public sealed class UserGuideServiceTests
{
    // The guides are copied from docs/pdf by the build; a renamed PDF must not leave a dead menu item.
    [TestMethod]
    [DataRow(UserGuideLanguage.English)]
    [DataRow(UserGuideLanguage.Hungarian)]
    public void GetPath_EveryLanguage_IsAPdfNextToTheApplication(UserGuideLanguage language)
    {
        var path = new UserGuideService(Substitute.For<IWindowContext>()).GetPath(language);

        Assert.IsTrue(File.Exists(path), path);
        Assert.AreEqual("%PDF-", Encoding.ASCII.GetString(File.ReadAllBytes(path), 0, 5));
    }
}
