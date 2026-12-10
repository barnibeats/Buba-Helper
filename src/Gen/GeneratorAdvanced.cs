// Дополнения Buba-Helper: сведения OEM, инструменты гостевых ОС, AppLocker, свои фрагменты XML, свои скрипты разных видов.
// Всё по умолчанию выключено: при выключенных настройках файл ответов не меняется.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml;

namespace WinInstaller
{
    static partial class Generator
    {
        // ------------------------------------------------------------ сведения о производителе (OEM)

        static void OemLines(JObj st, List<string> tl, Action<string, string, string> wn)
        {
            JObj o = st.O("oem");
            string[][] map = { new string[] { "maker", "Manufacturer" }, new string[] { "model", "Model" }, new string[] { "url", "SupportURL" },
                               new string[] { "phone", "SupportPhone" }, new string[] { "hours", "SupportHours" }, new string[] { "logo", "Logo" } };
            List<string[]> set = new List<string[]>();
            foreach (string[] m in map) if (o.S(m[0]).Trim().Length > 0) set.Add(new string[] { m[1], o.S(m[0]).Trim() });
            if (set.Count == 0) return;
            string logo = o.S("logo").Trim();
            if (logo.Length > 0 && !Regex.IsMatch(logo, "^[A-Za-z]:\\\\.+\\.bmp\\z", RegexOptions.IgnoreCase))
                wn("Логотип OEM: нужен полный путь к файлу .bmp (120×120) в образе, например C:\\Script\\logo.bmp.", "system", "oem.logo");
            const string Key = "HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\OEMInformation";
            tl.Add("# Сведения о производителе (OEM) в «Свойствах системы»");
            PsKey(tl, Key);
            foreach (string[] v in set) PsValue(tl, Key, v[0], v[1]);
            tl.Add("");
        }

        // Перезапуск Проводника во время заставки первого входа подвешивает её, а команды первого входа выполняются
        // именно во время заставки. Поэтому скрипт запускается отдельным процессом и ждёт, пока она закончится.
        const string RestartExplorerPs1 = @"$until = (Get-Date).AddMinutes(10)
while (Get-Process -Name FirstLogonAnim -ErrorAction SilentlyContinue) {
    if ((Get-Date) -gt $until) { return }
    Start-Sleep -Seconds 2
}
Stop-Process -Name explorer -Force";

        // ------------------------------------------------------------ инструменты гостевых ОС

        /// <summary>Сценарий первого входа, который ищет установщики инструментов на подключённых дисках (null - ничего не выбрано).</summary>
        static string VmToolsScript(JObj st)
        {
            JObj vm = st.O("vm");
            List<string> l = new List<string>();
            Action<string, string, string[]> block = delegate(string title, string file, string[] body)
            {
                l.Add("# " + title);
                l.Add("foreach ($d in $drives) {");
                l.Add("    $exe = $d + '" + file + "'");
                foreach (string line in body) l.Add("    " + line);
                l.Add("}");
            };
            if (vm.B("vbox"))
                block("VirtualBox Guest Additions", "VBoxWindowsAdditions.exe", new string[] {
                    "if (Test-Path -LiteralPath $exe) {",
                    "    $cert = $d + 'cert'",
                    "    if (Test-Path -LiteralPath \"$cert\\VBoxCertUtil.exe\") { Start-Process -FilePath \"$cert\\VBoxCertUtil.exe\" -ArgumentList \"add-trusted-publisher $cert\\vbox*.cer\", \"--root $cert\\vbox*.cer\" -Wait }",
                    "    Start-Process -FilePath $exe -ArgumentList '/with_wddm', '/S' -Wait; break",
                    "}" });
            if (vm.B("vmware"))
                block("VMware Tools", "setup.exe", new string[] {
                    "if ((Get-Item -LiteralPath $exe -ErrorAction SilentlyContinue).VersionInfo.ProductName -eq 'VMware Tools') { Start-Process -FilePath $exe -ArgumentList '/s /v /qn REBOOT=R' -Wait; break }" });
            if (vm.B("virtio"))
                block("VirtIO Guest Tools (QEMU, Proxmox)", "virtio-win-guest-tools.exe", new string[] {
                    "if (Test-Path -LiteralPath $exe) { Start-Process -FilePath $exe -ArgumentList '/passive', '/norestart' -Wait; break }" });
            if (vm.B("parallels"))
                block("Parallels Tools", "PTAgent.exe", new string[] {
                    "if (Test-Path -LiteralPath $exe) { Start-Process -FilePath $exe -ArgumentList '/install_silent' -Wait; break }" });
            if (l.Count == 0) return null;
            l.InsertRange(0, new string[] {
                "$ErrorActionPreference = 'Continue'",
                "Start-Transcript -Path \"$env:SystemRoot\\Setup\\Scripts\\VmTools.log\" -Force | Out-Null",
                "$drives = Get-PSDrive -PSProvider FileSystem | ForEach-Object { $_.Name + ':\\' }" });
            l.Add("Stop-Transcript | Out-Null");
            return string.Join("\n", l.ToArray());
        }

        // ------------------------------------------------------------ AppLocker

        static void AppLockerLines(JObj st, List<string> tl, Func<string, string, string> addFile, Action<string, string, string> wn)
        {
            string xml = Norm(st.S("applocker"));
            if (xml.Length == 0) return;
            string root = null;
            try { XmlDocument d = new XmlDocument(); d.XmlResolver = null; d.LoadXml(xml); root = d.DocumentElement.Name; }
            catch (XmlException) { }
            if (root != "AppLockerPolicy") { wn("AppLocker: это не файл политики (нужен XML с корнем AppLockerPolicy) — настройка пропущена.", "defender", "applocker"); return; }
            string path = addFile("AppLocker.xml", xml);
            tl.Add("# Правила AppLocker");
            tl.Add("Set-AppLockerPolicy -XmlPolicy " + Q(path));
            tl.Add(R("HKLM\\SYSTEM\\CurrentControlSet\\Services\\AppIDSvc", "Start", "REG_DWORD", "2"));
            tl.Add("");
        }

