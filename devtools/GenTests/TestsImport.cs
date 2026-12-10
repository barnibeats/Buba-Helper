// Импорт готового autounattend.xml в настройки генератора: свой файл (туда и обратно) и чужой.
using System;
using System.Collections.Generic;
using System.Linq;
using WinInstaller;

static partial class Tests
{
    static JObj Import(string xml, List<string> notes)
    {
        JObj r = GenImport.Import(xml, notes);
        True(r != null, "файл не распознан: " + string.Join("; ", notes));
        List<string> problems = new List<string>();
        GenState.Sanitize(r, problems);
        True(problems.Count == 0, "импорт дал неверные настройки: " + string.Join("; ", problems));
        return r;
    }

    /// <summary>Значения перечисленных ключей «раздел.ключ» должны совпасть.</summary>
    static void Same(JObj expected, JObj actual, params string[] paths)
    {
        foreach (string path in paths)
        {
            string[] p = path.Split('.');
            JObj e = expected, a = actual;
            for (int i = 0; i < p.Length - 1; i++) { e = e.O(p[i]); a = a.O(p[i]); }
            string k = p[p.Length - 1];
            string x = Str(e[k]), y = Str(a[k]);
            True(x == y, path + ": было «" + x + "», стало «" + y + "»");
        }
    }

    static string Str(object v)
    {
        System.Collections.IEnumerable l = v as System.Collections.IEnumerable;
        if (v is string || l == null) return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        return "[" + string.Join(",", l.Cast<object>().Select(Str)) + "]";
    }

    static JObj User(string name, string pass, string group, string display = "")
    {
        JObj u = GenState.DefaultUser();
        u["name"] = name; u["pass"] = pass; u["group"] = group; u["display"] = display; u["desc"] = display.Length > 0 ? "описание" : "";
        return u;
    }

    static void RoundTripBasics(JObj s)
    {
        s.O("locale")["ui"] = "en-US"; s.O("locale")["tz"] = "FLE Standard Time";
        s.O("locale")["kbd"] = new List<object> { "0409:00000409", "0419:00000419" }; s.O("locale")["kbdDefault"] = "0419:00000419";
        s.O("sys")["name"] = "PC-1"; s.O("sys")["owner"] = "Владелец"; s.O("sys")["org"] = "Отдел \"А\" & Ко";
        s.O("sys")["hideOEM"] = false; s.O("sys")["express"] = false; s.O("sys")["netLoc"] = "Home"; s.O("sys")["reboot"] = true;
        s.O("install")["edition"] = "Enterprise"; s.O("install").O("bypass")["tpm"] = true; s.O("install").O("bypass")["ram"] = true;
        s.O("install")["diskId"] = 1; s.O("install")["winSize"] = 80000; s.O("install")["dataPart"] = true; s.O("install")["dataLabel"] = "Архив"; s.O("install")["recoverySize"] = 900;
        s["users"] = new List<object> { User("Admin", "Пароль-1", "Administrators", "Главный"), User("Kassa", "", "Users") };
        s.O("autologon")["on"] = true; s.O("autologon")["user"] = 0; s.O("autologon")["count"] = 3;
        s.O("admin")["enable"] = true; s.O("admin")["pass"] = "Adm1n";
        s["obfuscate"] = true;
    }

    [Test]
    static void Import_RoundTripOwnFile()
    {
        JObj src = St(RoundTripBasics, "11");
        List<string> notes = new List<string>();
        JObj r = Import(new Out(src).R.Xml, notes);
        Same(src, r, "os", "arch", "mode", "locale.ui", "locale.user", "locale.system", "locale.tz", "locale.kbd", "locale.kbdDefault",
            "sys.name", "sys.owner", "sys.org", "sys.hideEula", "sys.hideOEM", "sys.hideOnline", "sys.express", "sys.netLoc", "sys.reboot", "sys.netMode", "sys.workgroup",
            "install.editionMode", "install.edition", "install.bypass.tpm", "install.bypass.ram", "install.bypass.sb",
            "install.diskMode", "install.diskId", "install.winSize", "install.dataPart", "install.dataLabel", "install.recovery", "install.recoverySize", "install.efiSize",
            "autologon.on", "autologon.user", "autologon.count", "autologon.always", "admin.enable", "admin.pass");
        List<JObj> users = r.Objs("users");
        True(users.Count == 2, "пользователей " + users.Count);
        for (int i = 0; i < 2; i++)
            foreach (string k in new[] { "name", "pass", "group", "display", "desc" })
                True(users[i].S(k) == src.Objs("users")[i].S(k), "пользователь " + i + ", " + k + ": «" + users[i].S(k) + "»");
        True(r.Objs("cmds").Count == 0, "служебные команды попали в «свои команды»: " + string.Join("; ", r.Objs("cmds").Select(c => c.S("body"))));
        True(r.O("tweaks").Keys.All(k => !r.O("tweaks").B(k)), "твики не должны включаться сами");
        True(notes.Any(n => n.Contains("Сохранить настройки")), "нет замечания о настройках, которые из файла не восстановить");
    }

    [Test]
    static void Import_OwnCustomScripts()
    {
        JObj src = St(s => AddCmds(s, Cmd("specialize", "ps", "Write-Output 1\nWrite-Output 2"), Cmd("firstlogon", "cmd", "echo a\necho b"),
            Cmd("firstlogon", "reg", "Windows Registry Editor Version 5.00\n[HKEY_LOCAL_MACHINE\\SOFTWARE\\T]"), Cmd("firstlogon", "exe", "notepad.exe /s")));
        JObj r = Import(new Out(src).R.Xml, new List<string>());
        List<JObj> a = r.Objs("cmds"), e = src.Objs("cmds");
        True(a.Count == 4, "команд " + a.Count);
        for (int i = 0; i < 4; i++)
            foreach (string k in new[] { "desc", "phase", "kind", "body" })
                True(a[i].S(k) == e[i].S(k), "команда " + i + ", " + k + ": «" + a[i].S(k) + "»");
    }

