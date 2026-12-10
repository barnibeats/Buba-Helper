// Файл настроек, в котором включено всё сразу, - для проверки вшитых скриптов парсером PowerShell (devtools\check-gen.ps1):
//   dotnet run --project devtools\GenTests -- all <10|11> <файл.json>
using System.Collections.Generic;
using System.IO;
using System.Text;
using WinInstaller;

static class AllOptions
{
    public static int Run(string os, string path)
    {
        JObj s = GenState.Defaults();
        s["os"] = os;
        foreach (TwGroup g in Cat.Tweaks) foreach (Tw t in g.Items) s.O("tweaks")[t.Id] = true;
        foreach (string[] f in Cat.Features) s.O("tweaks")["ft_" + f[0]] = true;
        foreach (BloatItem b in Cat.Bloat) s.O("bloat")[b.Id] = true;
        foreach (Pkg p in Cat.Packages) s.O("apps").O("pkgs")[p.Id] = true;

        Set(s, "locale", "geo", "203");
        Set(s, "install", "editionMode", "name", "imageName", "Windows " + os + " Pro", "compact", true, "noWinRE", true, "configSet", true, "alsoX86", false, "alsoArm64", true);
        JObj check = s.O("install").O("check");
        check["on"] = true; check["confirm"] = true; check["empty"] = true; check["minGb"] = 30; check["maxGb"] = 2000;
        foreach (string k in new[] { "tpm", "sb", "ram", "cpu", "storage" }) s.O("install").O("bypass")[k] = true;
        Set(s, "sys", "cleanSecrets", true, "noNet", true, "expressAll", true, "narrator", true, "hidePs", true, "restartExplorer", true,
            "nameMode", "serial", "namePrefix", "PC-", "wifiOn", true, "ssid", "Net \"1\"", "wifiPass", "pa'ss-word", "wifiAuth", "WPA3SAE", "wifiHidden", true);
        Set(s, "paging", "mode", "custom");
        Set(s, "policy", "pwdDays", 30, "lockCustom", true);
        Set(s, "oem", "maker", "ООО \"Ромашка\"", "model", "IoT-1", "url", "https://example.com", "phone", "+7 000", "hours", "9-18", "logo", "C:\\Script\\logo.bmp");
        Set(s, "vm", "vbox", true, "vmware", true, "virtio", true, "parallels", true);
        s["applocker"] = "<AppLockerPolicy Version=\"1\">\n  <RuleCollection Type=\"Exe\" EnforcementMode=\"AuditOnly\" />\n</AppLockerPolicy>";
        Set(s, "ui", "search", "icon", "pins", "empty", "startPins", os == "11" ? "empty" : "default", "tiles", os == "10" ? "empty" : "default",
            "effects", "custom", "icons", "custom", "folders", os == "11" ? "custom" : "default", "colors", true, "accent", "#C04020",
            "wallColor", "#102030", "lockImage", "C:\\Script\\lock.jpg", "keys", true, "capsIgnore", true, "sticky", true, "stickyHotkey", true);
        s.O("ui").O("iconSet")["thispc"] = true; s.O("ui").O("folderSet")["settings"] = true;
        Set(s, "wall", "on", false);
        Set(s, "remote", "rdp", true, "winrm", true, "ping", true, "fps", true, "discovery", true);
        Set(s, "def", "mode", "off", "exclPaths", "C:\\Tools", "exclExt", "log", "exclProc", "app.exe");
        s["aclPaths"] = "C:\\Tools";
        Set(s, "admin", "enable", true, "pass", "Adm1n-pass");
        Set(s, "autologon", "on", true);
        s.Objs("users")[0]["pass"] = "User-pass1";
        Set(s, "act", "mode", "kms", "kmsHost", "kms.example.com", "custom", true, "key", "AAAAA-BBBBB-CCCCC-DDDDD-EEEEE");

        List<object> cmds = new List<object>();
        foreach (string phase in new[] { "specialize", "firstlogon", "defaultuser", "useronce" })
            foreach (string kind in new[] { "ps", "cmd", "exe", "reg", "vbs" })
            {
                JObj c = GenState.DefaultCmd();
                c["desc"] = phase + " " + kind; c["phase"] = phase; c["kind"] = kind;
                c["body"] = kind == "ps" ? "Write-Output 'a'\nWrite-Output 'b'" : kind == "cmd" ? "echo a\necho b" : kind == "exe" ? "cmd.exe /c ver"
                    : kind == "reg" ? "[HKEY_CURRENT_USER\\Software\\BubaTest]\n\"" + phase + "\"=\"значение\"" : "WScript.Echo \"vbs\"";
                cmds.Add(c);
            }
        s["cmds"] = cmds;
        JObj x = GenState.DefaultXmlPart();
        x["xml"] = "<Display><ColorDepth>32</ColorDepth></Display>"; x["pass"] = "oobeSystem";
        s["xmlparts"] = new List<object> { x };

        List<string> problems = new List<string>();
        JObj r = GenState.Sanitize(s, problems);
        File.WriteAllText(path, Json.Stringify(r), new UTF8Encoding(false));
        return 0;
    }

    static void Set(JObj s, string section, params object[] kv)
    {
        for (int i = 0; i < kv.Length; i += 2) s.O(section)[(string)kv[i]] = kv[i + 1];
    }
}
