// Дополнения Buba-Helper: этап windowsPE (проверка диска перед стиранием, свой скрипт diskpart) и уборка файлов с паролями.
// Всё здесь по умолчанию выключено: при выключенных настройках файл ответов не меняется.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WinInstaller
{
    static partial class Generator
    {
        /// <summary>Команда windowsPE (RunSynchronousCommand).</summary>
        class PeCmd { public string Path, Desc; public PeCmd(string path, string desc) { Path = path; Desc = desc; } }

        /// <summary>
        /// Экранирует строку для «cmd.exe /c "&gt;&gt;файл echo строка"». cmd не разбирает метасимволы внутри кавычек,
        /// поэтому ^ ставится только вне них (иначе он попал бы в файл как есть). Знак % в таких строках не используется.
        /// </summary>
        public static string EchoEscape(string s)
        {
            StringBuilder sb = new StringBuilder();
            bool quoted = false;
            foreach (char c in s)
            {
                if (c == '"') quoted = !quoted;
                else if (!quoted && "^&<>|()".IndexOf(c) >= 0) sb.Append('^');
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Добавляет команды, которые построчно создают файл на RAM-диске установщика.</summary>
        static void PeWrite(List<PeCmd> pe, string file, IEnumerable<string> lines, string desc, Action<string, string, string> wn)
        {
            int i = 0;
            foreach (string line in lines)
            {
                i++;
                string cmd = "cmd.exe /c \">>" + file + (line.Length == 0 ? " echo." : " echo " + EchoEscape(line)) + "\"";
                if (cmd.Length > 259) wn("Строка " + i + " файла " + file + " слишком длинная для команды установщика (лимит 259 знаков) — сократите её.", "install", "install.diskpart");
                pe.Add(new PeCmd(cmd, desc + " " + i));
            }
        }

        static bool DiskCheckOn(JObj inst)
        {
            if (inst.S("diskMode") == "manual") return false;
            JObj c = inst.O("check");
            return c.B("on") || c.B("confirm");
        }

        /// <summary>
        /// Проверка (и подтверждение) диска до разметки. Установщик продолжает работу при любом коде выхода команды,
        /// поэтому скрипт устроен «от запрета»: продолжить можно только после явного успеха (код 77), всё остальное,
        /// включая ошибку самого скрипта, выключает компьютер.
        /// </summary>
        static void PeDiskCheck(List<PeCmd> pe, JObj inst, List<int> wiped, Action<string, string, string> wn)
        {
            if (!DiskCheckOn(inst)) return;
            JObj c = inst.O("check");
            int min = c.B("on") ? Math.Max(0, c.I("minGb")) : 0, max = c.B("on") ? Math.Max(0, c.I("maxGb")) : 0;
            if (min > 0 && max > 0 && min > max) wn("Проверка диска: минимальный размер больше максимального — установка всегда будет останавливаться.", "install", "install.check.minGb");

            // диски, выбранные для стирания (при своём скрипте diskpart известен только основной)
            List<int> disks = new List<int>(wiped);
            if (disks.Count == 0) disks.Add(inst.I("diskId"));

            List<string> v = new List<string>();
            v.Add("Set wmi = GetObject(\"winmgmts:\\\\.\\root\\cimv2\")");
            for (int i = 0; i < disks.Count; i++)
            {
                string n = disks[i].ToString(CultureInfo.InvariantCulture), d = "d" + i.ToString(CultureInfo.InvariantCulture);
                v.Add("Set " + d + " = Nothing");
                v.Add("For Each x In wmi.ExecQuery(\"SELECT * FROM Win32_DiskDrive WHERE Index=" + n + "\")");
                v.Add("Set " + d + " = x");
                v.Add("Next");
                v.Add("If " + d + " Is Nothing Then Fail \"Disk " + n + " was not found\"");
                v.Add("gb = Round(CDbl(" + d + ".Size) / 1073741824)");
                v.Add("WScript.Echo \"Disk " + n + ": \" & " + d + ".Model & \", \" & gb & \" GB, partitions: \" & " + d + ".Partitions");
                if (i > 0 || !c.B("on")) continue;   // требования предъявляются к системному диску
                if (c.B("notUsb")) v.Add("If UCase(" + d + ".InterfaceType) = \"USB\" Then Fail \"Disk " + n + " is a USB drive\"");
                if (min > 0) v.Add("If gb < " + min + " Then Fail \"Disk " + n + " is smaller than " + min + " GB\"");
                if (max > 0) v.Add("If gb > " + max + " Then Fail \"Disk " + n + " is larger than " + max + " GB\"");
                if (c.B("empty")) v.Add("If " + d + ".Partitions > 0 Then Fail \"Disk " + n + " is not empty\"");
            }
            if (c.B("confirm"))
            {
                v.Add("WScript.Echo \"ALL DATA ON THE DISKS LISTED ABOVE WILL BE ERASED.\"");
                // подтверждение числом, а не словом: цифры не зависят от раскладки клавиатуры и кодовой страницы консоли
                v.Add("Randomize");
                v.Add("code = CStr(Int(Rnd * 9000) + 1000)");
                v.Add("WScript.StdOut.Write \"Type \" & code & \" and press Enter to continue: \"");
                v.Add("If Trim(WScript.StdIn.ReadLine) <> code Then Fail \"Cancelled\"");
            }
            v.Add("WScript.Quit 77");
            v.Add("Sub Fail(m)");
            v.Add("WScript.Echo m");
            v.Add("WScript.Echo \"Nothing was erased. The computer will shut down in 30 seconds.\"");
            v.Add("WScript.Sleep 30000");
            v.Add("WScript.Quit 1");
            v.Add("End Sub");
            PeWrite(pe, "X:\\diskcheck.vbs", v, "Disk check", wn);
            PeWrite(pe, "X:\\diskcheck.cmd", new string[] {
                "@cscript.exe //nologo X:\\diskcheck.vbs",
                "@if errorlevel 78 goto stop",
                "@if errorlevel 77 exit",
                ":stop",
                "@wpeutil.exe shutdown",
                "@ping.exe -n 600 127.0.0.1 >nul" }, "Disk check launcher", wn);
            pe.Add(new PeCmd("cmd.exe /c \"start /wait cmd.exe /c X:\\diskcheck.cmd\"", "Check the target disk"));
        }

        // ------------------------------------------------------------ уборка файлов с паролями

        /// <summary>
        /// Удаляет после установки копии файла ответов и одноразовые скрипты, в которых могут быть пароли и ключи.
        /// Скрипты, нужные при следующих входах (UserSetup.ps1, RunHidden.vbs, HideSearch.ps1), остаются.
        /// </summary>
        static string CleanupScript(List<GenFile> files)
        {
            List<string> paths = new List<string>(new string[] {
                "C:\\Windows\\Panther\\unattend.xml", "C:\\Windows\\Panther\\unattend-original.xml",
                "C:\\Windows\\Panther\\Unattend\\Unattend.xml", "C:\\Windows\\System32\\Sysprep\\unattend.xml" });
            foreach (GenFile f in files)
            {
                string name = f.Path.Substring(f.Path.LastIndexOf('\\') + 1);
                if (name == "Wifi.ps1" || name == "ScheduledTasks.ps1" || name == "Activation.ps1" || name.StartsWith("custom_")) paths.Add(f.Path);
            }
            List<string> q = new List<string>();
            foreach (string p in paths) q.Add(Q(p));
            return string.Join("\n", new string[] {
                "$ErrorActionPreference = 'Continue'",
                "Start-Transcript -Path \"$env:SystemRoot\\Setup\\Scripts\\Cleanup.log\" -Force | Out-Null",
                "foreach ($f in @(" + string.Join(", ", q.ToArray()) + ")) {",
                "    if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f -Force; Write-Output \"Удалён: $f\" }",
                "}",
                "Stop-Transcript | Out-Null" });
        }
    }
}