    [Test]
    static void Import_DomainManualDiskAndImageName()
    {
        JObj src = St(s =>
        {
            s.O("sys")["netMode"] = "domain"; s.O("sys")["domain"] = "corp.local"; s.O("sys")["domUser"] = "join"; s.O("sys")["domPass"] = "p@ss"; s.O("sys")["domOU"] = "OU=PC,DC=corp,DC=local";
            s.O("install")["diskMode"] = "manual"; s.O("install")["editionMode"] = "custom"; s.O("install")["key"] = "AAAAA-BBBBB-CCCCC-DDDDD-EEEEE";
        });
        JObj r = Import(new Out(src).R.Xml, new List<string>());
        Same(src, r, "sys.netMode", "sys.domain", "sys.domUser", "sys.domPass", "sys.domOU", "install.diskMode", "install.editionMode", "install.key");
        src = St(s => { s.O("install")["editionMode"] = "name"; s.O("install")["imageName"] = "Windows 10 Pro"; s.O("install")["diskMode"] = "bios"; s.O("install")["compact"] = true; s.O("install")["recovery"] = false; });
        r = Import(new Out(src).R.Xml, new List<string>());
        Same(src, r, "install.editionMode", "install.imageName", "install.diskMode", "install.compact", "install.recovery");
    }

    const string Foreign = @"<?xml version=""1.0"" encoding=""utf-8""?>
<unattend xmlns=""urn:schemas-microsoft-com:unattend"" xmlns:wcm=""http://schemas.microsoft.com/WMIConfig/2002/State"">
  <settings pass=""specialize"">
    <component name=""Microsoft-Windows-Shell-Setup"" processorArchitecture=""arm64"">
      <ComputerName>*</ComputerName>
      <TimeZone>UTC</TimeZone>
      <Themes><UWPAppsUseLightTheme>false</UWPAppsUseLightTheme></Themes>
    </component>
    <component name=""Microsoft-Windows-Deployment"" processorArchitecture=""arm64"">
      <RunSynchronous>
        <RunSynchronousCommand wcm:action=""add""><Order>1</Order><Path>cmd.exe /c echo spec</Path></RunSynchronousCommand>
      </RunSynchronous>
    </component>
    <component name=""Microsoft-Windows-TerminalServices-LocalSessionManager"" processorArchitecture=""arm64"">
      <fDenyTSConnections>false</fDenyTSConnections>
    </component>
  </settings>
  <settings pass=""oobeSystem"">
    <component name=""Microsoft-Windows-Shell-Setup"" processorArchitecture=""arm64"">
      <UserAccounts><LocalAccounts><LocalAccount wcm:action=""add""><Name>bob</Name><Group>Users</Group><Password><Value>qwerty</Value><PlainText>true</PlainText></Password></LocalAccount></LocalAccounts></UserAccounts>
      <FirstLogonCommands><SynchronousCommand wcm:action=""add""><Order>1</Order><CommandLine>cmd.exe /c echo hi</CommandLine><Description>Привет</Description></SynchronousCommand></FirstLogonCommands>
    </component>
  </settings>
</unattend>";

    [Test]
    static void Import_ForeignFile()
    {
        List<string> notes = new List<string>();
        JObj r = Import(Foreign, notes);
        True(r.S("arch") == "arm64" && r.O("locale").S("tz") == "UTC" && r.O("sys").S("name") == "", "основное не разобрано");
        True(r.O("install").S("diskMode") == "manual", "без windowsPE разметка не задана");
        True(!r.O("sys").B("hideEula") && !r.O("sys").B("express"), "того, чего в файле нет, быть не должно");
        List<JObj> u = r.Objs("users");
        True(u.Count == 1 && u[0].S("name") == "bob" && u[0].S("pass") == "qwerty" && u[0].S("group") == "Users", "пользователь не разобран");
        List<JObj> c = r.Objs("cmds");
        True(c.Count == 2 && c[0].S("phase") == "specialize" && c[0].S("body") == "cmd.exe /c echo spec" && c[0].S("kind") == "exe"
             && c[1].S("phase") == "firstlogon" && c[1].S("desc") == "Привет", "команды не разобраны");
        List<JObj> x = r.Objs("xmlparts");
        True(x.Count == 2, "незнакомое должно стать своими фрагментами XML, их " + x.Count);
        True(x.Any(p => p.S("component").EndsWith("LocalSessionManager") && p.S("xml").Contains("<fDenyTSConnections>false</fDenyTSConnections>")), "нет фрагмента службы терминалов");
        True(x.Any(p => p.S("component") == "Microsoft-Windows-Shell-Setup" && p.S("xml").Contains("<UWPAppsUseLightTheme>")), "нет фрагмента темы");
        True(x.All(p => !p.S("xml").Contains("xmlns=")), "лишние объявления пространств имён");
        True(notes.Count > 0, "нет замечаний");
        // импортированное снова даёт рабочий файл
        Out o = new Out(r);
        True(o.Text("//u:settings[@pass='specialize']//u:fDenyTSConnections") == "false", "фрагмент не попал в новый файл");
    }

    [Test]
    static void Import_RejectsOtherFiles()
    {
        foreach (string bad in new[] { "", "не xml", "<a/>" })
        {
            List<string> notes = new List<string>();
            True(GenImport.Import(bad, notes) == null && notes.Count > 0, "принят посторонний файл: " + bad);
        }
    }
}
