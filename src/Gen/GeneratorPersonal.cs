// Дополнения Buba-Helper: личные настройки (внешний вид, регион) - машинные строки Tweaks.ps1 и строки для каждого пользователя.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace WinInstaller
{
    static partial class Generator
    {
        const string UserSoft = "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\";
        const string DefSoft = "HKU\\DefUser\\Software\\Microsoft\\Windows\\CurrentVersion\\";
        const string UserDesk = "HKCU:\\Control Panel\\Desktop";

        /// <summary>
        /// Строковое значение средствами PowerShell: кавычки внутри не портятся, как при передаче в reg.exe.
        /// Ключ создаётся, только если его нет: New-Item -Force на существующем ключе стирает его значения.
        /// </summary>
        static void PsSet(List<string> tl, string psKey, string name, string value)
        {
            PsKey(tl, psKey);
            PsValue(tl, psKey, name, value);
        }
        static void PsKey(List<string> tl, string psKey) { tl.Add("if (-not (Test-Path " + Q(psKey) + ")) { New-Item -Path " + Q(psKey) + " -Force | Out-Null }"); }
        static void PsValue(List<string> tl, string psKey, string name, string value) { tl.Add("Set-ItemProperty -Path " + Q(psKey) + " -Name " + Q(name) + " -Value " + Q(value) + " -Type String"); }

        static string UserSet(string key, string name, string value, string type) { return "SetReg " + Q(key) + " " + Q(name) + " " + value + " " + type; }
        static string UserDword(string key, string name, int value) { return UserSet(key, name, N(value), "DWord"); }
        static string UserStr(string key, string name, string value) { return UserSet(key, name, Q(value), "String"); }

        /// <summary>«#RRGGBB» → три байта; false, если строка не такая.</summary>
        static bool ParseColor(string s, out int r, out int g, out int b)
        {
            r = g = b = 0;
            Match m = Regex.Match((s ?? "").Trim(), "^#?([0-9A-Fa-f]{2})([0-9A-Fa-f]{2})([0-9A-Fa-f]{2})\\z");
            if (!m.Success) return false;
            r = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            g = int.Parse(m.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            b = int.Parse(m.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return true;
        }

        static string ByteArray(IEnumerable<int> bytes)
        {
            List<string> s = new List<string>();
            foreach (int x in bytes) s.Add(N(x));
            return "([byte[]](" + string.Join(",", s.ToArray()) + "))";
        }

        static void PersonalLines(JObj st, string os, List<string> tl, List<string> userAll, Func<string, bool> twOn, Func<string, string, string> addFile, Action<string, string, string> wn)
        {
            string geo = st.O("locale").S("geo");
            if (geo.Length > 0)
            {
                tl.Add("# Регион (страна) для новых пользователей");
                tl.Add(R("HKU\\DefUser\\Control Panel\\International\\Geo", "Nation", "REG_SZ", geo));
                tl.Add("");
                userAll.Add("Set-WinHomeLocation -GeoId " + geo);
            }
            JObj ui = st.O("ui");
            SearchBox(ui, tl, userAll, twOn, wn);
            TaskbarAndStart(ui, os, tl, addFile, wn);
            VisualEffects(ui, tl, userAll);
            DesktopAndFolders(ui, os, userAll, twOn, wn);
            Colors(ui, tl, userAll, twOn, wn);
            Backgrounds(st, tl, userAll, wn);
            Keyboard(ui, tl, twOn, wn);
        }

        static void SearchBox(JObj ui, List<string> tl, List<string> userAll, Func<string, bool> twOn, Action<string, string, string> wn)
        {
            string mode = ui.S("search");
            int v = mode == "hide" ? 0 : mode == "icon" ? 1 : mode == "box" ? 2 : mode == "label" ? 3 : -1;
            if (v < 0) return;
            if (twOn("nosearchbox") && v != 0) wn("Вид поиска на панели задач противоречит твику «скрыть поле поиска».", "look", "ui.search");
            tl.Add("# Поиск на панели задач");
            tl.Add(R(DefSoft + "Search", "SearchboxTaskbarMode", "REG_DWORD", N(v)));
            tl.Add("");
            userAll.Add(UserDword(UserSoft + "Search", "SearchboxTaskbarMode", v));
            userAll.Add(UserDword(UserSoft + "Search", "OnboardSearchboxOnTaskbar", 1));
        }

        const string EmptyTaskbarXml = @"<?xml version=""1.0"" encoding=""utf-8""?>
<LayoutModificationTemplate xmlns=""http://schemas.microsoft.com/Start/2014/LayoutModification"" xmlns:defaultlayout=""http://schemas.microsoft.com/Start/2014/FullDefaultLayout"" xmlns:start=""http://schemas.microsoft.com/Start/2014/StartLayout"" xmlns:taskbar=""http://schemas.microsoft.com/Start/2014/TaskbarLayout"" Version=""1"">
  <CustomTaskbarLayoutCollection PinListPlacement=""Replace"">
    <defaultlayout:TaskbarLayout>
      <taskbar:TaskbarPinList>
        <taskbar:DesktopApp DesktopApplicationLinkPath=""#leaveempty"" />
      </taskbar:TaskbarPinList>
    </defaultlayout:TaskbarLayout>
  </CustomTaskbarLayoutCollection>
</LayoutModificationTemplate>";

        const string EmptyTilesXml = @"<?xml version=""1.0"" encoding=""utf-8""?>
<LayoutModificationTemplate Version=""1"" xmlns=""http://schemas.microsoft.com/Start/2014/LayoutModification"">
  <LayoutOptions StartTileGroupCellWidth=""6"" />
  <DefaultLayoutOverride>
    <StartLayoutCollection>
      <StartLayout GroupCellWidth=""6"" xmlns=""http://schemas.microsoft.com/Start/2014/FullDefaultLayout"" />
    </StartLayoutCollection>
  </DefaultLayoutOverride>
</LayoutModificationTemplate>";

        static void TaskbarAndStart(JObj ui, string os, List<string> tl, Func<string, string, string> addFile, Action<string, string, string> wn)
        {
            string pins = ui.S("pins"), taskbar = null, taskbarPath = null;
            if (pins != "default")
            {
                string xml = pins == "empty" ? EmptyTaskbarXml : Norm(ui.S("pinsXml"));
                if (!IsXml(xml)) wn("Значки панели задач: это не XML (нужен LayoutModificationTemplate) — настройка пропущена.", "look", "ui.pinsXml");
                else
                {
                    string path = addFile("TaskbarLayout.xml", xml);
                    taskbar = xml; taskbarPath = path;
                    tl.Add("# Закреплённые значки панели задач (для новых пользователей)");
                    tl.Add(R("HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer", "LayoutXMLPath", "REG_EXPAND_SZ", path));
                    tl.Add("");
                }
            }
            string start = ui.S("startPins");
            if (start != "default")
            {
                if (os != "11") wn("Закреплённые значки «Пуска» из JSON есть только в Windows 11 — для Windows 10 используйте плитки.", "look", "ui.startPins");
                string json = start == "empty" ? "{\"pinnedList\":[]}" : Norm(ui.S("startJson")).Replace("\n", " ");
                bool ok = true;
                try { ok = Json.Parse(json) is JObj; } catch (Exception) { ok = false; }
                if (!ok) wn("Закреплённые значки «Пуска»: это не JSON (пример: {\"pinnedList\":[]}) — настройка пропущена.", "look", "ui.startJson");
                else if (os == "11")
                {
                    const string Key = "HKLM:\\SOFTWARE\\Microsoft\\PolicyManager\\current\\device\\Start";
                    tl.Add("# Закреплённые значки меню «Пуск» (Windows 11)");
                    PsSet(tl, Key, "ConfigureStartPins", json);   // не через reg.exe: он портит кавычки
                    tl.Add("");
                }
            }
            string tiles = ui.S("tiles"), tilesXml = null;
            if (tiles != "default")
            {
                if (os != "10") wn("Плитки «Пуска» есть только в Windows 10.", "look", "ui.tiles");
                string xml = tiles == "empty" ? EmptyTilesXml : Norm(ui.S("tilesXml"));
                if (!IsXml(xml)) wn("Плитки «Пуска»: это не XML (см. Export-StartLayout) — настройка пропущена.", "look", "ui.tilesXml");
                else tilesXml = xml;
            }
            // Windows 10 берёт макет из файла в профиле по умолчанию, и туда же должны попасть значки панели задач:
            // одного пути LayoutXMLPath в реестре для них недостаточно.
            if (os == "10" && (tilesXml != null || taskbar != null))
            {
                string source = tilesXml == null ? taskbarPath : addFile("StartLayout.xml", taskbar == null ? tilesXml : WithTaskbar(tilesXml, taskbar));
                tl.Add("# Макет меню «Пуск» и панели задач (Windows 10) в профиле по умолчанию");
                tl.Add("$shell = 'C:\\Users\\Default\\AppData\\Local\\Microsoft\\Windows\\Shell'");
                tl.Add("New-Item -ItemType Directory -Force $shell | Out-Null");
                tl.Add("Copy-Item -LiteralPath " + Q(source) + " -Destination \"$shell\\LayoutModification.xml\" -Force");
                tl.Add("");
            }
        }

        /// <summary>Макет «Пуска», в котором раздел панели задач заменён разделом из макета панели задач.</summary>
        static string WithTaskbar(string startXml, string taskbarXml)
        {
            const string Section = "CustomTaskbarLayoutCollection";
            XmlDocument start = new XmlDocument(), bar = new XmlDocument();
            start.LoadXml(startXml); bar.LoadXml(taskbarXml);
            XmlNode from = bar.DocumentElement.ChildNodes.Cast<XmlNode>().FirstOrDefault(n => n.LocalName == Section);
            if (from == null) return startXml;
            foreach (XmlNode old in start.DocumentElement.ChildNodes.Cast<XmlNode>().Where(n => n.LocalName == Section).ToList())
                start.DocumentElement.RemoveChild(old);
            start.DocumentElement.AppendChild(start.ImportNode(from, true));
            return start.OuterXml;
        }

        static void VisualEffects(JObj ui, List<string> tl, List<string> userAll)
        {
            string mode = ui.S("effects");
            if (mode == "default") return;
            JObj fx = ui.O("fx");
            Dictionary<string, bool> on = new Dictionary<string, bool>();
            foreach (string[] e in GenExtras.Effects) on[e[0]] = mode == "appearance" || (mode == "custom" && fx.B(e[0]));
            tl.Add("# Визуальные эффекты: значения по умолчанию для всех пользователей");
            foreach (string[] e in GenExtras.Effects)
                tl.Add(R("HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\VisualEffects\\" + e[0], "DefaultValue", "REG_DWORD", on[e[0]] ? "1" : "0"));
            tl.Add("");

            // маска UserPreferencesMask: за основу «быстродействие», включённые эффекты добавляют свои биты
            int[] mask = { 0x90, 0x12, 0x03, 0x80, 0x10, 0, 0, 0 };
            if (on["MenuAnimation"]) mask[0] |= 0x02;
            if (on["ComboBoxAnimation"]) mask[0] |= 0x04;
            if (on["ListBoxSmoothScrolling"]) mask[0] |= 0x08;
            if (on["SelectionFade"]) mask[1] |= 0x04;
            if (on["TooltipAnimation"]) mask[1] |= 0x08;
            if (on["CursorShadow"]) mask[1] |= 0x20;
            if (on["DropShadow"]) mask[2] |= 0x04;
            if (on["ControlAnimations"]) mask[4] |= 0x02;

            userAll.Add(UserDword(UserSoft + "Explorer\\VisualEffects", "VisualFXSetting", mode == "appearance" ? 1 : mode == "performance" ? 2 : 3));
            userAll.Add(UserSet(UserDesk, "UserPreferencesMask", ByteArray(mask), "Binary"));
            userAll.Add(UserStr(UserDesk + "\\WindowMetrics", "MinAnimate", on["AnimateMinMax"] ? "1" : "0"));
            userAll.Add(UserStr(UserDesk, "DragFullWindows", on["DragFullWindows"] ? "1" : "0"));
            userAll.Add(UserStr(UserDesk, "FontSmoothing", on["FontSmoothing"] ? "2" : "0"));
            userAll.Add(UserDword(UserSoft + "Explorer\\Advanced", "TaskbarAnimations", on["TaskbarAnimations"] ? 1 : 0));
            userAll.Add(UserDword(UserSoft + "Explorer\\Advanced", "IconsOnly", on["ThumbnailsOrIcon"] ? 0 : 1));
            userAll.Add(UserDword(UserSoft + "Explorer\\Advanced", "ListviewAlphaSelect", on["ListviewAlphaSelect"] ? 1 : 0));
            userAll.Add(UserDword(UserSoft + "Explorer\\Advanced", "ListviewShadow", on["ListviewShadow"] ? 1 : 0));
            userAll.Add(UserDword("HKCU:\\Software\\Microsoft\\Windows\\DWM", "EnableAeroPeek", on["DWMAeroPeekEnabled"] ? 1 : 0));
            userAll.Add(UserDword("HKCU:\\Software\\Microsoft\\Windows\\DWM", "AlwaysHibernateThumbnails", on["DWMSaveThumbnailEnabled"] ? 1 : 0));
        }

        static void DesktopAndFolders(JObj ui, string os, List<string> userAll, Func<string, bool> twOn, Action<string, string, string> wn)
        {
            if (ui.S("icons") == "custom")
            {
                if (twOn("deskicons") || twOn("admindeskicons")) wn("Значки рабочего стола заданы и твиком, и списком — итог зависит от обоих.", "look", "ui.icons");
                JObj set = ui.O("iconSet");
                foreach (string view in new string[] { "NewStartPanel", "ClassicStartMenu" })
                    foreach (string[] d in GenExtras.DeskIcons)
                        userAll.Add(UserDword(UserSoft + "Explorer\\HideDesktopIcons\\" + view, d[2], set.B(d[0]) ? 0 : 1));
            }
            if (ui.S("folders") == "custom")
            {
                if (os != "11") wn("Папки рядом с кнопкой питания в «Пуске» настраиваются только в Windows 11.", "look", "ui.folders");
                else
                {
                    List<byte> bytes = new List<byte>();
                    JObj set = ui.O("folderSet");
                    foreach (string[] f in GenExtras.StartFolders) if (set.B(f[0])) bytes.AddRange(Convert.FromBase64String(f[2]));
                    userAll.Add(UserSet(UserSoft + "Start", "VisiblePlaces", "([Convert]::FromBase64String('" + Convert.ToBase64String(bytes.ToArray()) + "'))", "Binary"));
                }
            }
        }

        static void Colors(JObj ui, List<string> tl, List<string> userAll, Func<string, bool> twOn, Action<string, string, string> wn)
        {
            if (!ui.B("colors")) return;
            if (twOn("dark")) wn("Цвета заданы и твиком «Тёмная тема», и разделом цветов — сработает раздел цветов.", "look", "ui.colors");
            int system = ui.S("themeSystem") == "light" ? 1 : 0, apps = ui.S("themeApps") == "light" ? 1 : 0;
            int start = ui.B("accentStart") ? 1 : 0, title = ui.B("accentTitle") ? 1 : 0, transparency = ui.B("transparency") ? 1 : 0;
            string[][] personalize = {
                new string[] { "SystemUsesLightTheme", N(system) }, new string[] { "AppsUseLightTheme", N(apps) },
                new string[] { "ColorPrevalence", N(start) }, new string[] { "EnableTransparency", N(transparency) } };
            tl.Add("# Цвета оформления для новых пользователей");
            foreach (string[] p in personalize)
            {
                tl.Add(R(DefSoft + "Themes\\Personalize", p[0], "REG_DWORD", p[1]));
                userAll.Add(UserSet(UserSoft + "Themes\\Personalize", p[0], p[1], "DWord"));
            }
            tl.Add(R("HKU\\DefUser\\Software\\Microsoft\\Windows\\DWM", "ColorPrevalence", "REG_DWORD", N(title)));
            userAll.Add(UserDword("HKCU:\\Software\\Microsoft\\Windows\\DWM", "ColorPrevalence", title));
            tl.Add("");

            int r, g, b;
            if (!ParseColor(ui.S("accent"), out r, out g, out b)) { wn("Акцентный цвет нужно указать в виде #RRGGBB — цвет не изменён.", "look", "ui.accent"); return; }
            int abgr = unchecked((int)(0xFF000000u | (uint)(b << 16) | (uint)(g << 8) | (uint)r));
            userAll.Add(UserDword("HKCU:\\Software\\Microsoft\\Windows\\DWM", "AccentColor", abgr));
            userAll.Add(UserDword(UserSoft + "Explorer\\Accent", "AccentColorMenu", abgr));
            userAll.Add(UserDword(UserSoft + "Explorer\\Accent", "StartColorMenu", abgr));
            // палитра из 8 цветов RGBA: оттенки акцентного (в процентах: плюс - светлее, минус - темнее), сам цвет - 4-й, 6-й и 8-й
            List<int> palette = new List<int>();
            foreach (int shade in new int[] { 60, 40, 20, 0, -20, 0, -60, 0 })
            {
                foreach (int v in new int[] { r, g, b }) palette.Add(shade >= 0 ? v + (255 - v) * shade / 100 : v * (100 + shade) / 100);
                palette.Add(255);
            }
            userAll.Add(UserSet(UserSoft + "Explorer\\Accent", "AccentPalette", ByteArray(palette), "Binary"));
        }

        static void Backgrounds(JObj st, List<string> tl, List<string> userAll, Action<string, string, string> wn)
        {
            JObj ui = st.O("ui");
            string color = ui.S("wallColor").Trim();
            if (color.Length > 0)
            {
                int r, g, b;
                if (!ParseColor(color, out r, out g, out b)) wn("Цвет рабочего стола нужно указать в виде #RRGGBB.", "look", "ui.wallColor");
                else if (st.O("wall").B("on")) wn("Заданы и картинка, и цвет рабочего стола — используется картинка.", "look", "ui.wallColor");
                else
                {
                    string rgb = N(r) + " " + N(g) + " " + N(b);
                    tl.Add("# Рабочий стол сплошным цветом");
                    tl.Add(R("HKU\\DefUser\\Control Panel\\Colors", "Background", "REG_SZ", rgb));
                    tl.Add(R("HKU\\DefUser\\Control Panel\\Desktop", "WallPaper", "REG_SZ", ""));
                    tl.Add("");
                    userAll.Add(UserStr("HKCU:\\Control Panel\\Colors", "Background", rgb));
                    userAll.Add(UserStr(UserDesk, "WallPaper", ""));
                    userAll.Add(UserDword(UserSoft + "Explorer\\Wallpapers", "BackgroundType", 1));
                    // при самом первом входе цвета уже прочитаны до запуска этого скрипта: применяем сразу
                    userAll.Add("Add-Type -Namespace Buba -Name Desktop -MemberDefinition '[DllImport(\"user32.dll\")] public static extern bool SetSysColors(int count, int[] elements, int[] colors); [DllImport(\"user32.dll\", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int action, int param, string value, int flags);'");
                    userAll.Add("[Buba.Desktop]::SystemParametersInfo(0x14, 0, '', 3) | Out-Null");
                    userAll.Add("[Buba.Desktop]::SetSysColors(1, [int[]]@(1), [int[]]@(" + N(b * 65536 + g * 256 + r) + ")) | Out-Null");
                }
            }
            string image = ui.S("lockImage").Trim();
            if (image.Length > 0)
            {
                if (!Regex.IsMatch(image, "^[A-Za-z]:\\\\.+")) wn("Экран блокировки: укажите полный путь к картинке в образе, например C:\\Script\\lock.jpg.", "look", "ui.lockImage");
                else
                {
                    const string Csp = "HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\PersonalizationCSP";
                    tl.Add("# Картинка экрана блокировки");
                    tl.Add(R(Csp, "LockScreenImagePath", "REG_SZ", image));
                    tl.Add(R(Csp, "LockScreenImageUrl", "REG_SZ", image));
                    tl.Add(R(Csp, "LockScreenImageStatus", "REG_DWORD", "1"));
                    tl.Add("");
                }
            }
        }

        static void Keyboard(JObj ui, List<string> tl, Func<string, bool> twOn, Action<string, string, string> wn)
        {
            if (ui.B("keys"))
            {
                if (twOn("numlock") && !ui.B("numOn")) wn("Состояние Num Lock задано и твиком, и разделом клавиш — сработает раздел клавиш.", "look", "ui.keys");
                string indicators = N((ui.B("capsOn") ? 1 : 0) | (ui.B("numOn") ? 2 : 0) | (ui.B("scrollOn") ? 4 : 0));
                tl.Add("# Начальное состояние Caps Lock, Num Lock и Scroll Lock");
                tl.Add(R("HKU\\DefUser\\Control Panel\\Keyboard", "InitialKeyboardIndicators", "REG_SZ", indicators));
                tl.Add(R("HKU\\.DEFAULT\\Control Panel\\Keyboard", "InitialKeyboardIndicators", "REG_SZ", indicators));
                List<int> codes = new List<int>();
                if (ui.B("capsIgnore")) codes.Add(0x3A);
                if (ui.B("numIgnore")) codes.Add(0x45);
                if (ui.B("scrollIgnore")) codes.Add(0x46);
                if (codes.Count > 0)
                {
                    // «Scancode Map»: версия, флаги, число записей (с завершающей), пары «куда, откуда», ноль
                    List<int> map = new List<int>(new int[] { 0, 0, 0, 0, 0, 0, 0, 0, codes.Count + 1, 0, 0, 0 });
                    foreach (int c in codes) { map.Add(0); map.Add(0); map.Add(c); map.Add(0); }
                    for (int i = 0; i < 4; i++) map.Add(0);
                    tl.Add("# Отключённые клавиши-переключатели");
                    tl.Add("Set-ItemProperty -Path 'HKLM:\\SYSTEM\\CurrentControlSet\\Control\\Keyboard Layout' -Name 'Scancode Map' -Type Binary -Value " + ByteArray(map));
                }
                tl.Add("");
            }
            if (ui.B("sticky"))
            {
                if (twOn("sticky")) wn("Залипание клавиш задано и твиком, и подробной настройкой — сработает подробная настройка.", "look", "ui.sticky");
                int flags = 2 | 8;   // функция доступна, перед включением спрашивать подтверждение
                string[][] bits = { new string[] { "stickyHotkey", "4" }, new string[] { "stickySound", "16" }, new string[] { "stickyIndicator", "32" },
                                    new string[] { "stickyFeedback", "64" }, new string[] { "stickyTristate", "128" }, new string[] { "stickyTwoKeys", "256" } };
                foreach (string[] bit in bits) if (ui.B(bit[0])) flags |= ParseInt(bit[1]);
                tl.Add("# Залипание клавиш");
                tl.Add(R("HKU\\DefUser\\Control Panel\\Accessibility\\StickyKeys", "Flags", "REG_SZ", N(flags)));
                tl.Add(R("HKU\\.DEFAULT\\Control Panel\\Accessibility\\StickyKeys", "Flags", "REG_SZ", N(flags)));
                tl.Add("");
            }
        }
    }
}
