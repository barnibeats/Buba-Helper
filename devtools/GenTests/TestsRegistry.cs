// Свои записи реестра должны доходить до реестра без искажений. Проверка настоящая: сгенерированные строки выполняет
// Windows PowerShell 5.1 (он будет выполнять их и при установке) на временном ключе текущего пользователя.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using WinInstaller;

static partial class Tests
{
    static void RunPs51(IEnumerable<string> lines)
    {
        string file = Path.Combine(Path.GetTempPath(), "buba-regtest-" + Guid.NewGuid().ToString("N") + ".ps1");
        try
        {
            File.WriteAllText(file, string.Join("\r\n", lines), new UTF8Encoding(true));
            using (Process p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + file + "\"") { UseShellExecute = false, CreateNoWindow = true }))
                True(p.WaitForExit(60000), "PowerShell не завершился");
        }
        finally { File.Delete(file); }
    }

    [Test]
    static void Reg_NoSoundsClearsCurrentSoundsOnly()
    {
        // Те же строки, что выполняются при установке, но на временном ключе: настоящие звуки не меняются.
        const string Sub = "Software\\BubaHelperGenSounds";
        const string Evt = "\\AppEvents\\Schemes\\Apps\\.Default\\SystemAsterisk\\";
        Out o = Gen(s => s.O("tweaks")["nosounds"] = true);
        string sid = WindowsIdentity.GetCurrent().User.Value;
        Func<string, string> pick = name => o.Script(name).Split('\n').Select(l => l.Trim()).Single(l => l.StartsWith("Get-ChildItem") && l.Contains("'.Current'"));
        string[][] runs = {
            new[] { "Tweaks.ps1", pick("Tweaks.ps1").Replace("HKU\\DefUser", "HKU\\" + sid + "\\" + Sub) },
            new[] { "UserSetup.ps1", pick("UserSetup.ps1").Replace("HKCU:\\AppEvents", "HKCU:\\" + Sub + "\\AppEvents") } };
        foreach (string[] run in runs)
        {
            try
            {
                foreach (string leaf in new[] { ".Current", ".Default" })
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Sub + Evt + leaf)) k.SetValue("", "x.wav");
                RunPs51(new[] { run[1] });
                using (RegistryKey cur = Registry.CurrentUser.OpenSubKey(Sub + Evt + ".Current"))
                    True((string)cur.GetValue("") == "", run[0] + ": звук события не очищен: " + cur.GetValue(""));
                using (RegistryKey def = Registry.CurrentUser.OpenSubKey(Sub + Evt + ".Default"))
                    True((string)def.GetValue("") == "x.wav", run[0] + ": изменён звук по умолчанию");
            }
            finally { Registry.CurrentUser.DeleteSubKeyTree(Sub, false); }
        }
    }

    [Test]
    static void Reg_CustomValuesSurvivePowerShell51()
    {
        const string Sub = "Software\\BubaHelperGenTests";
        // {имя, тип, значение}
        string[][] cases = {
            new[] { "plain", "REG_SZ", "a b c" }, new[] { "empty", "REG_SZ", "" }, new[] { "quoted", "REG_SZ", "\"C:\\Program Files\\app.exe\" /s" },
            new[] { "inner", "REG_SZ", "say \"hi\" now" }, new[] { "one", "REG_SZ", "a\"b" }, new[] { "trail", "REG_SZ", "C:\\Program Files\\" },
            new[] { "slashquote", "REG_SZ", "x\\\"y" }, new[] { "apostrophe", "REG_SZ", "it's \"it\"" }, new[] { "expand", "REG_EXPAND_SZ", "\"%SystemRoot%\\a b.exe\" \"%1\"" },
            new[] { "name \"q\" x", "REG_SZ", "v" }, new[] { "dword \"n\"", "REG_DWORD", "16" } };
        string key = "HKU\\" + WindowsIdentity.GetCurrent().User.Value + "\\" + Sub;

        Out o = Gen(s =>
        {
            foreach (string[] c in cases)
            {
                JObj r = GenState.DefaultReg();
                r["key"] = key; r["name"] = c[0]; r["type"] = c[1]; r["data"] = c[2];
                s.A("regs").Add(r);
            }
        });
        List<string> script = o.Script("Tweaks.ps1").Split('\n').ToList();
        int from = script.FindIndex(l => l.StartsWith("function RegSet")), to = script.FindIndex(from, l => l == "}");
        List<string> run = script.GetRange(from, to - from + 1);
        run.AddRange(script.Where(l => l.Contains("BubaHelperGenTests")).Select(l => l.Trim()));

        string file = Path.Combine(Path.GetTempPath(), "buba-regtest-" + Guid.NewGuid().ToString("N") + ".ps1");
        try
        {
            File.WriteAllText(file, string.Join("\r\n", run), new UTF8Encoding(true));
            using (Process p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + file + "\"") { UseShellExecute = false, CreateNoWindow = true }))
                True(p.WaitForExit(60000), "PowerShell не завершился");
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Sub))
            {
                True(k != null, "ключ не создан");
                List<string> wrong = new List<string>();
                foreach (string[] c in cases)
                {
                    object v = k.GetValue(c[0], null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    string got = v == null ? "<нет значения>" : Convert.ToString(v);
                    if (got != c[2]) wrong.Add(c[0] + ": ожидалось [" + c[2] + "], получено [" + got + "]");
                }
                True(wrong.Count == 0, string.Join("; ", wrong));
            }
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(Sub, false);
            File.Delete(file);
        }
    }
}
