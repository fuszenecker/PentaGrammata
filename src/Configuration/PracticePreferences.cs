using Promptuarium.Serializer;

namespace PentaGrammata.Configuration;

[PromptuariumComment("How the main window shows the copy and the sent text")]
public sealed class PracticePreferences
{
    [PromptuariumComment("The font of the text box the received characters are typed into")]
    public string ReceivedTextFontFamily { get; set; } = "Cascadia Mono";
    [PromptuariumComment("The font size of the received text box, in points")]
    public double ReceivedTextFontSize { get; set; } = 20.0;
    [PromptuariumComment("Whether the sent text is shown after a session")]
    public bool RevealSentTextAfterPractice { get; set; } = true;
    [PromptuariumComment("Whether the revealed sent text is shown in lowercase")]
    public bool RevealSentTextInLowercase { get; set; } = false;

    public PracticePreferences Clone() => (PracticePreferences)MemberwiseClone();
}
