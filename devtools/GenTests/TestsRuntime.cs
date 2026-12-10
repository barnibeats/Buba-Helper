// Проверки поведения: сгенерированные скрипты выполняются настоящим Windows PowerShell 5.1,
// но пути в них заменены на временную папку. Систему эти проверки не меняют.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

static partial class Tests
{
    const string EdgeGuid = "{1bca278a-5d11-4acf-ad2f-f9ab6d7f93a6}";

    static void Cmd(string line)
    {
        using (Process p = Process.Start(new ProcessStartInfo("cmd.exe", "/s /c \"" + line + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
        {
            p.StandardOutput.ReadToEnd();
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            True(p.ExitCode == 0, line + " -> " + p.ExitCode + " " + err);
        }
    }

    static string TempDir()
    {
        string d = Path.Combine(Path.GetTempPath(), "buba-run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    static string[] EdgeLines(string policyFile)
    {
        string tweaks = Gen(s => s.O("tweaks")["edgeuninstall"] = true).Script("Tweaks.ps1").Replace("\r", "");
        int from = tweaks.IndexOf("# Разрешить удаление Microsoft Edge", StringComparison.Ordinal);
        int to = tweaks.IndexOf("\n\n", from, StringComparison.Ordinal);
        string block = tweaks.Substring(from, to - from);
        const string real = "\"$env:SystemRoot\\System32\\IntegratedServicesRegionPolicySet.json\"";
        True(block.Contains(real), "не найден путь к файлу политик");
        return new[] { block.Replace(real, "'" + policyFile + "'") };
    }

    [Test]
    static void Run_EdgeTweakDoesNotCreateMissingPolicyFile()
    {
        string dir = TempDir(), file = Path.Combine(dir, "policy.json");
        try
        {
            RunPs51(EdgeLines(file));
            True(!File.Exists(file), "создан файл, которого не было");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    static void Run_EdgeTweakEditsWriteProtectedPolicyFile()
    {
        string dir = TempDir(), file = Path.Combine(dir, "policy.json"), me = WindowsIdentity.GetCurrent().User.Value;
        string json = "{\"version\":\"1.0\",\"policies\":[{\"guid\":\"" + EdgeGuid + "\",\"defaultState\":\"disabled\",\"conditions\":{\"region\":{\"enabled\":[\"AT\",\"BE\"]}}},"
            + "{\"guid\":\"{00000000-0000-0000-0000-000000000001}\",\"defaultState\":\"disabled\",\"$comment\":\"Другое\"}]}";
        try
        {
            File.WriteAllText(file, json, new UTF8Encoding(false));
            Cmd("icacls \"" + file + "\" /inheritance:r /grant:r \"*" + me + ":(RX)\"");
            RunPs51(EdgeLines(file));
            string got = File.ReadAllText(file, Encoding.UTF8);
            True(got.Split(new[] { "\"enabled\"" }, StringSplitOptions.None).Length == 3, "состояние не изменено: " + got);   // ключ "enabled" в region и значение defaultState
            True(got.Contains("\"disabled\"") && got.Contains("Другое"), "потеряна другая политика: " + got);
            True(File.ReadAllBytes(file)[0] == (byte)'{', "в начало файла добавлена метка BOM");
            // вернуть владельца можно только с правами администратора; при установке скрипт выполняется от SYSTEM
            if (new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                string owner = new FileInfo(file).GetAccessControl().GetOwner(typeof(SecurityIdentifier)).Value;
                True(owner == "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464", "владелец не возвращён TrustedInstaller: " + owner);
            }
        }
        finally
        {
            Cmd("takeown /f \"" + file + "\"");
            Cmd("icacls \"" + file + "\" /grant:r \"*" + me + ":(F)\"");
            Directory.Delete(dir, true);
        }
    }

    [Test]
    static void Run_JunctionCleanupRemovesHiddenLinksOnly()
    {
        string dir = TempDir(), real = Path.Combine(dir, "real"), hidden = Path.Combine(dir, "hidden"), visible = Path.Combine(dir, "visible");
        string allUsers = Path.Combine(dir, "All Users");   // в настоящей Windows это символьная ссылка, а не точка соединения
        try
        {
            Directory.CreateDirectory(real);
            File.WriteAllText(Path.Combine(real, "keep.txt"), "x");
            Cmd("mklink /J \"" + hidden + "\" \"" + real + "\"");
            Cmd("mklink /J \"" + visible + "\" \"" + real + "\"");
            // как у «Documents and Settings»: скрытая, системная и закрыта от просмотра
            Cmd("attrib +h +s \"" + hidden + "\" /l");
            Cmd("icacls \"" + hidden + "\" /deny *S-1-1-0:(S,RD) /L");

            Cmd("mklink /J \"" + allUsers + "\" \"" + real + "\"");
            Cmd("attrib +h \"" + allUsers + "\" /l");

            string script = Gen(s => s.O("tweaks")["nojunctions"] = true).Script("DeleteJunctions.ps1");
            string[][] swaps = {
                new[] { "\"$env:SystemRoot\\Setup\\Scripts\\DeleteJunctions.log\"", "'" + dir + "\\run.log'" },
                new[] { "'C:\\', 'C:\\Users', 'C:\\ProgramData'", "'" + dir + "'" },
                new[] { "'C:\\Users\\Default', 'C:\\Users\\Public', $env:USERPROFILE", "'" + real + "'" } };
            // без этих проверок неудачная замена запустила бы удаление на настоящем диске
            foreach (string[] w in swaps)
            {
                True(script.Contains(w[0]), "в скрипте не найдено: " + w[0]);
                script = script.Replace(w[0], w[1]);
            }
            True(!script.Contains("$env:"), "пути в скрипте заменены не все");
            // Windows PowerShell части сборок не читает LinkType у закрытых системных ссылок (проверено в виртуальной машине).
            const string noLinkType = "Update-TypeData -TypeName System.IO.DirectoryInfo -MemberType ScriptProperty -MemberName LinkType -Value { $null } -Force";
            RunPs51(new[] { noLinkType }.Concat(script.Split('\n').Select(l => l.TrimEnd('\r'))));

            True(!Directory.Exists(hidden), "скрытая точка соединения не удалена");
            True(Directory.Exists(visible), "удалена обычная ссылка");
            True(Directory.Exists(allUsers), "удалена ссылка All Users");
            True(File.Exists(Path.Combine(real, "keep.txt")), "удалено содержимое папки, на которую вела ссылка");
        }
        finally
        {
            foreach (string link in new[] { hidden, visible, allUsers })
                if (Directory.Exists(link)) { Cmd("icacls \"" + link + "\" /remove:d *S-1-1-0 /L"); Directory.Delete(link); }
            Directory.Delete(dir, true);
        }
    }

    [Test]
    static void Run_ExplorerRestartWaitsForFirstLogonAnimation()
    {
        string dir = TempDir(), log = Path.Combine(dir, "calls.txt");
        try
        {
            string script = Gen(s => s.O("sys")["restartExplorer"] = true).Script("RestartExplorer.ps1");
            True(script != null && script.Contains("Stop-Process -Name explorer -Force"), "нет скрипта перезапуска Проводника");
            script = script.Replace("Stop-Process", "Test-StopExplorer");
            True(!script.Contains("Stop-Process"), "настоящее завершение процессов не подменено");
            // заставка «работает» три проверки подряд
            string[] fakes = {
                "$script:n = 0",
                "function Get-Process { $script:n++; if ($script:n -le 3) { 'FirstLogonAnim' } }",
                "function Start-Sleep { }",
                "function Test-StopExplorer { Add-Content -LiteralPath '" + log + "' -Value \"stop $script:n\" }" };
            RunPs51(fakes.Concat(script.Split('\n').Select(l => l.TrimEnd('\r'))));
            string got = File.Exists(log) ? File.ReadAllText(log).Trim() : "";
            True(got == "stop 4", "Проводник должен перезапуститься один раз и только после заставки: [" + got + "]");
        }
        finally { Directory.Delete(dir, true); }
    }
}

static partial class Tests
{
    [Test]
    static void Run_ImportRecognisesDeferredExplorerRestart()
    {
        Out o = Gen(s => s.O("sys")["restartExplorer"] = true);
        WinInstaller.JObj got = Import(o.R.Xml, new System.Collections.Generic.List<string>());
        True(got.O("sys").B("restartExplorer"), "перезапуск Проводника не распознан");
        True(got.A("cmds").Count == 0, "перезапуск Проводника превратился в свою команду");
    }
}

static partial class Tests
{
    [Test]
    static void Run_DiskConfirmAcceptsOnlyTheNumberShown()
    {
        string dir = TempDir(), vbs = Path.Combine(dir, "diskcheck.vbs");
        try
        {
            Out o = Gen(s => s.O("install").O("check")["confirm"] = true);
            // файл собирается теми же командами cmd, что и при установке (только в другую папку)
            foreach (string c in o.Pe.Where(c => c.Contains("X:\\diskcheck.vbs echo ")))
                using (Process p = Process.Start(new ProcessStartInfo("cmd.exe", c.Substring("cmd.exe ".Length).Replace("X:\\diskcheck.vbs", vbs)) { UseShellExecute = false, CreateNoWindow = true }))
                    p.WaitForExit();
            string code = File.ReadAllText(vbs);
            True(code.Contains("WScript.StdIn.ReadLine"), "скрипт не читает ответ с клавиатуры");
            // ответ подаётся параметром; случайное число заменено известным
            const string random = "Int(Rnd * 9000) + 1000";
            True(code.Contains(random), "число для подтверждения должно быть случайным");
            File.WriteAllText(vbs, code.Replace("WScript.StdIn.ReadLine", "WScript.Arguments(0)").Replace("WScript.Sleep 30000", "WScript.Sleep 0").Replace(random, "4711"));
            // 77 - продолжить установку, 1 - остановиться. Цифры не зависят от раскладки и кодовой страницы:
            // слово YES с русской раскладкой набиралось как «НУЫ», а скрипт получал его в другой кодировке.
            string[][] answers = {
                new[] { "4711", "77" }, new[] { " 4711 ", "77" }, new[] { "", "1" }, new[] { "YES", "1" }, new[] { "471", "1" }, new[] { "47110", "1" }, new[] { "1174", "1" } };
            System.Collections.Generic.List<string> wrong = new System.Collections.Generic.List<string>();
            foreach (string[] a in answers)
                using (Process p = Process.Start(new ProcessStartInfo("cscript.exe", "//nologo \"" + vbs + "\" \"" + a[0] + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    string shown = p.StandardOutput.ReadToEnd();
                    True(shown.Contains("Type 4711 "), "число не показано: " + shown);
                    True(p.WaitForExit(60000), "cscript не завершился");
                    if (p.ExitCode.ToString() != a[1]) wrong.Add("[" + a[0] + "] -> " + p.ExitCode + ", ожидалось " + a[1]);
                }
            True(wrong.Count == 0, string.Join("; ", wrong));
        }
        finally { Directory.Delete(dir, true); }
    }
}

static partial class Tests
{
    [Test]
    static void Run_WallpaperColorIsAppliedAtFirstLogon()
    {
        // при первом входе Windows читает цвета раньше, чем выполняется скрипт пользователя: одной записи в реестр мало
        string script = Gen(s => s.O("ui")["wallColor"] = "#102030").Script("UserSetup.ps1").Replace("\r", "");
        True(script.Contains("SetSysColors(1, [int[]]@(1), [int[]]@(3153936))"), "цвет не применяется сразу");   // 0x00302010
        string declare = script.Split('\n').Single(l => l.StartsWith("Add-Type ") && l.Contains("SetSysColors"));
        string dir = TempDir(), mark = Path.Combine(dir, "ok.txt");
        try
        {
            // только объявление: сам вызов изменил бы рабочий стол этого компьютера
            RunPs51(new[] { declare, "if ('Buba.Desktop' -as [type]) { Set-Content -LiteralPath '" + mark + "' -Value ok }" });
            True(File.Exists(mark), "объявление вызова не компилируется");
        }
        finally { Directory.Delete(dir, true); }
    }
}

static partial class Tests
{
    // Windows 10 берёт значки панели задач из LayoutModification.xml в профиле по умолчанию; одного пути в реестре мало
    // (проверено в виртуальной машине). Макеты панели и плиток «Пуска» должны быть в одном файле.
    static System.Xml.XmlDocument DefaultProfileLayout(Out o)
    {
        string line = o.Script("Tweaks.ps1").Split('\n').FirstOrDefault(l => l.Contains("Copy-Item") && l.Contains("LayoutModification.xml"));
        True(line != null, "в профиль по умолчанию макет не копируется");
        string name = System.Text.RegularExpressions.Regex.Match(line, @"Scripts\\([A-Za-z]+\.xml)").Groups[1].Value;
        System.Xml.XmlDocument d = new System.Xml.XmlDocument();
        d.LoadXml(o.Script(name));
        return d;
    }

    static int Count(System.Xml.XmlDocument d, string element) { return d.SelectNodes("//*[local-name()='" + element + "']").Count; }

    [Test]
    static void Run_EmptyTaskbarGoesToDefaultProfileLayout()
    {
        System.Xml.XmlDocument d = DefaultProfileLayout(Gen(s => s.O("ui")["pins"] = "empty"));
        True(Count(d, "CustomTaskbarLayoutCollection") == 1, "нет макета панели задач");
        d = DefaultProfileLayout(Gen(s => { s.O("ui")["pins"] = "empty"; s.O("ui")["tiles"] = "empty"; }));
        True(Count(d, "CustomTaskbarLayoutCollection") == 1 && Count(d, "StartLayoutCollection") == 1, "макеты панели и плиток не объединены: " + d.OuterXml);
    }

    [Test]
    static void Run_TaskbarSettingReplacesTaskbarSectionOfOwnTiles()
    {
        const string own = "<LayoutModificationTemplate Version=\"1\" xmlns=\"http://schemas.microsoft.com/Start/2014/LayoutModification\">"
            + "<CustomTaskbarLayoutCollection PinListPlacement=\"Append\"/><DefaultLayoutOverride/></LayoutModificationTemplate>";
        System.Xml.XmlDocument d = DefaultProfileLayout(Gen(s => { s.O("ui")["pins"] = "empty"; s.O("ui")["tiles"] = "xml"; s.O("ui")["tilesXml"] = own; }));
        True(Count(d, "CustomTaskbarLayoutCollection") == 1 && d.OuterXml.Contains("PinListPlacement=\"Replace\"") && Count(d, "DefaultLayoutOverride") == 1,
            "настройка панели задач должна заменить раздел панели из своего XML: " + d.OuterXml);
    }

    [Test]
    static void Run_Windows11KeepsTaskbarLayoutByRegistryOnly()
    {
        Out o = Gen(s => s.O("ui")["pins"] = "empty", "11");
        True(!o.Script("Tweaks.ps1").Contains("LayoutModification.xml"), "в Windows 11 файл макета в профиль не копируется");
    }
}
