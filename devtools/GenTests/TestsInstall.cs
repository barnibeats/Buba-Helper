// E. Установка: ключ из прошивки, образ по имени, Compact, свой diskpart, без интернета, WinRE, файл подкачки,
// имя компьютера, регион и языки, Wi-Fi, несколько архитектур.
using System.Linq;
using WinInstaller;

static partial class Tests
{
    const string UserData = "//u:UserData/u:ProductKey";

    [Test] static void Install_FirmwareKey()
    {
        Out o = Gen(s => s.O("install")["editionMode"] = "firmware");
        True(o.Text(UserData + "/u:Key") == null, "ключа в файле быть не должно");
        True(o.Text(UserData + "/u:WillShowUI") == "Never", "WillShowUI должен быть Never");
    }

    [Test] static void Install_ImageByName()
    {
        Out o = Gen(s => { s.O("install")["editionMode"] = "name"; s.O("install")["imageName"] = "Windows 10 Pro"; });
        True(o.Text("//u:InstallFrom/u:MetaData/u:Key") == "/IMAGE/NAME", "нет /IMAGE/NAME");
        True(o.Text("//u:InstallFrom/u:MetaData/u:Value") == "Windows 10 Pro", "нет имени образа");
        o = Gen(s => s.O("install")["editionMode"] = "name");
        True(o.Warned("имя образа"), "без имени нужно предупредить");
    }

    [Test] static void Install_Compact()
    {
        Out o = Gen(s => s.O("install")["compact"] = true);
        True(o.Text("//u:OSImage/u:Compact") == "true", "нет Compact");
    }

    [Test] static void Install_OwnDiskpartScript()
    {
        Out o = Gen(s => { JObj i = s.O("install"); i["diskMode"] = "diskpart"; i["diskpart"] = "select disk 0\nclean\nconvert gpt\ncreate partition primary\nformat quick fs=ntfs label=\"Windows\""; i["targetPart"] = 4; });
        True(o.Doc.SelectNodes("//u:DiskConfiguration", o.Ns).Count == 0, "своя разметка не должна смешиваться с DiskConfiguration");
        True(o.Text("//u:InstallTo/u:PartitionID") == "4", "раздел для установки");
        string pe = string.Join("\n", o.Pe);
        Has(pe, "X:\\diskpart.txt echo format quick fs=ntfs label=\"Windows\"");
        Has(pe, "diskpart.exe /s X:\\diskpart.txt");
        Has(pe, "wpeutil.exe shutdown");   // ошибка diskpart останавливает установку
        True(o.Warned("diskpart"), "нужно предупредить, что скрипт выполнится без подтверждения");
        o = Gen(s => s.O("install")["diskMode"] = "diskpart");
        True(o.Warned("пуст"), "пустой скрипт");
    }

    [Test] static void Install_NoNetworkNoWinRePagingAndExpress()
    {
        Out o = Gen(s => { s.O("sys")["noNet"] = true; s.O("install")["noWinRE"] = true; s.O("paging")["mode"] = "custom"; s.O("paging")["min"] = 2048; s.O("paging")["max"] = 8192; s.O("sys")["expressAll"] = true; }, "11");
        string t = o.Script("Tweaks.ps1");
        Has(t, "BypassNRO");
        Has(t, "reagentc.exe /disable");
        Has(t, "Winre.wim");
        Has(t, "'PagingFiles' REG_MULTI_SZ 'C:\\pagefile.sys 2048 8192'");
        True(o.Text("//u:OOBE/u:ProtectYourPC") == "1", "все быстрые параметры включаются значением 1");
        True(!o.All("//u:CreatePartition").Any() || o.All("//u:ModifyPartition/u:Label").All(n => n.InnerText != "Recovery"), "раздел восстановления не нужен без WinRE");
        o = Gen(s => s.O("paging")["mode"] = "none");
        Has(o.Script("Tweaks.ps1"), "'PagingFiles' REG_MULTI_SZ ''");
    }

    [Test] static void Install_NarratorHiddenWindowsConfigSet()
    {
        Out o = Gen(s => { s.O("sys")["narrator"] = true; s.O("sys")["hidePs"] = true; s.O("install")["configSet"] = true; });
        Has(string.Join("\n", o.Pe), "Narrator.exe");
        Has(o.Script("Tweaks.ps1"), "narrator");
        Has(string.Join("\n", o.All("//u:settings[@pass='specialize']//u:RunSynchronousCommand/u:Path").Select(n => n.InnerText)), "-WindowStyle Hidden");
        True(o.Text("//u:UseConfigurationSet") == "true", "UseConfigurationSet");
    }

