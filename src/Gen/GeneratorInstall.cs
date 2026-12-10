// Дополнения Buba-Helper для установки: свой diskpart, образ, имя компьютера, WinRE, файл подкачки, сеть, архитектуры.
using System;
using System.Collections.Generic;
using System.Xml;

namespace WinInstaller
{
    static partial class Generator
    {
        /// <summary>Узел OSImage: куда ставить и какой образ взять. Compact и InstallFrom добавляются только когда заданы.</summary>
        static XN OsImage(JObj inst, int partId)
        {
            List<object> kids = new List<object>();
            if (inst.B("compact")) kids.Add(X.B("Compact", true));
            string em = inst.S("editionMode");
            if (em == "index") kids.Add(X.E("InstallFrom", null, X.E("MetaData", X.Add, X.S("Key", "/IMAGE/INDEX"), X.S("Value", inst.I("index")))));
            if (em == "name" && inst.S("imageName").Trim().Length > 0) kids.Add(X.E("InstallFrom", null, X.E("MetaData", X.Add, X.S("Key", "/IMAGE/NAME"), X.S("Value", inst.S("imageName").Trim()))));
            kids.Add(X.E("InstallTo", null, X.S("DiskID", inst.I("diskId")), X.S("PartitionID", partId)));
            kids.Add(X.S("WillShowUI", "OnError"));
            return X.E("OSImage", null, kids);
        }

        /// <summary>Свой скрипт diskpart: файл на RAM-диске и запуск; при ошибке diskpart компьютер выключается.</summary>
        static void PeDiskpart(List<PeCmd> pe, JObj inst, Action<string, string, string> wn)
        {
            string script = Norm(inst.S("diskpart"));
            if (script.Length == 0) { wn("Свой скрипт diskpart пуст — диск не будет размечен, и установка остановится с ошибкой.", "install", "install.diskpart"); return; }
            if (script.Contains("%")) wn("Скрипт diskpart: знак % в строках не поддерживается.", "install", "install.diskpart");
            PeWrite(pe, "X:\\diskpart.txt", script.Split('\n'), "Diskpart script", wn);
            pe.Add(new PeCmd("cmd.exe /c \"diskpart.exe /s X:\\diskpart.txt >>X:\\diskpart.log || wpeutil.exe shutdown\"", "Partition the disk"));
            if (!inst.O("check").B("confirm")) wn("ВНИМАНИЕ: свой скрипт diskpart выполнится без подтверждения. Проверьте номер диска в скрипте.", "install", "install.diskpart");
        }

        /// <summary>Строки Tweaks.ps1 для настроек установки.</summary>
        static void InstallLines(JObj st, List<string> tl, Action<string, string, string> wn)
        {
            const string Oobe = "HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\OOBE";
            const string Mm = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Memory Management";
            if (st.O("sys").B("noNet"))
            {
                tl.Add("# Установка без подключения к интернету (Windows 11)");
                tl.Add(R(Oobe, "BypassNRO", "REG_DWORD", "1"));
                tl.Add("");
            }
            if (st.O("install").B("noWinRE"))
            {
                tl.Add("# Среда восстановления Windows (WinRE) не нужна");
                tl.Add("reagentc.exe /disable | Out-Null");
                tl.Add("Remove-Item -LiteralPath \"$env:SystemRoot\\System32\\Recovery\\Winre.wim\" -Force -ErrorAction SilentlyContinue");
                tl.Add("");
            }
            JObj p = st.O("paging");
            string mode = p.S("mode");
            if (mode == "none")
            {
                tl.Add("# Без файла подкачки");
                tl.Add(R(Mm, "PagingFiles", "REG_MULTI_SZ", ""));
                tl.Add("");
                wn("Без файла подкачки часть программ может завершаться при нехватке памяти, а дамп при сбое системы не сохранится.", "system", "paging.mode");
            }
            else if (mode == "custom")
            {
                int min = p.I("min"), max = p.I("max");
                if (max < min) { wn("Файл подкачки: максимальный размер меньше начального — использован начальный.", "system", "paging.max"); max = min; }
                tl.Add("# Файл подкачки заданного размера, МБ");
                tl.Add(R(Mm, "PagingFiles", "REG_MULTI_SZ", "C:\\pagefile.sys " + N(min) + " " + N(max)));
                tl.Add("");
            }
            if (st.O("sys").B("narrator"))
            {
                tl.Add("# Экранный диктор запускается на экране входа и после входа");
                tl.Add(R("HKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Accessibility", "Configuration", "REG_SZ", "narrator"));
                tl.Add("");
            }
        }

        // ------------------------------------------------------------ имя компьютера при чистой установке

        static bool NameByScript(JObj st) { return st.S("mode") != "sysprep" && st.O("sys").S("nameMode") != "fixed"; }

