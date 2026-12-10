// A. Безопасность: удаление файлов с паролями, проверка и подтверждение диска перед стиранием.
using System.Linq;
using WinInstaller;

static partial class Tests
{
    [Test] static void Safety_Secrets_RemovedAfterSetup()
    {
        Out o = Gen(s => { s.O("sys")["cleanSecrets"] = true; s.O("sys")["wifiOn"] = true; s.O("sys")["ssid"] = "net"; s.O("sys")["wifiPass"] = "12345678"; s.O("sys")["reboot"] = true; });
        string c = o.Script("Cleanup.ps1");
        Has(c, "C:\\Windows\\Panther\\unattend.xml", "Cleanup.ps1");
        Has(c, "C:\\Windows\\Panther\\Unattend\\Unattend.xml");
        Has(c, "C:\\Windows\\System32\\Sysprep\\unattend.xml");
        Has(c, "Wifi.ps1");
        // очистка идёт после всех остальных команд, но до перезагрузки
        True(o.Logon[o.Logon.Count - 2].Contains("Cleanup.ps1"), "Cleanup.ps1 должен быть предпоследней командой: " + string.Join(" | ", o.Logon));
        True(o.Logon.Last().Contains("shutdown.exe"), "перезагрузка должна остаться последней");
    }

    [Test] static void Safety_Secrets_KeepsPerUserScripts()
    {
        Out o = Gen(s => { s.O("sys")["cleanSecrets"] = true; s.O("tweaks")["nosearchbox"] = true; });
        string c = o.Script("Cleanup.ps1");
        HasNot(c, "UserSetup.ps1"); HasNot(c, "RunHidden.vbs"); HasNot(c, "HideSearch.ps1");
    }

    [Test] static void Safety_Secrets_NeedsFirstLogon()
    {
        Out o = Gen(s => { s.O("sys")["cleanSecrets"] = true; });
        True(o.Warned("автовход"), "без автовхода команды первого входа выполнятся только после ручного входа - нужно предупредить");
    }

    [Test] static void Safety_DiskCheck_WritesScriptAndRunsIt()
    {
        Out o = Gen(s => { JObj c = s.O("install").O("check"); c["on"] = true; c["notUsb"] = true; c["minGb"] = 100; c["maxGb"] = 600; c["empty"] = true; s.O("install")["diskId"] = 1; });
        True(o.Pe.Count > 5, "ожидались команды в windowsPE");
        True(o.Pe.All(p => p.Length <= 259), "команда windowsPE длиннее 259 знаков: " + o.Pe.FirstOrDefault(p => p.Length > 259));
        string all = string.Join("\n", o.Pe);
        Has(all, "X:\\diskcheck.vbs");
        Has(all, "Index=1");
        Has(all, "USB");
        Has(all, "gb ^< 100");
        Has(all, "gb ^> 600");
        True(o.Pe.Last().Contains("diskcheck.cmd"), "последней должна запускаться проверка: " + o.Pe.Last());
        Has(all, "cscript.exe //nologo X:\\diskcheck.vbs");
        Has(all, "@if errorlevel 77 exit");          // продолжать можно только после явного успеха
        Has(all, "wpeutil.exe shutdown");
        HasNot(all, "StdIn", "без подтверждения вопросов не задаём");
        True(!o.Warned("без подтверждения"), "предупреждение «без подтверждения» неуместно при проверке диска");
    }

    [Test] static void Safety_DiskConfirm_AsksAndListsEveryWipedDisk()
    {
        Out o = Gen(s => { s.O("install").O("check")["confirm"] = true; s.O("install")["dataDisk"] = true; });
        string all = string.Join("\n", o.Pe);
        Has(all, "StdIn.ReadLine");
        Has(all, "press Enter to continue");
        Has(all, "Index=0");
        Has(all, "Index=1");
        True(!o.Warned("без подтверждения"), "при подтверждении предупреждение «без подтверждения» неуместно");
    }

    [Test] static void Safety_DiskCheck_EchoEscapingIsQuoteAware()
    {
        // внутри кавычек cmd не разбирает метасимволы: ^ там остался бы в файле как есть
        True(Generator.EchoEscape("If a < 1 Then x = \"<b> & c\"") == "If a ^< 1 Then x = \"<b> & c\"", Generator.EchoEscape("If a < 1 Then x = \"<b> & c\""));
        True(Generator.EchoEscape("a & (b) | c > d ^ e") == "a ^& ^(b^) ^| c ^> d ^^ e", Generator.EchoEscape("a & (b) | c > d ^ e"));
    }

    [Test] static void Safety_DiskCheck_IgnoredForManualPartitioning()
    {
        Out o = Gen(s => { s.O("install")["diskMode"] = "manual"; s.O("install").O("check")["confirm"] = true; });
        True(o.Pe.Count == 0, "при ручной разметке проверять нечего");
    }
}