    [Test] static void Install_ComputerNameBySerial()
    {
        Out o = Gen(s => { s.O("sys")["nameMode"] = "serial"; s.O("sys")["namePrefix"] = "KASSA-"; });
        string n = o.Script("ComputerName.ps1");
        Has(n, "Win32_BIOS"); Has(n, "'KASSA-'");
        Has(o.Script("SetComputerName.ps1"), "ComputerName\\ComputerName");
        True(o.Text("//u:settings[@pass='specialize']//u:ComputerName") == "TEMPNAME", "временное имя");
    }

    [Test] static void Install_ComputerNameOtherModes()
    {
        Has(Gen(s => s.O("sys")["nameMode"] = "mac").Script("ComputerName.ps1"), "MACAddress");
        Has(Gen(s => s.O("sys")["nameMode"] = "prompt").Script("ComputerName.ps1"), "InputBox");
        Has(Gen(s => { s.O("sys")["nameMode"] = "script"; s.O("sys")["nameScript"] = "return 'PC-7'"; }).Script("ComputerName.ps1"), "return 'PC-7'");
        True(Gen(s => { s.O("sys")["nameMode"] = "serial"; s.O("sys")["name"] = "ABC"; }).Warned("Имя компьютера задано"), "конфликт с фиксированным именем");
        True(Gen(s => { s.O("sys")["nameMode"] = "serial"; s.O("sys")["netMode"] = "domain"; }).Warned("домен"), "домен и переименование");
    }

    [Test] static void Install_RegionAndNewLanguages()
    {
        Out o = Gen(s => { s.O("locale")["geo"] = "203"; s.O("locale")["ui"] = "bg-BG"; s.O("locale")["kbd"] = GenState.L("0402:00030402"); s.O("locale")["kbdDefault"] = "0402:00030402"; s.O("locale")["tz"] = "Samoa Standard Time"; });
        Has(o.Script("UserSetup.ps1"), "Set-WinHomeLocation -GeoId 203");
        Has(o.Script("Tweaks.ps1"), "International\\Geo");
        True(o.Text("//u:settings[@pass='oobeSystem']//u:UILanguage") == "bg-BG", "новый язык");
        True(o.Text("//u:settings[@pass='oobeSystem']//u:InputLocale") == "0402:00030402", "новая раскладка");
        True(o.Text("//u:TimeZone") == "Samoa Standard Time", "новый часовой пояс");
    }

    [Test] static void Install_Wifi_Wpa3HiddenAndImportedProfile()
    {
        Out o = Gen(s => { JObj y = s.O("sys"); y["wifiOn"] = true; y["ssid"] = "net"; y["wifiPass"] = "12345678"; y["wifiAuth"] = "WPA3SAE"; y["wifiHidden"] = true; });
        Has(o.Script("Wifi.ps1"), "<authentication>WPA3SAE</authentication>");
        Has(o.Script("Wifi.ps1"), "<nonBroadcast>true</nonBroadcast>");
        o = Gen(s => { JObj y = s.O("sys"); y["wifiOn"] = true; y["wifiXml"] = "<?xml version=\"1.0\"?><WLANProfile><name>x</name></WLANProfile>"; });
        Has(o.Script("Wifi.ps1"), "<WLANProfile><name>x</name></WLANProfile>");
        True(!o.Warned("SSID"), "для готового профиля имя сети не требуется");
        o = Gen(s => { JObj y = s.O("sys"); y["wifiOn"] = true; y["wifiXml"] = "<broken"; });
        True(o.Warned("профил"), "неверный XML профиля");
    }

    [Test] static void Install_ExtraArchitectures()
    {
        Out o = Gen(s => s.O("install")["alsoArm64"] = true);
        var x64 = o.All("//u:component[@processorArchitecture='amd64']");
        var arm = o.All("//u:component[@processorArchitecture='arm64']");
        True(x64.Count > 3 && x64.Count == arm.Count, "компоненты должны повториться для ARM64: " + x64.Count + "/" + arm.Count);
        Has(o.R.Xml, "processorArchitecture=\"arm64\"");
    }
}
