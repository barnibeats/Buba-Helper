// Импорт готового файла ответов в настройки генератора. Переносится то, что записано в самом XML: язык, диск, редакция,
// пользователи, параметры OOBE, свои команды. Незнакомые параметры становятся «своими фрагментами XML».
// Что настраивалось встроенными скриптами (твики, приложения, оформление), из файла обратно не читается.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace WinInstaller
{
    static class GenImport
    {
        const string Scripts = "C:\\Windows\\Setup\\Scripts\\";

        class Comp { public string Pass, Name, Arch; public XmlElement E; }

        /// <summary>Настройки по файлу ответов; null - это не файл ответов. notes - что не удалось перенести.</summary>
        public static JObj Import(string xml, List<string> notes)
        {
            XmlDocument d = new XmlDocument(); d.XmlResolver = null;
            try { d.LoadXml((xml ?? "").Trim('\uFEFF', ' ', '\t', '\r', '\n')); }
            catch (XmlException ex) { notes.Add("Это не XML: " + ex.Message); return null; }
            if (d.DocumentElement.LocalName != "unattend") { notes.Add("Это не файл ответов Windows (нет корня unattend)."); return null; }

            Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<Comp> comps = new List<Comp>();
            foreach (XmlElement top in Els(d.DocumentElement, null))
            {
                if (top.LocalName == "Extensions")
                    foreach (XmlElement f in Els(top, null))
                    { if (f.HasAttribute("path")) files[f.GetAttribute("path")] = f.InnerText.Replace("\r\n", "\n").Trim(); }
                else if (top.LocalName == "settings")
                    foreach (XmlElement c in Els(top, "component"))
                        comps.Add(new Comp { Pass = top.GetAttribute("pass"), Name = c.GetAttribute("name"), Arch = c.GetAttribute("processorArchitecture"), E = c });
            }

            JObj s = GenState.Defaults();
            // то, чего нет в файле, должно быть выключено
            JObj tw = s.O("tweaks"), y = s.O("sys");
            foreach (string k in new List<string>(tw.Keys)) tw[k] = false;
            foreach (string k in new string[] { "hideEula", "hideOEM", "hideOnline", "hideWireless", "express" }) y[k] = false;
            y["netLoc"] = "";
            s["users"] = new List<object>();
            s.O("install")["diskMode"] = "manual";

            ReadArch(s, comps);
            string main = s.S("arch");
            comps = comps.FindAll(delegate(Comp c) { return c.Arch.Length == 0 || c.Arch == main; });

            bool bypass = false;
            List<string[]> commands = new List<string[]>();   // {этап, команда, описание}
            int parts = 0;
            foreach (Comp c in comps)
            {
                List<XmlElement> unknown = new List<XmlElement>();
                foreach (XmlElement e in Els(c.E, null))
                {
                    string n = e.LocalName;
                    bool known = false;
                    if ((c.Name == "Microsoft-Windows-International-Core-WinPE" && c.Pass == "windowsPE") || (c.Name == "Microsoft-Windows-International-Core" && c.Pass == "oobeSystem"))
                        known = ReadLocale(s, e, notes);
                    else if (c.Name == "Microsoft-Windows-Setup" && c.Pass == "windowsPE")
                    {
                        known = true;
                        if (n == "DiskConfiguration" || n == "ImageInstall" || n == "UserData") { }   // разбираются вместе ниже
                        else if (n == "UseConfigurationSet") s.O("install")["configSet"] = e.InnerText.Trim() == "true";
                        else if (n == "RunSynchronous") bypass |= ReadPeCommands(s, e, notes);
                        else known = false;
                    }
                    else if (c.Name == "Microsoft-Windows-Shell-Setup" && (c.Pass == "specialize" || c.Pass == "oobeSystem"))
                        known = ReadShell(s, c.Pass, e, files, commands, notes);
                    else if (c.Name == "Microsoft-Windows-UnattendedJoin" && c.Pass == "specialize") known = ReadJoin(s, e);
                    else if (c.Name == "Microsoft-Windows-Deployment" && c.Pass == "specialize" && n == "RunSynchronous")
                    {
                        known = true;
                        foreach (XmlElement r in Els(e, "RunSynchronousCommand")) commands.Add(new string[] { "specialize", T(r, "Path"), T(r, "Description") });
                    }
                    else if (c.Name == "Microsoft-Windows-Security-SPP" && c.Pass == "generalize" && n == "SkipRearm")
                    { known = true; s["mode"] = "sysprep"; s.O("sysprep")["skipRearm"] = e.InnerText.Trim() == "1"; }
                    else if (c.Name == "Microsoft-Windows-DNS-Client" && c.Pass == "specialize" && n == "Interfaces") known = ReadDns(s, e);
                    if (!known) unknown.Add(e);
                }
                if (c.Name == "Microsoft-Windows-Setup" && c.Pass == "windowsPE") ReadSetup(s, c.E, d, notes);
                if (unknown.Count > 0) { AddXmlPart(s, c, unknown); parts++; }
            }

            ReadOs(s, d, bypass, notes);
            if (s.O("install").S("editionMode") == "generic") ReadSetupEdition(s, comps);
            ReadCommands(s, commands, files, notes);
            ReadAdmin(s, files, commands);

            if (parts > 0) notes.Add("Незнакомые параметры перенесены в «Свои фрагменты XML»: " + parts + ".");
            if (files.Count > 0) notes.Add("В файле есть встроенные скрипты: твики, удаление приложений, оформление и другие настройки из них не восстанавливаются. Чтобы сохранять всё, пользуйтесь кнопкой «Сохранить настройки».");

            List<string> problems = new List<string>();
            JObj result = GenState.Sanitize(s, problems);
            notes.AddRange(problems);
            return result;
        }

        // ------------------------------------------------------------ разделы файла

        static void ReadArch(JObj s, List<Comp> comps)
        {
            List<string> archs = new List<string>();
            foreach (Comp c in comps) if ((c.Arch == "amd64" || c.Arch == "x86" || c.Arch == "arm64") && !archs.Contains(c.Arch)) archs.Add(c.Arch);
            if (archs.Count == 0) return;
            string main = archs.Contains("amd64") ? "amd64" : archs[0];
            s["arch"] = main;
            JObj i = s.O("install");
            if (main != "amd64" && archs.Contains("amd64")) i["alsoAmd64"] = true;
            if (main != "x86" && archs.Contains("x86")) i["alsoX86"] = true;
            if (main != "arm64" && archs.Contains("arm64")) i["alsoArm64"] = true;
        }

        static bool ReadLocale(JObj s, XmlElement e, List<string> notes)
        {
            string n = e.LocalName, v = e.InnerText.Trim();
            JObj l = s.O("locale");
            if (n == "SetupUILanguage") return true;
            if (n == "InputLocale")
            {
                List<string> found = new List<string>();
                foreach (string part in v.Split(';'))
                {
                    string[] k = Cat.Kbds.Find(delegate(string[] x) { return string.Equals(x[0], part.Trim(), StringComparison.OrdinalIgnoreCase); });
                    if (k != null) found.Add(k[0]);
                    else if (part.Trim().Length > 0) notes.Add("Раскладка «" + part.Trim() + "» не из списка — не перенесена.");
                }
                if (found.Count == 0) return true;
                List<object> ordered = new List<object>();
                foreach (string[] k in Cat.Kbds) if (found.Contains(k[0])) ordered.Add(k[0]);
                l["kbd"] = ordered;
                l["kbdDefault"] = found[0];
                return true;
            }
            string key = n == "UILanguage" ? "ui" : n == "SystemLocale" ? "system" : n == "UserLocale" ? "user" : null;
            if (key == null) return false;
            string[] lang = Cat.Langs.Find(delegate(string[] x) { return string.Equals(x[0], v, StringComparison.OrdinalIgnoreCase); });
            if (lang != null) l[key] = lang[0];
            else notes.Add("Язык «" + v + "» не из списка — не перенесён.");
            return true;
        }

        static bool ReadShell(JObj s, string pass, XmlElement e, Dictionary<string, string> files, List<string[]> commands, List<string> notes)
        {
            JObj y = s.O("sys");
            string v = e.InnerText.Trim();
            switch (e.LocalName)
            {
                case "ComputerName":
                    if (v == "TEMPNAME" && files.ContainsKey(Scripts + "ComputerName.ps1")) notes.Add("Имя компьютера строилось скриптом — выберите способ заново.");
                    else y["name"] = v == "*" ? "" : v;
                    return true;
                case "RegisteredOrganization": y["org"] = v; return true;
                case "RegisteredOwner": y["owner"] = v; return true;
                case "TimeZone":
                    if (Cat.Timezones.Exists(delegate(string[] x) { return x[0] == v; })) s.O("locale")["tz"] = v;
                    else notes.Add("Часовой пояс «" + v + "» не из списка — не перенесён.");
                    return true;
                case "ProductKey": return true;   // дублирует ключ из windowsPE
                case "CopyProfile": if (v == "true") { s.O("sysprep")["copyProfile"] = true; s["mode"] = "sysprep"; } return true;
                case "FirstLogonCommands":
                    foreach (XmlElement c in Els(e, "SynchronousCommand")) commands.Add(new string[] { "firstlogon", T(c, "CommandLine"), T(c, "Description") });
                    return true;
                case "OOBE": ReadOobe(s, e, notes); return true;
                case "UserAccounts": ReadAccounts(s, e, notes); return true;
                case "AutoLogon": ReadAutoLogon(s, e, notes); return true;
            }
            return false;
        }

        static void ReadOobe(JObj s, XmlElement oobe, List<string> notes)
        {
            JObj y = s.O("sys");
            foreach (XmlElement e in Els(oobe, null))
            {
                string v = e.InnerText.Trim();
                switch (e.LocalName)
                {
                    case "HideEULAPage": y["hideEula"] = v == "true"; break;
                    case "HideOEMRegistrationScreen": y["hideOEM"] = v == "true"; break;
                    case "HideOnlineAccountScreens": y["hideOnline"] = v == "true"; break;
                    case "HideWirelessSetupInOOBE": y["hideWireless"] = v == "true"; break;
                    case "HideLocalAccountScreen": break;   // добавляется сам, когда есть пользователи
                    case "NetworkLocation": y["netLoc"] = v; break;
                    case "ProtectYourPC": y["expressAll"] = v == "1"; y["express"] = v == "3"; break;
                    default: notes.Add("Параметр OOBE «" + e.LocalName + "» не поддерживается — не перенесён."); break;
                }
            }
        }

        static string Password(JObj s, XmlElement owner, string tag)
        {
            XmlElement p = El(owner, tag);
            if (p == null) return "";
            string v = T(p, "Value");
            if (T(p, "PlainText") != "false") return v;
            try
            {
                string text = Encoding.Unicode.GetString(Convert.FromBase64String(v));
                s["obfuscate"] = true;
                return text.EndsWith(tag, StringComparison.Ordinal) ? text.Substring(0, text.Length - tag.Length) : text;
            }
            catch (FormatException) { return ""; }
        }

        static void ReadAccounts(JObj s, XmlElement accounts, List<string> notes)
        {
            s.O("admin")["pass"] = Password(s, accounts, "AdministratorPassword");
            foreach (XmlElement e in Els(accounts, null))
            {
                if (e.LocalName == "AdministratorPassword") continue;
                if (e.LocalName != "LocalAccounts") { notes.Add("Раздел учётных записей «" + e.LocalName + "» не поддерживается — не перенесён."); continue; }
                foreach (XmlElement a in Els(e, "LocalAccount"))
                {
                    JObj u = GenState.DefaultUser();
                    u["name"] = T(a, "Name"); u["display"] = T(a, "DisplayName"); u["desc"] = T(a, "Description");
                    u["pass"] = Password(s, a, "Password");
                    u["group"] = T(a, "Group").IndexOf("Admin", StringComparison.OrdinalIgnoreCase) >= 0 ? "Administrators" : "Users";
                    s.A("users").Add(u);
                }
            }
        }

        static void ReadAutoLogon(JObj s, XmlElement e, List<string> notes)
        {
            if (T(e, "Enabled") != "true") return;
            JObj al = s.O("autologon");
            al["on"] = true;
            int count;
            if (!int.TryParse(T(e, "LogonCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count < 1) count = 1;
            al["always"] = count >= 999999999;
            if (count < 999999999) al["count"] = count;
            al["name"] = T(e, "Username");   // номер в списке пользователей определяется, когда список уже прочитан
        }

        static bool ReadJoin(JObj s, XmlElement e)
        {
            if (e.LocalName != "Identification") return false;
            JObj y = s.O("sys");
            string domain = T(e, "JoinDomain");
            if (domain.Length > 0)
            {
                y["netMode"] = "domain"; y["domain"] = domain; y["domOU"] = T(e, "MachineObjectOU");
                y["domUser"] = T(e, "Credentials/Username"); y["domPass"] = T(e, "Credentials/Password");
            }
            else if (T(e, "JoinWorkgroup").Length > 0) y["workgroup"] = T(e, "JoinWorkgroup");
            return true;
        }

        static bool ReadDns(JObj s, XmlElement interfaces)
        {
            XmlElement i = El(interfaces, "Interface");
            if (i == null) return false;
            JObj sp = s.O("sysprep");
            sp["dnsOn"] = true; sp["dnsIface"] = T(i, "Identifier");
            int n = 0;
            XmlElement order = El(i, "DNSServerSearchOrder");
            if (order != null) foreach (XmlElement ip in Els(order, "IpAddress")) if (++n <= 2) sp["dns" + n] = ip.InnerText.Trim();
            return true;
        }

        static bool ReadPeCommands(JObj s, XmlElement run, List<string> notes)
        {
            bool bypass = false, check = false, diskpart = false;
            int other = 0;
            JObj i = s.O("install");
            string[][] map = { new string[] { "tpm", "BypassTPMCheck" }, new string[] { "sb", "BypassSecureBootCheck" }, new string[] { "ram", "BypassRAMCheck" },
                               new string[] { "cpu", "BypassCPUCheck" }, new string[] { "storage", "BypassStorageCheck" } };
            foreach (XmlElement r in Els(run, "RunSynchronousCommand"))
            {
                string path = T(r, "Path");
                if (path.IndexOf("LabConfig", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foreach (string[] b in map) if (path.IndexOf(b[1], StringComparison.OrdinalIgnoreCase) >= 0) { i.O("bypass")[b[0]] = true; bypass = true; }
                }
                else if (path.IndexOf("Narrator.exe", StringComparison.OrdinalIgnoreCase) >= 0) s.O("sys")["narrator"] = true;
                else if (path.Contains("X:\\diskcheck")) check = true;
                else if (path.Contains("X:\\diskpart")) diskpart = true;
                else other++;
            }
            if (check) notes.Add("Проверка диска перед стиранием из файла не восстанавливается — включите её заново.");
            if (diskpart) notes.Add("Свой скрипт diskpart из файла не восстанавливается — задайте его заново.");
            if (other > 0) notes.Add("Команды этапа windowsPE не перенесены: " + other + ".");
            return bypass;
        }

        /// <summary>Разметка диска и выбор образа.</summary>
        static void ReadSetup(JObj s, XmlElement setup, XmlDocument d, List<string> notes)
        {
            JObj i = s.O("install");
            XmlElement image = El(El(setup, "ImageInstall"), "OSImage");
            XmlElement to = El(image, "InstallTo");
            int diskId = Int(T(to, "DiskID"), 0), winPart = Int(T(to, "PartitionID"), 0);
            if (image != null)
            {
                i["compact"] = T(image, "Compact") == "true";
                XmlElement meta = El(El(image, "InstallFrom"), "MetaData");
                if (T(meta, "Key") == "/IMAGE/INDEX") { i["editionMode"] = "index"; i["index"] = Int(T(meta, "Value"), 1); }
                else if (T(meta, "Key") == "/IMAGE/NAME") { i["editionMode"] = "name"; i["imageName"] = T(meta, "Value"); }
            }

            XmlElement config = El(setup, "DiskConfiguration");
            if (config == null) return;
            XmlElement system = null, data = null;
            foreach (XmlElement disk in Els(config, "Disk"))
            {
                if (system == null && (to == null || Int(T(disk, "DiskID"), 0) == diskId)) system = disk;
                else data = disk;
            }
            if (system == null || T(system, "WillWipeDisk") != "true") { notes.Add("Разметка диска без очистки не поддерживается — выбрана ручная."); return; }

            List<XmlElement> create = Els(El(system, "CreatePartitions"), "CreatePartition");
            List<XmlElement> modify = Els(El(system, "ModifyPartitions"), "ModifyPartition");
            bool uefi = create.Exists(delegate(XmlElement p) { return T(p, "Type") == "EFI"; });
            i["diskMode"] = uefi ? "uefi" : "bios";
            i["diskId"] = Int(T(system, "DiskID"), 0);
            i["recovery"] = false;
            for (int n = 0; n < create.Count; n++)
            {
                string order = T(create[n], "Order");
                XmlElement m = modify.Find(delegate(XmlElement p) { return T(p, "PartitionID") == order; });
                string typeId = T(m, "TypeID");
                int size = Int(T(create[n], "Size"), 0);
                if (typeId.StartsWith("DE94BBA4", StringComparison.OrdinalIgnoreCase) || typeId == "0x27") { i["recovery"] = true; i["recoverySize"] = size; }
                else if (T(create[n], "Type") == "EFI") i["efiSize"] = size;
                if (Int(order, 0) == winPart) i["winSize"] = T(create[n], "Extend") == "true" ? 0 : size;
                else if (Int(order, 0) > winPart && winPart > 0 && m != null)
                {
                    i["dataPart"] = true; i["dataLabel"] = T(m, "Label"); i["dataLetter"] = T(m, "Letter");
                }
            }
            if (data != null)
            {
                i["dataDisk"] = true; i["dataDiskId"] = Int(T(data, "DiskID"), 1);
                XmlElement m = El(El(data, "ModifyPartitions"), "ModifyPartition");
                if (m != null) { i["dataDiskLetter"] = T(m, "Letter"); i["dataLabel"] = T(m, "Label"); }
            }
        }

        /// <summary>Выбор редакции по ключу (когда образ не задан номером или именем). Зависит от версии Windows, поэтому читается после неё.</summary>
        static void ReadSetupEdition(JObj s, List<Comp> comps)
        {
            Comp setup = comps.Find(delegate(Comp c) { return c.Name == "Microsoft-Windows-Setup" && c.Pass == "windowsPE"; });
            if (setup == null) return;
            JObj i = s.O("install");
            XmlElement pk = El(El(setup.E, "UserData"), "ProductKey");
            string key = T(pk, "Key").ToUpperInvariant();
            if (pk == null) i["editionMode"] = "ask";
            else if (key.Length == 0) i["editionMode"] = T(pk, "WillShowUI") == "Never" ? "firmware" : "ask";
            else
            {
                string os = s.S("os");
                Ed ed = Cat.Editions.Find(delegate(Ed e) { return e.Key == key && Cat.Has(e.Os, os); });
                if (ed != null) i["edition"] = ed.Name;
                else if (key.Replace("0", "").Replace("-", "").Length == 0) i["editionMode"] = "ask";
                else { i["editionMode"] = "custom"; i["key"] = key; }
            }
        }

        static void ReadOs(JObj s, XmlDocument d, bool bypass, List<string> notes)
        {
            foreach (XmlNode n in d.ChildNodes)
            {
                if (!(n is XmlComment)) continue;
                Match m = Regex.Match(n.Value, "Windows (10|11)\\s*\\z");
                if (m.Success) { s["os"] = m.Groups[1].Value; return; }
            }
            if (bypass) s["os"] = "11";
            else notes.Add("Версию Windows по файлу определить нельзя — выбрана Windows " + s.S("os") + ".");
        }

        static void ReadCommands(JObj s, List<string[]> commands, Dictionary<string, string> files, List<string> notes)
        {
            foreach (string[] c in commands)
            {
                string phase = c[0], line = c[1], desc = c[2], kind = "exe", body = line;
                if (line.Length == 0) continue;
                if (files.Count > 0 && line.Contains("\\Panther\\")) continue;   // извлечение встроенных скриптов
                if (line.StartsWith("shutdown.exe /r", StringComparison.OrdinalIgnoreCase) && line.Contains("Setup finished")) { s.O("sys")["reboot"] = true; continue; }
                if (line.Contains("Stop-Process -Name explorer -Force") || line.Contains("\\RestartExplorer.ps1")) { s.O("sys")["restartExplorer"] = true; continue; }
                Match own = Regex.Match(line, Regex.Escape(Scripts) + "(custom_[0-9]+)\\.(ps1|cmd)", RegexOptions.IgnoreCase);
                string text;
                if (own.Success && files.TryGetValue(own.Value, out text))
                {
                    string name = Scripts + own.Groups[1].Value, source;
                    if (own.Groups[2].Value == "cmd") { kind = "cmd"; body = Regex.Replace(text, "^REM script\n@echo off\n", ""); }
                    else if (files.TryGetValue(name + ".reg", out source)) { kind = "reg"; body = source; }
                    else if (files.TryGetValue(name + ".vbs", out source)) { kind = "vbs"; body = source; }
                    else { kind = "ps"; body = text; }
                }
                else if (line.IndexOf(Scripts, StringComparison.OrdinalIgnoreCase) >= 0 && files.Count > 0) continue;   // служебный скрипт генератора
                JObj cmd = GenState.DefaultCmd();
                cmd["desc"] = desc; cmd["phase"] = phase; cmd["kind"] = kind; cmd["body"] = body;
                s.A("cmds").Add(cmd);
            }
        }

        /// <summary>Встроенный администратор и номер пользователя для автовхода.</summary>
        static void ReadAdmin(JObj s, Dictionary<string, string> files, List<string[]> commands)
        {
            bool enable = false;
            foreach (string f in files.Values) if (f.Contains("-500' } | Enable-LocalUser")) enable = true;
            foreach (string[] c in commands) if (Regex.IsMatch(c[1], "net(\\.exe)? user administrator .*/active:yes", RegexOptions.IgnoreCase)) enable = true;

            JObj al = s.O("autologon");
            string name = al.Has("name") ? al.S("name") : "";
            if (name.Length > 0)
            {
                List<JObj> users = s.Objs("users");
                int at = users.FindIndex(delegate(JObj u) { return string.Equals(u.S("name"), name, StringComparison.OrdinalIgnoreCase); });
                if (at >= 0) al["user"] = at;
                else if (Regex.IsMatch(name, "^(administrator|администратор)\\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) { al["user"] = -1; enable = true; }
                else al["on"] = false;
            }
            s.O("admin")["enable"] = enable;
        }

        static void AddXmlPart(JObj s, Comp c, List<XmlElement> elements)
        {
            List<string> text = new List<string>();
            foreach (XmlElement e in elements) text.Add(X.Ser(X.From(e), 0));
            JObj p = GenState.DefaultXmlPart();
            p["pass"] = c.Pass; p["component"] = c.Name; p["xml"] = string.Join("\n", text.ToArray());
            s.A("xmlparts").Add(p);
        }

        // ------------------------------------------------------------ обход XML (по местным именам, без пространств имён)

        static List<XmlElement> Els(XmlElement parent, string name)
        {
            List<XmlElement> r = new List<XmlElement>();
            if (parent != null) foreach (XmlNode n in parent.ChildNodes) { XmlElement e = n as XmlElement; if (e != null && (name == null || e.LocalName == name)) r.Add(e); }
            return r;
        }

        static XmlElement El(XmlElement parent, string name)
        {
            List<XmlElement> r = Els(parent, name);
            return r.Count > 0 ? r[0] : null;
        }

        /// <summary>Текст вложенного элемента по пути «A/B»; пустая строка, если его нет.</summary>
        static string T(XmlElement parent, string path)
        {
            foreach (string name in path.Split('/')) parent = El(parent, name);
            return parent == null ? "" : parent.InnerText.Trim();
        }

        static int Int(string s, int def)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }
    }
}
