using PentaGrammata.Presentation;
using PentaGrammata.ViewModels;
using PentaGrammata.Views;

namespace PentaGrammata.Tests.Headless;

public sealed partial class UserJourneyScenarios
{
    // The headless platform has no PDF viewer, so the menu items end in the dialog that names the file.
    [TestMethod]
    [DataRow("User guide (_English)", UserGuideLanguage.English)]
    [DataRow("Felhasználói kézikönyv (_magyar)", UserGuideLanguage.Hungarian)]
    public Task UserWithoutPdfViewerIsToldWhereTheGuideIs(string caption, UserGuideLanguage language) => Run(async app =>
    {
        app.Menu(caption);
        var info = await app.Dialog<InfoDialog>();
        Assert.AreEqual("User guide", info.Title);
        var path = ((InfoDialogViewModel)info.DataContext!).DetailMessage;
        Assert.IsTrue(File.Exists(path), path);
        StringAssert.Contains(path, language == UserGuideLanguage.English ? "-en.pdf" : "-hu.pdf");
        ScenarioDesktop.Click(info, "OK");
        await ScenarioDesktop.Until(() => !app.ViewModel.OpenUserGuideCommand.IsRunning, "dismiss the user guide message");
    });
}