        // ------------------------------------------------------------ свои фрагменты XML

        /// <summary>Добавляет свои элементы в компоненты. passes - проходы файла; недостающие проходы и компоненты создаются.</summary>
        static void MergeXmlParts(JObj st, Dictionary<string, List<XN>> passes, Func<string, object[], XN> comp, Action<string, string, string> wn)
        {
            List<JObj> parts = st.Objs("xmlparts");
            for (int i = 0; i < parts.Count; i++)
            {
                string key = "xmlparts:" + i, num = "Свой XML №" + (i + 1) + ": ";
                string pass = parts[i].S("pass"), name = parts[i].S("component").Trim(), xml = Norm(parts[i].S("xml"));
                if (!Regex.IsMatch(name, "^Microsoft-Windows-[A-Za-z0-9-]+\\z")) { wn(num + "укажите компонент вида Microsoft-Windows-Shell-Setup — пропущен.", "scripts", key); continue; }
                XmlDocument d = new XmlDocument(); d.XmlResolver = null;
                try { d.LoadXml("<r xmlns:wcm=\"" + X.NsWcm + "\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">" + xml + "</r>"); }
                catch (XmlException ex) { wn(num + "фрагмент не разбирается как XML — пропущен (" + ex.Message + ").", "scripts", key); continue; }

                List<XN> components;
                if (!passes.TryGetValue(pass, out components)) passes[pass] = components = new List<XN>();
                XN target = components.Find(delegate(XN c) { return c.Attrs.Exists(delegate(string[] a) { return a[0] == "name" && a[1] == name; }); });
                List<object> add = new List<object>();
                foreach (XmlNode k in d.DocumentElement.ChildNodes)
                {
                    XmlElement e = k as XmlElement;
                    if (e == null) continue;
                    if (target != null && target.Kids.Exists(delegate(object o) { XN x = o as XN; return x != null && x.Name == e.Name; }))
                        wn(num + "элемент " + e.Name + " в этом компоненте уже задан генератором — пропущен.", "scripts", key);
                    else add.Add(X.From(e));
                }
                if (add.Count == 0) continue;
                if (target != null) target.Kids.AddRange(add);
                else components.Add(comp(name, new object[] { add }));
            }
        }

        // ------------------------------------------------------------ свои скрипты

        /// <summary>
        /// .reg и .vbs извлекаются из файла ответов в UTF-8, а reg.exe и wscript понимают только ANSI или UTF-16 -
        /// поэтому рядом создаётся сценарий, который запускает копию в UTF-16. Возвращает путь к этому сценарию.
        /// </summary>
        static string ImportScript(string kind, string name, string body, Func<string, string, string> addFile)
        {
            if (kind == "reg" && !Regex.IsMatch(body, "^(Windows Registry Editor|REGEDIT4)")) body = "Windows Registry Editor Version 5.00\n\n" + body;
            string src = addFile(name + "." + kind, body);
            return addFile(name + ".ps1", string.Join("\n", new string[] {
                "$src = " + Q(src),
                "$dst = Join-Path $env:TEMP " + Q(name + "." + kind),
                "Get-Content -LiteralPath $src -Encoding UTF8 | Set-Content -LiteralPath $dst -Encoding Unicode",
                kind == "reg" ? "reg.exe import $dst" : "cscript.exe //nologo $dst",
                "Remove-Item -LiteralPath $dst -Force" }));
        }

        /// <summary>Скрипты для профиля по умолчанию (в Tweaks.ps1) и для каждого пользователя при первом входе (в UserSetup.ps1).</summary>
        static void UserCmdLines(JObj st, List<string> tl, List<string> userAll, Func<string, string, string> addFile, Action<string, string, string> wn)
        {
            List<JObj> list = st.Objs("cmds");
            for (int i = 0; i < list.Count; i++)
            {
                JObj c = list[i];
                string phase = c.S("phase");
                if (phase != "defaultuser" && phase != "useronce") continue;
                bool def = phase == "defaultuser";
                string desc = Regex.Replace(c.S("desc").Trim(), "\\s+", " ");
                if (desc.Length == 0) desc = "Команда " + (i + 1);
                string body = Norm(c.S("body")), kind = c.S("kind");
                if (body.Length == 0) { wn("Скрипт «" + desc + "» пуст — пропущен.", "scripts", "cmds:" + i); continue; }
                string name = (def ? "custom_" : "user_") + (i + 1), call;   // custom_* удаляет уборка паролей, user_* нужны и позже
                if (kind == "reg" || kind == "vbs")
                {
                    if (def && kind == "reg") body = Regex.Replace(body, "(?m)^\\[(-?)HKEY_CURRENT_USER(?=[\\\\\\]])", "[$1HKEY_USERS\\DefUser");
                    call = "& " + Q(ImportScript(kind, name, body, addFile));
                }
                else if (kind == "ps") call = "& " + Q(addFile(name + ".ps1", body));
                else call = "cmd.exe /c " + Q(addFile(name + ".cmd", "REM script\n@echo off\n" + body));
                if (def)
                {
                    tl.Add("# Свой скрипт для профиля по умолчанию (куст HKU\\DefUser): " + desc);
                    tl.Add(call);
                    tl.Add("");
                }
                else
                {
                    userAll.Add("# " + desc);
                    userAll.Add(call);
                }
            }
        }
    }
}
