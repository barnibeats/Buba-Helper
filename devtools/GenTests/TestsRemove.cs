// C. Удаление компонентов Windows (возможности по требованию и дополнительные компоненты), новые приложения.
using System.Linq;
using WinInstaller;

static partial class Tests
{
    [Test] static void Remove_Capabilities()
    {
        Out o = Gen(s => { s.O("bloat")["cap:Browser.InternetExplorer"] = true; s.O("bloat")["cap:Language.Speech;cap:Language.TextToSpeech"] = true; });
        string t = o.Script("Tweaks.ps1");
        Has(t, "$caps = @('Browser.InternetExplorer', 'Language.Speech', 'Language.TextToSpeech')");
        Has(t, "Remove-WindowsCapability -Online");
        HasNot(t, "Remove-AppxProvisionedPackage");   // обычные приложения не выбраны
        HasNot(t, "cap:");
    }

    [Test] static void Remove_OptionalFeatures()
    {
        Out o = Gen(s => s.O("bloat")["feat:MediaPlayback"] = true);
        string t = o.Script("Tweaks.ps1");
        Has(t, "$features = @('MediaPlayback')");
        Has(t, "Disable-WindowsOptionalFeature -Online");
        HasNot(t, "Remove-WindowsCapability");
    }

    [Test] static void Remove_NewApps()
    {
        Out o = Gen(s => { s.O("bloat")["Microsoft.Paint"] = true; s.O("bloat")["Microsoft.WindowsNotepad"] = true; s.O("bloat")["Microsoft.WindowsTerminal"] = true; }, "11");
        Has(o.Script("Tweaks.ps1"), "'Microsoft.Paint', 'Microsoft.WindowsNotepad', 'Microsoft.WindowsTerminal'");
    }

    [Test] static void Remove_OsSpecific()
    {
        Out o = Gen(s => { s.O("bloat")["cap:App.Support.QuickAssist"] = true; s.O("bloat")["Microsoft.Paint"] = true; }, "11");
        HasNot(o.AllScripts, "App.Support.QuickAssist");   // этот компонент есть только в Windows 10
        o = Gen(s => s.O("bloat")["Microsoft.Paint"] = true, "10");
        HasNot(o.AllScripts, "Microsoft.Paint");
    }

    [Test] static void Remove_PresetsDoNotTakeExtraItems()
    {
        JObj s = GenState.Defaults();
        GenPresets.Apply("kiosk", s);
        True(!s.O("bloat").Keys.Any(k => k.StartsWith("cap:") || k.StartsWith("feat:") || k == "Microsoft.Paint" || k == "Microsoft.WindowsTerminal"), "набор «Киоск» не должен удалять новые компоненты");
    }
}
