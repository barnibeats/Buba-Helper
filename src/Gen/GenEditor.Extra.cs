// Редактор файла ответов: страница «Внешний вид» и карточки дополнительных возможностей на остальных страницах.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace WinInstaller
{
    partial class GenEditor
    {
        string UiS(string key) { return St.O("ui").S(key); }

        // ------------------------------------------------------------ внешний вид

        void PageLook()
        {
            GPage p = AddPage("look", "Внешний вид", "palette");
            Func<bool> w10 = delegate() { return Os == "10"; }, w11 = delegate() { return Os == "11"; };

            RowCtx x = AddCard(p, "Панель задач", null).Ctx;
            Note(x, "Настройки этой страницы применяются к новым пользователям и по умолчанию выключены.");
            Sel(x, B("ui.search"), "Поиск на панели задач", Opts("default", "Как в Windows", "hide", "Скрыть", "icon", "Только значок", "box", "Поле поиска", "label", "Значок и подпись"), half: true);
            Sel(x, B("ui.pins"), "Закреплённые значки", Opts("default", "Как в Windows", "empty", "Убрать все", "xml", "Свой список (XML)"), half: true);
            Txt(x, B("ui.pinsXml"), "LayoutModificationTemplate с разделом CustomTaskbarLayoutCollection", lines: 8, vis: delegate() { return UiS("pins") == "xml"; });

            x = AddCard(p, "Меню «Пуск»", null).Ctx;
            Sel(x, B("ui.startPins"), "Закреплённые значки (Windows 11)", Opts("default", "Как в Windows", "empty", "Убрать все", "json", "Свой список (JSON)"), half: true, vis: w11);
            Txt(x, B("ui.startJson"), "JSON, например {\"pinnedList\":[{\"desktopAppId\":\"MSEdge\"}]}", "Получить с настроенного компьютера: Export-StartLayout -Path start.json", lines: 6, vis: delegate() { return w11() && UiS("startPins") == "json"; });
            Sel(x, B("ui.tiles"), "Плитки (Windows 10)", Opts("default", "Как в Windows", "empty", "Убрать все", "xml", "Свой макет (XML)"), half: true, vis: w10);
            Txt(x, B("ui.tilesXml"), "XML из Export-StartLayout", lines: 8, vis: delegate() { return w10() && UiS("tiles") == "xml"; });
            Sel(x, B("ui.folders"), "Папки рядом с кнопкой питания (Windows 11)", Opts("default", "Как в Windows", "custom", "Выбрать"), vis: w11);
            foreach (string[] f in GenExtras.StartFolders)
                Chk(x, BMap("ui.folderSet", f[0], null), f[1], half: true, vis: delegate() { return w11() && UiS("folders") == "custom"; });

            x = AddCard(p, "Визуальные эффекты", null).Ctx;
            Sel(x, B("ui.effects"), "Набор", Opts("default", "Как в Windows", "appearance", "Наилучший вид", "performance", "Наилучшее быстродействие", "custom", "Выбрать вручную"));
            foreach (string[] e in GenExtras.Effects)
                Chk(x, BMap("ui.fx", e[0], null), e[1], half: true, vis: delegate() { return UiS("effects") == "custom"; });

            x = AddCard(p, "Значки рабочего стола", null).Ctx;
            Sel(x, B("ui.icons"), "Какие значки показывать", Opts("default", "Как в Windows", "custom", "Выбрать (остальные будут скрыты)"));
            foreach (string[] d in GenExtras.DeskIcons)
                Chk(x, BMap("ui.iconSet", d[0], null), d[1], half: true, vis: delegate() { return UiS("icons") == "custom"; });

            x = AddCard(p, "Цвета", null).Ctx;
            Func<bool> col = delegate() { return St.O("ui").B("colors"); };
            Chk(x, B("ui.colors"), "Задать тему и акцентный цвет");
            Sel(x, B("ui.themeSystem"), "Тема Windows (панель задач, «Пуск»)", Opts("dark", "Тёмная", "light", "Светлая"), half: true, vis: col);
            Sel(x, B("ui.themeApps"), "Тема приложений", Opts("light", "Светлая", "dark", "Тёмная"), half: true, vis: col);
            Txt(x, B("ui.accent"), "Акцентный цвет (#RRGGBB)", half: true, vis: col, ph: "#0078D4");
            Chk(x, B("ui.accentStart"), "Акцентный цвет на панели задач и в «Пуске»", vis: col);
            Chk(x, B("ui.accentTitle"), "Акцентный цвет в заголовках окон", vis: col);
            Chk(x, B("ui.transparency"), "Эффекты прозрачности", vis: col);

            x = AddCard(p, "Фон рабочего стола и экрана блокировки", null).Ctx;
            Txt(x, B("ui.wallColor"), "Рабочий стол сплошным цветом (#RRGGBB, пусто = не менять)", "Картинка задаётся на странице «Рабочий стол и ярлыки».", true, null, "#102030");
            Txt(x, B("ui.lockImage"), "Картинка экрана блокировки (полный путь в образе)", half: true, ph: "C:\\Script\\lock.jpg");

            x = AddCard(p, "Клавиши Caps Lock, Num Lock, Scroll Lock и залипание", null).Ctx;
            Func<bool> keys = delegate() { return St.O("ui").B("keys"); }, sticky = delegate() { return St.O("ui").B("sticky"); };
            Chk(x, B("ui.keys"), "Задать начальное состояние клавиш-переключателей");
            Chk(x, B("ui.capsOn"), "Caps Lock включён", half: true, vis: keys);
            Chk(x, B("ui.capsIgnore"), "Отключить клавишу Caps Lock", half: true, vis: keys);
            Chk(x, B("ui.numOn"), "Num Lock включён", half: true, vis: keys);
            Chk(x, B("ui.numIgnore"), "Отключить клавишу Num Lock", half: true, vis: keys);
            Chk(x, B("ui.scrollOn"), "Scroll Lock включён", half: true, vis: keys);
            Chk(x, B("ui.scrollIgnore"), "Отключить клавишу Scroll Lock", half: true, vis: keys);
            Chk(x, B("ui.sticky"), "Настроить залипание клавиш подробно", "Если флажки ниже не отмечены, залипание выключено, но его можно включить в «Параметрах».");
            string[][] flags = { new string[] { "stickyHotkey", "Включать пятикратным нажатием Shift" }, new string[] { "stickySound", "Звук при включении" },
                new string[] { "stickyIndicator", "Значок в области уведомлений" }, new string[] { "stickyFeedback", "Звук при нажатии клавиши-модификатора" },
                new string[] { "stickyTristate", "Двойное нажатие закрепляет клавишу" }, new string[] { "stickyTwoKeys", "Выключать при нажатии двух клавиш сразу" } };
            foreach (string[] f in flags) Chk(x, B("ui." + f[0]), f[1], half: true, vis: sticky);
        }

        // ------------------------------------------------------------ карточки на других страницах

        void CardDiskCheck(GPage p)
        {
            RowCtx x = AddCard(p, "Проверка диска перед стиранием", delegate() { return IsClean && St.O("install").S("diskMode") != "manual"; }).Ctx;
            Func<bool> on = delegate() { return St.O("install").O("check").B("on"); };
            Note(x, "Защита от установки «не на тот диск»: если диск не проходит проверку, компьютер выключается, ничего не стирая.");
            Chk(x, B("install.check.confirm"), "Спрашивать подтверждение перед стиранием (набрать число с экрана)", "Установка перестаёт быть полностью автоматической.");
            Chk(x, B("install.check.on"), "Проверять диск по условиям");
            Chk(x, B("install.check.notUsb"), "Не стирать USB-диски", vis: on);
            Chk(x, B("install.check.empty"), "Стирать только пустой диск (без разделов)", vis: on);
            Num(x, B("install.check.minGb"), "Размер не меньше, ГБ (0 — не проверять)", 0, 1000000, null, true, on);
            Num(x, B("install.check.maxGb"), "Размер не больше, ГБ (0 — не проверять)", 0, 1000000, null, true, on);
        }

        void CardOem(GPage p)
        {
            RowCtx x = AddCard(p, "Сведения о производителе (OEM)", null).Ctx;
            Note(x, "Показываются в свойствах системы. Пустые поля не записываются.");
            Txt(x, B("oem.maker"), "Производитель", half: true);
            Txt(x, B("oem.model"), "Модель", half: true);
            Txt(x, B("oem.url"), "Сайт поддержки", half: true);
            Txt(x, B("oem.phone"), "Телефон поддержки", half: true);
            Txt(x, B("oem.hours"), "Часы работы поддержки", half: true);
            Txt(x, B("oem.logo"), "Логотип: .bmp 120×120 (полный путь в образе)", half: true, ph: "C:\\Script\\logo.bmp");
        }

        void CardPaging(GPage p)
        {
            RowCtx x = AddCard(p, "Файл подкачки", null).Ctx;
            Func<bool> custom = delegate() { return St.O("paging").S("mode") == "custom"; };
            Sel(x, B("paging.mode"), "Размер", Opts("auto", "Управляет Windows", "custom", "Задать размер", "none", "Без файла подкачки"));
            Num(x, B("paging.min"), "Начальный размер, МБ", 16, 1048576, null, true, custom);
            Num(x, B("paging.max"), "Максимальный размер, МБ", 16, 1048576, null, true, custom);
        }

        void CardPolicy(GPage p)
        {
            RowCtx x = AddCard(p, "Политика паролей и блокировки", null).Ctx;
            Num(x, B("policy.pwdDays"), "Менять пароль каждые, дней (0 — не задавать)", 0, 999);
            Func<bool> lockOn = delegate() { return St.O("policy").B("lockCustom"); };
            Chk(x, B("policy.lockCustom"), "Своя блокировка после неверных паролей");
            Num(x, B("policy.lockTries"), "Попыток до блокировки (0 — не блокировать)", 0, 999, null, false, lockOn);
            Num(x, B("policy.lockWindow"), "Окно подсчёта попыток, мин", 1, 99999, null, true, lockOn);
            Num(x, B("policy.lockTime"), "Длительность блокировки, мин", 1, 99999, null, true, lockOn);
        }

        void CardVmTools(GPage p)
        {
            RowCtx x = AddCard(p, "Инструменты виртуальной машины (при первом входе)", null).Ctx;
            Note(x, "Подключите к виртуальной машине диск с инструментами: при первом входе установщик с него запустится сам.");
            Chk(x, B("vm.vbox"), "VirtualBox Guest Additions", half: true);
            Chk(x, B("vm.vmware"), "VMware Tools", half: true);
            Chk(x, B("vm.virtio"), "VirtIO Guest Tools (QEMU, Proxmox)", half: true);
            Chk(x, B("vm.parallels"), "Parallels Tools", half: true);
        }

        void CardAppLocker(GPage p)
        {
            RowCtx x = AddCard(p, "AppLocker", null).Ctx;
            Note(x, "Правила, какие программы можно запускать. Вставьте XML, выгруженный из настроенного компьютера: Get-AppLockerPolicy -Local -Xml. Ошибка в правилах может запретить запуск нужных программ — проверьте на виртуальной машине.");
            Txt(x, B("applocker"), "Политика AppLocker (XML)", lines: 6, ph: "<AppLockerPolicy Version=\"1\">…</AppLockerPolicy>");
        }

        void CardXmlParts(GPage p)
        {
            GCard c = AddCard(p, "Свои фрагменты XML", null);
            Note(c.Ctx, "Для параметров, которых нет в программе: укажите проход, компонент и сами элементы (без тега component). Параметр, который уже задан программой, повторно не добавляется.");
            ListEditor(c, "xmlparts", "+ Добавить фрагмент XML", "");
        }

        // ------------------------------------------------------------ импорт autounattend.xml

        void ImportXmlDialog()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Файл ответов (*.xml)|*.xml|Все файлы|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    List<string> notes = new List<string>();
                    JObj imported = GenImport.Import(File.ReadAllText(d.FileName, Encoding.UTF8), notes);
                    if (imported == null) { MessageBox.Show(this, string.Join("\n", notes.ToArray()), "Импорт файла ответов"); return; }
                    if (MessageBox.Show(this, "Заменить все текущие настройки настройками из файла?", "Импорт файла ответов", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    St = imported;
                    LoadAll();
                    string msg = "Настройки перенесены из файла.";
                    for (int i = 0; i < notes.Count && i < 12; i++) msg += "\n\n" + notes[i];
                    if (notes.Count > 12) msg += "\n\n…";
                    MessageBox.Show(this, msg, "Импорт файла ответов");
                }
                catch (Exception ex) { MessageBox.Show(this, "Не удалось импортировать файл: " + ex.Message, "Импорт файла ответов"); }
            }
        }
    }
}
