// Группа F: сведения OEM, инструменты гостевых ОС, AppLocker, свои фрагменты XML, скрипты для пользователей и файлы .reg/.vbs.
using System;
using System.Collections.Generic;
using System.Linq;
using WinInstaller;

static partial class Tests
{
    static JObj Cmd(string phase, string kind, string body)
    {
        JObj c = GenState.DefaultCmd();
        c["desc"] = phase + " " + kind; c["phase"] = phase; c["kind"] = kind; c["body"] = body;
        return c;
    }

    static void AddCmds(JObj s, params JObj[] cmds) { s["cmds"] = new List<object>(cmds); }

    static void AddXml(JObj s, string pass, string component, string xml)
    {
        JObj p = GenState.DefaultXmlPart();
        p["pass"] = pass; p["component"] = component; p["xml"] = xml;
        s.A("xmlparts").Add(p);
    }

    [Test]
    static void Adv_OemInformation()
    {
        Out o = Gen(s =>
        {
            s.O("oem")["maker"] = "ООО \"Ромашка\""; s.O("oem")["model"] = "IoT-1"; s.O("oem")["url"] = "https://example.com";
            s.O("oem")["phone"] = "+7 000"; s.O("oem")["hours"] = "9-18"; s.O("oem")["logo"] = "C:\\Script\\logo.bmp";
        });
        string t = o.Script("Tweaks.ps1");
        Has(t, "CurrentVersion\\OEMInformation");
        Has(t, "-Name 'Manufacturer' -Value 'ООО \"Ромашка\"'");   // кавычки не через reg.exe
        Has(t, "-Name 'Model' -Value 'IoT-1'");
        Has(t, "-Name 'SupportURL' -Value 'https://example.com'");
        Has(t, "-Name 'SupportPhone'"); Has(t, "-Name 'SupportHours'");
        Has(t, "-Name 'Logo' -Value 'C:\\Script\\logo.bmp'");
        True(Gen(s => s.O("oem")["logo"] = "logo.png").Warned("OEM"), "нет предупреждения о пути к логотипу");
        HasNot(Gen().AllScripts, "OEMInformation");
    }

    [Test]
    static void Adv_VmGuestTools()
    {
        Out o = Gen(s => { s.O("vm")["vbox"] = true; s.O("vm")["vmware"] = true; s.O("vm")["virtio"] = true; s.O("vm")["parallels"] = true; });
        string t = o.Script("VmTools.ps1");
        True(t != null, "нет VmTools.ps1");
        Has(t, "VBoxWindowsAdditions.exe"); Has(t, "'/with_wddm', '/S'"); Has(t, "add-trusted-publisher");
        Has(t, "VMware Tools"); Has(t, "/s /v /qn REBOOT=R");
        Has(t, "virtio-win-guest-tools.exe"); Has(t, "'/passive', '/norestart'");
        Has(t, "PTAgent.exe"); Has(t, "/install_silent");
        True(o.Logon.Any(c => c.Contains("VmTools.ps1")), "VmTools.ps1 не запускается");
        string only = Gen(s => s.O("vm")["virtio"] = true).Script("VmTools.ps1");
        Has(only, "virtio-win-guest-tools.exe"); HasNot(only, "VBoxWindowsAdditions"); HasNot(only, "PTAgent");
        True(Gen().Script("VmTools.ps1") == null, "лишний VmTools.ps1");
    }

    [Test]
    static void Adv_AppLocker()
    {
        const string policy = "<AppLockerPolicy Version=\"1\">\n  <RuleCollection Type=\"Exe\" EnforcementMode=\"AuditOnly\" />\n</AppLockerPolicy>";
        Out o = Gen(s => s["applocker"] = policy);
        True(o.Script("AppLocker.xml") == policy, "AppLocker.xml не вшит");
        Has(o.Script("Tweaks.ps1"), "Set-AppLockerPolicy -XmlPolicy 'C:\\Windows\\Setup\\Scripts\\AppLocker.xml'");
        Has(o.Script("Tweaks.ps1"), "Services\\AppIDSvc' 'Start' REG_DWORD '2'");
        Out bad = Gen(s => s["applocker"] = "<Other/>");
        True(bad.Warned("AppLocker") && bad.Script("AppLocker.xml") == null, "чужой XML принят за политику");
    }

    [Test]
    static void Adv_CustomXmlMergedIntoComponent()
    {
        Out o = Gen(s =>
        {
            AddXml(s, "specialize", "Microsoft-Windows-Shell-Setup", "<CopyProfile>true</CopyProfile>");
            AddXml(s, "oobeSystem", "Microsoft-Windows-Shell-Setup", "<Display>\n  <HorizontalResolution>1920</HorizontalResolution>\n</Display>");
        });
        True(o.All("//u:settings[@pass='specialize']/u:component[@name='Microsoft-Windows-Shell-Setup']").Count == 1, "компонент задвоился");
        True(o.Text("//u:settings[@pass='specialize']//u:CopyProfile") == "true", "CopyProfile не добавлен");
        True(o.Text("//u:settings[@pass='oobeSystem']//u:Display/u:HorizontalResolution") == "1920", "вложенный фрагмент не добавлен");
    }

