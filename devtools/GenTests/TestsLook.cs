// D. Внешний вид: поиск, панель задач и «Пуск», эффекты, значки, цвета, обои цветом, экран блокировки, клавиши.
using System.Linq;
using WinInstaller;

static partial class Tests
{
    static Out Look(System.Action<JObj> cfg, string os = "10") { return Gen(s => cfg(s.O("ui")), os); }

    [Test] static void Look_SearchBoxMode()
    {
        Out o = Look(u => u["search"] = "icon");
        Has(o.Script("UserSetup.ps1"), "'SearchboxTaskbarMode' 1 DWord");
        Has(o.Script("Tweaks.ps1"), "'SearchboxTaskbarMode' REG_DWORD '1'");
        Has(Look(u => u["search"] = "label").Script("UserSetup.ps1"), "'SearchboxTaskbarMode' 3 DWord");
        True(Gen(s => { s.O("ui")["search"] = "icon"; s.O("tweaks")["nosearchbox"] = true; }).Warned("поиск"), "конфликт с твиком скрытия поиска");
    }

    [Test] static void Look_TaskbarPins()
    {
        Out o = Look(u => u["pins"] = "empty");
        Has(o.Script("TaskbarLayout.xml"), "PinListPlacement=\"Replace\"");
        Has(o.Script("Tweaks.ps1"), "LayoutXMLPath");
        Has(Look(u => { u["pins"] = "xml"; u["pinsXml"] = "<LayoutModificationTemplate Version=\"1\"/>"; }).Script("TaskbarLayout.xml"), "Version=\"1\"");
        o = Look(u => { u["pins"] = "xml"; u["pinsXml"] = "<broken"; });
        True(o.Script("TaskbarLayout.xml") == null && o.Warned("XML"), "неверный XML не применяется");
    }

    [Test] static void Look_StartPinsAndTiles()
    {
        Out o = Look(u => u["startPins"] = "empty", "11");
        Has(o.Script("Tweaks.ps1"), "ConfigureStartPins");
        // New-Item -Force на существующем ключе стирает его значения - создаём только отсутствующий
        Has(o.Script("Tweaks.ps1"), "if (-not (Test-Path 'HKLM:\\SOFTWARE\\Microsoft\\PolicyManager\\current\\device\\Start')) { New-Item");
        Has(o.Script("Tweaks.ps1"), "{\"pinnedList\":[]}");
        Has(Look(u => { u["startPins"] = "json"; u["startJson"] = "{\n \"pinnedList\": [ {\"desktopAppId\":\"MSEdge\"} ]\n}"; }, "11").Script("Tweaks.ps1"), "MSEdge");
        True(Look(u => { u["startPins"] = "json"; u["startJson"] = "{oops"; }, "11").Warned("JSON"), "неверный JSON");
        o = Look(u => u["tiles"] = "empty", "10");
        Has(o.Script("StartLayout.xml"), "StartLayoutCollection");
        Has(o.Script("Tweaks.ps1"), "LayoutModification.xml");
        True(Look(u => u["tiles"] = "empty", "11").Warned("Windows 10"), "плитки только в Windows 10");
        True(Look(u => u["startPins"] = "empty", "10").Warned("Windows 11"), "закреплённые только в Windows 11");
    }

    [Test] static void Look_VisualEffects()
    {
        Out o = Look(u => u["effects"] = "performance");
        string s = o.Script("UserSetup.ps1");
        Has(s, "'VisualFXSetting' 2 DWord");
        Has(s, "[byte[]](144,18,3,128,16,0,0,0)");         // маска «наилучшее быстродействие»
        Has(s, "'MinAnimate' '0' String");
        Has(o.Script("Tweaks.ps1"), "VisualEffects\\FontSmoothing");
        s = Look(u => u["effects"] = "appearance").Script("UserSetup.ps1");
        Has(s, "[byte[]](158,62,7,128,18,0,0,0)");         // маска «наилучший вид»
        Has(s, "'VisualFXSetting' 1 DWord");
        s = Look(u => { u["effects"] = "custom"; u.O("fx")["MenuAnimation"] = false; }).Script("UserSetup.ps1");
        Has(s, "'VisualFXSetting' 3 DWord");
        Has(s, "[byte[]](156,62,7,128,18,0,0,0)");
    }

    [Test] static void Look_DesktopIconsAndStartFolders()
    {
        Out o = Look(u => { u["icons"] = "custom"; u.O("iconSet")["thispc"] = true; });
        string s = o.Script("UserSetup.ps1");
        Has(s, "NewStartPanel' '{20d04fe0-3aea-1069-a2d8-08002b30309d}' 0 DWord");
        Has(s, "ClassicStartMenu' '{645ff040-5081-101b-9f08-00aa002f954e}' 1 DWord");
        o = Look(u => { u["folders"] = "custom"; u.O("folderSet")["settings"] = true; }, "11");
        Has(o.Script("UserSetup.ps1"), "'VisiblePlaces' ([Convert]::FromBase64String('hghzUqpRQ0Kfeyd2WEZZ1A==')) Binary");
    }

    [Test] static void Look_Colors()
    {
        Out o = Look(u => { u["colors"] = true; u["themeSystem"] = "dark"; u["themeApps"] = "light"; u["accent"] = "#112233"; u["accentStart"] = true; u["transparency"] = false; });
        string s = o.Script("UserSetup.ps1");
        Has(s, "'SystemUsesLightTheme' 0 DWord");
        Has(s, "'AppsUseLightTheme' 1 DWord");
        Has(s, "'EnableTransparency' 0 DWord");
        Has(s, "'ColorPrevalence' 1 DWord");
        Has(s, "'AccentColorMenu' -13426159 DWord");        // 0xFF332211 со знаком
        True(Look(u => { u["colors"] = true; u["accent"] = "red"; }).Warned("цвет"), "неверный цвет");
    }

    [Test] static void Look_SolidWallpaperAndLockScreen()
    {
        Out o = Look(u => { u["wallColor"] = "#102030"; u["lockImage"] = "C:\\Script\\lock.jpg"; });
        Has(o.Script("UserSetup.ps1"), "'Background' '16 32 48' String");
        Has(o.Script("Tweaks.ps1"), "LockScreenImagePath");
        Has(o.Script("Tweaks.ps1"), "C:\\Script\\lock.jpg");
        True(Look(u => u["lockImage"] = "lock.jpg").Warned("Экран блокировки"), "нужен полный путь");
        True(Gen(s => { s.O("ui")["wallColor"] = "#102030"; s.O("wall")["on"] = true; s.O("wall")["path"] = "C:\\a.jpg"; }).Warned("картинка"), "картинка и цвет одновременно");
    }

    [Test] static void Look_LockKeysAndStickyKeys()
    {
        Out o = Look(u => { u["keys"] = true; u["numOn"] = true; u["capsIgnore"] = true; });
        string t = o.Script("Tweaks.ps1");
        Has(t, "'InitialKeyboardIndicators' REG_SZ '2'");
        Has(t, "'Scancode Map' -Type Binary -Value ([byte[]](0,0,0,0,0,0,0,0,2,0,0,0,0,0,58,0,0,0,0,0))");
        o = Look(u => { u["sticky"] = true; u["stickyHotkey"] = true; u["stickyIndicator"] = true; });
        Has(o.Script("Tweaks.ps1"), "StickyKeys' 'Flags' REG_SZ '46'");   // 2 | 8 | 4 | 32
        True(Gen(s => { s.O("ui")["sticky"] = true; s.O("tweaks")["sticky"] = true; }).Warned("алипани"), "конфликт с твиком залипания");
    }
}
