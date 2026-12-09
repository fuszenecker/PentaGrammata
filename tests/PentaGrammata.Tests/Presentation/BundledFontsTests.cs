using PentaGrammata.Presentation;

namespace PentaGrammata.Tests.Presentation;

[TestClass]
public sealed class BundledFontsTests
{
    [TestMethod]
    public void WithSystemFonts_AddsTheBundledFontsSortedOnce()
    {
        var fonts = BundledFonts.WithSystemFonts(["Noto Sans", "dm mono", "Cascadia Mono"]);

        CollectionAssert.AreEqual(new[] { "Cascadia Mono", "dm mono", "Noto Sans" }, fonts.ToArray());
    }

    [TestMethod]
    public void WithSystemFonts_OffersDmMonoWhenTheSystemLacksIt()
    {
        CollectionAssert.Contains(BundledFonts.WithSystemFonts(["Noto Sans"]).ToArray(), BundledFonts.DmMono);
    }

    [TestMethod]
    public void Resolve_TakesDmMonoFromTheAssets()
    {
        Assert.AreEqual("/Assets/Fonts", BundledFonts.Resolve(" dm mono ").Key!.Source.AbsolutePath.TrimEnd('/'));
        Assert.IsNull(BundledFonts.Resolve("Noto Sans").Key);
    }
}