        const string SetNamePs1 = @"# Windows во время specialize может записать своё имя поверх, поэтому значения повторяются до перезагрузки
$name = (Get-Content -LiteralPath ""$env:SystemRoot\Setup\Scripts\ComputerName.txt"" -Raw).Trim()
if (-not $name) { exit 1 }
while ($true) {
    Set-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\ComputerName\ComputerName' -Name 'ComputerName' -Value $name
    Set-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters' -Name 'Hostname' -Value $name
    Set-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters' -Name 'NV Hostname' -Value $name
    Start-Sleep -Milliseconds 50
}";

        static string ComputerNameScript(JObj sys, Action<string, string, string> wn)
        {
            string mode = sys.S("nameMode");
            string prefix = System.Text.RegularExpressions.Regex.Replace(sys.S("namePrefix").Trim(), "[^A-Za-z0-9-]", "");
            if (prefix.Length > 10) prefix = prefix.Substring(0, 10);
            List<string> s = new List<string>();
            s.Add("$ErrorActionPreference = 'Continue'");
            s.Add("Start-Transcript -Path \"$env:SystemRoot\\Setup\\Scripts\\ComputerName.log\" -Force | Out-Null");
            if (mode == "serial")
                s.Add("$name = " + Q(prefix) + " + ((Get-CimInstance Win32_BIOS).SerialNumber -replace '[^A-Za-z0-9]', '')");
            else if (mode == "mac")
                s.Add("$name = " + Q(prefix) + " + ((Get-CimInstance Win32_NetworkAdapter -Filter 'PhysicalAdapter=TRUE' | Where-Object MACAddress | Select-Object -First 1).MACAddress -replace ':', '')");
            else if (mode == "prompt")
            {
                s.Add("Add-Type -AssemblyName Microsoft.VisualBasic");
                s.Add("do { $name = [Microsoft.VisualBasic.Interaction]::InputBox('Имя компьютера (до 15 знаков: латиница, цифры, дефис):', 'Имя компьютера', $name) }");
                s.Add("until ($name -match '^[A-Za-z0-9-]{1,15}\\z' -and $name -notmatch '^\\d+\\z')");
            }
            else
            {
                string body = Norm(sys.S("nameScript"));
                if (body.Length == 0) wn("Имя компьютера из скрипта: скрипт пуст — имя будет случайным.", "system", "sys.nameScript");
                s.Add("$name = & {");
                s.Add(body);
                s.Add("}");
            }
            s.Add("$name = (\"$name\" -replace '[^A-Za-z0-9-]', '').Trim('-')");
            s.Add("if ($name.Length -gt 15) { $name = $name.Substring(0, 15).TrimEnd('-') }");
            s.Add("if (-not $name -or $name -match '^\\d+\\z') { $name = 'PC-' + (Get-Random -Minimum 100000 -Maximum 999999) }");
            s.Add("Write-Output \"Имя компьютера: $name\"");
            s.Add("Set-Content -LiteralPath \"$env:SystemRoot\\Setup\\Scripts\\ComputerName.txt\" -Value $name -Encoding Ascii");
            s.Add("Start-Process -FilePath 'powershell.exe' -ArgumentList '-NoProfile -ExecutionPolicy Bypass -File \"C:\\Windows\\Setup\\Scripts\\SetComputerName.ps1\"' -WindowStyle Hidden");
            s.Add("Start-Sleep -Seconds 10");
            s.Add("Stop-Transcript | Out-Null");
            return string.Join("\n", s.ToArray());
        }

        // ------------------------------------------------------------ несколько архитектур

        /// <summary>Повторяет компоненты для дополнительных архитектур: установщик берёт только свои.</summary>
        static List<XN> ForArchitectures(List<XN> components, JObj inst, string main)
        {
            List<string> extra = new List<string>();
            foreach (string[] a in new string[][] { new string[] { "alsoAmd64", "amd64" }, new string[] { "alsoX86", "x86" }, new string[] { "alsoArm64", "arm64" } })
                if (inst.B(a[0]) && a[1] != main) extra.Add(a[1]);
            if (extra.Count == 0) return components;
            List<XN> res = new List<XN>(components);
            foreach (string arch in extra)
                foreach (XN c in components)
                {
                    XN copy = new XN();
                    copy.Name = c.Name;
                    copy.Kids = c.Kids;
                    foreach (string[] at in c.Attrs) copy.Attrs.Add(new string[] { at[0], at[0] == "processorArchitecture" ? arch : at[1] });
                    res.Add(copy);
                }
            return res;
        }

        static bool IsXml(string text)
        {
            try { XmlDocument d = new XmlDocument(); d.XmlResolver = null; d.LoadXml(text); return true; }
            catch (XmlException) { return false; }
        }
    }
}