    [Test]
    static void Adv_CustomXmlNewComponentAndPass()
    {
        Out o = Gen(s =>
        {
            AddXml(s, "specialize", "Microsoft-Windows-TerminalServices-LocalSessionManager", "<fDenyTSConnections>false</fDenyTSConnections>");
            AddXml(s, "auditSystem", "Microsoft-Windows-PnpCustomizationsNonWinPE", "<DriverPaths><PathAndCredentials wcm:action=\"add\" wcm:keyValue=\"1\"><Path>D:\\drv</Path></PathAndCredentials></DriverPaths>");
        });
        True(o.Text("//u:settings[@pass='specialize']/u:component[@name='Microsoft-Windows-TerminalServices-LocalSessionManager']/u:fDenyTSConnections") == "false", "новый компонент не создан");
        True(o.Text("//u:settings[@pass='auditSystem']//u:Path") == "D:\\drv", "новый проход не создан");
    }

    [Test]
    static void Adv_CustomXmlRejected()
    {
        Out o = Gen(s => AddXml(s, "specialize", "Microsoft-Windows-Shell-Setup", "<Oops>"));
        True(o.Warned("XML"), "нет предупреждения о сломанном XML");
        o = Gen(s => AddXml(s, "specialize", "Microsoft-Windows-Shell-Setup", "<ComputerName>X</ComputerName>"));
        True(o.Warned("ComputerName"), "нет предупреждения о повторе элемента");
        True(o.All("//u:settings[@pass='specialize']//u:ComputerName").Count == 1, "элемент задвоился");
        o = Gen(s => AddXml(s, "specialize", "Shell Setup\"", "<A/>"));
        True(o.Warned("компонент"), "нет предупреждения об имени компонента");
    }

    [Test]
    static void Adv_DefaultUserScripts()
    {
        Out o = Gen(s => AddCmds(s, Cmd("defaultuser", "ps", "Set-ItemProperty x"),
            Cmd("defaultuser", "reg", "[HKEY_CURRENT_USER\\Software\\Test]\n\"a\"=dword:00000001"),
            Cmd("defaultuser", "cmd", "echo hi")));
        string t = o.Script("Tweaks.ps1");
        Has(t, "reg.exe load HKU\\DefUser");
        Has(t, "& 'C:\\Windows\\Setup\\Scripts\\custom_1.ps1'");
        Has(t, "& 'C:\\Windows\\Setup\\Scripts\\custom_2.ps1'");
        Has(t, "cmd.exe /c 'C:\\Windows\\Setup\\Scripts\\custom_3.cmd'");
        True(t.IndexOf("reg.exe load") < t.IndexOf("custom_1.ps1") && t.IndexOf("custom_3.cmd") < t.IndexOf("reg.exe unload"), "скрипты должны выполняться при загруженном кусте");
        string reg = o.Script("custom_2.reg");
        True(reg.StartsWith("Windows Registry Editor Version 5.00"), "нет заголовка .reg");
        Has(reg, "[HKEY_USERS\\DefUser\\Software\\Test]");
        True(!o.Logon.Any(c => c.Contains("custom_")), "лишняя команда первого входа");
    }

    [Test]
    static void Adv_PerUserScripts()
    {
        Out o = Gen(s => AddCmds(s, Cmd("useronce", "ps", "Write-Output 1"), Cmd("useronce", "vbs", "WScript.Echo 1")));
        string u = o.Script("UserSetup.ps1");
        True(u != null, "нет UserSetup.ps1");
        Has(u, "& 'C:\\Windows\\Setup\\Scripts\\user_1.ps1'");
        Has(u, "& 'C:\\Windows\\Setup\\Scripts\\user_2.ps1'");
        Has(o.Script("user_2.ps1"), "cscript.exe //nologo $dst");
        Has(o.Script("Tweaks.ps1"), "Active Setup");
        True(o.Script("user_2.vbs") == "WScript.Echo 1", "нет user_2.vbs");
    }

    [Test]
    static void Adv_RegAndVbsCommands()
    {
        Out o = Gen(s => AddCmds(s, Cmd("specialize", "reg", "Windows Registry Editor Version 5.00\n[HKEY_LOCAL_MACHINE\\SOFTWARE\\Test]\n\"a\"=\"б\""),
            Cmd("firstlogon", "vbs", "WScript.Echo 1")));
        string w = o.Script("custom_1.ps1");
        // скрипты извлекаются в UTF-8, а reg.exe и wscript его не понимают - перед запуском нужна копия в UTF-16
        Has(w, "Get-Content -LiteralPath $src -Encoding UTF8 | Set-Content -LiteralPath $dst -Encoding Unicode");
        Has(w, "reg.exe import $dst");
        Has(o.Script("custom_2.ps1"), "cscript.exe //nologo $dst");
        True(o.Logon.Any(c => c.Contains("custom_2.ps1")), "vbs не запускается");
        True(o.All("//u:settings[@pass='specialize']//u:Path").Any(n => n.InnerText.Contains("custom_1.ps1")), "reg не запускается");
        True(!o.Script("custom_1.reg").Contains("Version 5.00\nWindows"), "заголовок задвоен");
    }

    [Test]
    static void Adv_RestartExplorer()
    {
        Out o = Gen(s => s.O("sys")["restartExplorer"] = true);
        True(o.Logon.Any(c => c.StartsWith("cmd.exe /c start ") && c.Contains("RestartExplorer.ps1")), "перезапуск Проводника не вынесен в отдельный процесс");
        True(!Gen(s => { s.O("sys")["restartExplorer"] = true; s.O("sys")["reboot"] = true; }).Logon.Any(c => c.Contains("explorer")), "перезапуск перед перезагрузкой не нужен");
    }
}
