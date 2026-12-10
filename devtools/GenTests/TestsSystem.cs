// B. Системные твики, своя политика паролей и блокировки.
using System.Linq;
using WinInstaller;

static partial class Tests
{
    // твик → что обязано оказаться в Tweaks.ps1
    static readonly string[][] SystemTweaks = {
        new[] { "smartappctl", "VerifiedAndReputablePolicyState" }, new[] { "nosysrestore", "DisableSR" }, new[] { "nohvci", "HypervisorEnforcedCodeIntegrity" },
        new[] { "nowpbt", "DisableWpbtExecution" }, new[] { "noarso", "DisableAutomaticRestartSignOn" }, new[] { "nodevapps", "PreventDeviceMetadataFromNetwork" },
        new[] { "nolastaccess", "disableLastAccess 1" }, new[] { "psscripts", "RemoteSigned" }, new[] { "auditproc", "0CCE922B-69AE-11D9-BED3-505054503030" },
        new[] { "auditcmdline", "ProcessCreationIncludeCmdLine_Enabled" }, new[] { "nosounds", "DisableStartupSound" }, new[] { "nomouseprecision", "MouseThreshold2" },
        new[] { "delwinold", "Windows.old" }, new[] { "edgeuninstall", "IntegratedServicesRegionPolicySet.json" }, new[] { "hardenacl", "*S-1-5-11" },
        new[] { "endtask", "TaskbarEndTask" }, new[] { "superhidden", "ShowSuperHidden" }, new[] { "noinfotip", "ShowInfoTip" }, new[] { "no8dot3", "disable8dot3 1" } };

    [Test] static void System_EveryTweakExistsAndWritesItsSetting()
    {
        foreach (string[] t in SystemTweaks)
        {
            True(Cat.TwIndex.ContainsKey(t[0]), "нет твика " + t[0]);
            Out o = Gen(s => s.O("tweaks")[t[0]] = true, "11");
            Has(o.Script("Tweaks.ps1"), t[1], t[0]);
        }
    }

    [Test] static void System_PerUserTweaksLoadDefaultHive()
    {
        foreach (string id in new[] { "nosounds", "nomouseprecision", "superhidden", "noinfotip", "endtask" })
        {
            Out o = Gen(s => s.O("tweaks")[id] = true, "11");
            Has(o.Script("Tweaks.ps1"), "reg.exe load HKU\\DefUser", id);
        }
    }

    [Test] static void System_Win11OnlyTweakIgnoredOnWin10()
    {
        Out o = Gen(s => s.O("tweaks")["smartappctl"] = true, "10");
        HasNot(o.AllScripts, "VerifiedAndReputablePolicyState");
    }

    [Test] static void System_JunctionsDeletedAtFirstLogon()
    {
        Out o = Gen(s => s.O("tweaks")["nojunctions"] = true);
        Has(o.Script("DeleteJunctions.ps1"), "Junction", "DeleteJunctions.ps1");
        True(o.Logon.Any(c => c.Contains("DeleteJunctions.ps1")), "нет команды первого входа для удаления точек соединения");
    }

    [Test] static void System_PasswordPolicy()
    {
        Out o = Gen(s => { s.O("policy")["pwdDays"] = 90; s.O("policy")["lockCustom"] = true; s.O("policy")["lockTries"] = 5; s.O("policy")["lockWindow"] = 15; s.O("policy")["lockTime"] = 20; });
        string t = o.Script("Tweaks.ps1");
        Has(t, "net.exe accounts /maxpwage:90");
        Has(t, "net.exe accounts /lockoutthreshold:5 /lockoutwindow:15 /lockoutduration:20");
    }

    [Test] static void System_PasswordPolicy_Conflicts()
    {
        Out o = Gen(s => { s.O("policy")["pwdDays"] = 90; s.O("policy")["lockCustom"] = true; s.O("policy")["lockWindow"] = 30; s.O("policy")["lockTime"] = 10; s.O("tweaks")["pwdexp"] = true; s.O("tweaks")["nolockout"] = true; });
        True(o.Warned("Срок действия паролей"), "конфликт со сроком паролей");
        True(o.Warned("блокировк"), "конфликт с отключённой блокировкой");
        Has(o.Script("Tweaks.ps1"), "/lockoutduration:30");   // длительность не может быть меньше окна подсчёта
    }
}
