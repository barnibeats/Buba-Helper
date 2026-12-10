// Дополнительные твики Buba-Helper: безопасность, журналирование, мелкие настройки системы и Проводника.
using System.Collections.Generic;

namespace WinInstaller
{
    static partial class GenExtras
    {
        const string Hklm = "HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion";
        const string Control = "HKLM\\SYSTEM\\CurrentControlSet\\Control";
        const string DefAdvanced = "HKU\\DefUser\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced";

        static string Reg(string key, string name, string type, string data) { return "RegSet " + Generator.Q(key) + " " + Generator.Q(name) + " " + type + " " + Generator.Q(data); }
        static string Dw(string key, string name, int value) { return Reg(key, name, "REG_DWORD", value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

        static Tw Add(TwGroup g, string id, string label, string hint, string os, string warn, params string[] lines)
        {
            Tw t = Mk(id, label, hint, os, lines);
            t.Warn = warn ?? "";
            g.Items.Add(t);
            return t;
        }

        // Точки соединения вроде «C:\Documents and Settings» скрытые и системные; удаляется только сама ссылка, не папка, на которую она указывает.
        const string JunctionsPs1 = @"$ErrorActionPreference = 'Continue'
Start-Transcript -Path ""$env:SystemRoot\Setup\Scripts\DeleteJunctions.log"" -Force | Out-Null
$items = @()
foreach ($root in 'C:\', 'C:\Users', 'C:\ProgramData') { $items += Get-ChildItem -LiteralPath $root -Force -ErrorAction SilentlyContinue }
foreach ($root in 'C:\Users\Default', 'C:\Users\Public', $env:USERPROFILE) { $items += Get-ChildItem -LiteralPath $root -Force -Recurse -Depth 2 -ErrorAction SilentlyContinue }
$link = [IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::ReparsePoint -bor [IO.FileAttributes]::Directory
foreach ($i in $items) {
    # отбор по атрибутам: свойство LinkType у закрытых системных ссылок часто не читается
    if (($i.Attributes -band $link) -eq $link -and $i.Name -ne 'All Users') {
        icacls.exe $i.FullName /remove:d '*S-1-1-0' /L | Out-Null
        try { [IO.Directory]::Delete($i.FullName); Write-Output ""удалена: $($i.FullName)"" }
        catch { Write-Output ""не удалена: $($i.FullName): $($_.Exception.Message)"" }
    }
}
Stop-Transcript | Out-Null";

        static void PatchSystem()
        {
            TwGroup g = new TwGroup();
            g.Name = "Система и безопасность: дополнительно (Buba-Helper)";

            Add(g, "smartappctl", "Отключить Smart App Control", "Windows 11 перестаёт блокировать неподписанные и незнакомые программы.", "11", "Ниже защита от вредоносных программ. Включить обратно можно только переустановкой Windows.",
                Dw(Control + "\\CI\\Policy", "VerifiedAndReputablePolicyState", 0));
            Add(g, "nohvci", "Отключить изоляцию ядра (целостность памяти, VBS)", "Может прибавить производительности в играх и виртуальных машинах.", "", "Ниже защита ядра.",
                Dw(Control + "\\DeviceGuard", "EnableVirtualizationBasedSecurity", 0),
                Dw(Control + "\\DeviceGuard\\Scenarios\\HypervisorEnforcedCodeIntegrity", "Enabled", 0),
                Dw(Control + "\\DeviceGuard\\Scenarios\\HypervisorEnforcedCodeIntegrity", "WasEnabledBy", 0));
            Add(g, "nowpbt", "Не выполнять программы из прошивки (WPBT)", "Производитель платы не сможет подсунуть свою программу в Windows через UEFI.", "", null,
                Dw(Control + "\\Session Manager", "DisableWpbtExecution", 1));
            Add(g, "nodevapps", "Не ставить программы производителей устройств автоматически", "Windows не скачивает «фирменные» утилиты при подключении устройств.", "", null,
                Dw(Hklm + "\\Device Metadata", "PreventDeviceMetadataFromNetwork", 1),
                Dw(Hklm + "\\Device Installer", "DisableCoInstallers", 1));
            Add(g, "noarso", "Не входить автоматически под последним пользователем после перезагрузки обновления", "Отключает Automatic Restart Sign-On.", "", null,
                Dw(Hklm + "\\Policies\\System", "DisableAutomaticRestartSignOn", 1));
            Add(g, "nosysrestore", "Отключить восстановление системы (точки восстановления)", "Экономит место на диске.", "", "Откатиться на точку восстановления будет нельзя.",
                Dw("HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows NT\\SystemRestore", "DisableSR", 1),
                Dw("HKLM\\SOFTWARE\\Policies\\Microsoft\\Windows NT\\SystemRestore", "DisableConfig", 1));
            Add(g, "hardenacl", "Запретить обычным пользователям создавать папки в корне диска C:", "Убирает право «Прошедших проверку» на изменение C:\\.", "", "Некоторые старые программы пишут прямо в C:\\ и перестанут работать у обычных пользователей.",
                "icacls.exe C:\\ /remove:g '*S-1-5-11' | Out-Null");
            Add(g, "psscripts", "Разрешить запуск локальных скриптов PowerShell (RemoteSigned)", "По умолчанию Windows запрещает запуск .ps1.", "", null,
                Reg("HKLM\\SOFTWARE\\Microsoft\\PowerShell\\1\\ShellIds\\Microsoft.PowerShell", "ExecutionPolicy", "REG_SZ", "RemoteSigned"),
                Reg("HKLM\\SOFTWARE\\Wow6432Node\\Microsoft\\PowerShell\\1\\ShellIds\\Microsoft.PowerShell", "ExecutionPolicy", "REG_SZ", "RemoteSigned"));
            Add(g, "auditproc", "Журналировать создание процессов (событие 4688)", "Пишется в журнал «Безопасность».", "", null,
                "auditpol.exe /set /subcategory:\"{0CCE922B-69AE-11D9-BED3-505054503030}\" /success:enable /failure:enable | Out-Null");
            Add(g, "auditcmdline", "Записывать в события процессов командную строку", "Работает вместе с журналированием процессов. В журнал могут попасть пароли из командных строк.", "", null,
                Dw(Hklm + "\\Policies\\System\\Audit", "ProcessCreationIncludeCmdLine_Enabled", 1));
            Add(g, "nolastaccess", "Не обновлять время последнего доступа к файлам", "Меньше лишних записей на диск.", "", null,
                "fsutil.exe behavior set disableLastAccess 1 | Out-Null");
            Add(g, "no8dot3", "Не создавать короткие имена файлов 8.3", "Действует на файлы, созданные после установки.", "", "Очень старые программы могут не работать.",
                "fsutil.exe behavior set disable8dot3 1 | Out-Null");
            Add(g, "delwinold", "Удалить пустую папку C:\\Windows.old", "Появляется после установки поверх без форматирования. Непустая папка не трогается.", "", null,
                "if (Test-Path 'C:\\Windows.old') { cmd.exe /c rmdir C:\\Windows.old }");
            Add(g, "edgeuninstall", "Разрешить удаление Microsoft Edge", "Появляется кнопка «Удалить» в «Параметрах» (меняется системный файл политик регионов).", "", "Обновление Windows может вернуть запрет.",
                "$pf = \"$env:SystemRoot\\System32\\IntegratedServicesRegionPolicySet.json\"",
                "if (Test-Path -LiteralPath $pf) {",
                "    try {",
                "        $j = Get-Content -LiteralPath $pf -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json",
                "        $edge = @($j.policies | Where-Object { $_.guid -eq '{1bca278a-5d11-4acf-ad2f-f9ab6d7f93a6}' })",
                "        if ($edge.Count -gt 0) {",
                "            foreach ($p in $edge) { $p.defaultState = 'enabled' }",
                "            # файл принадлежит TrustedInstaller: на время записи берём права себе",
                "            $me = '*' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value",
                "            takeown.exe /f $pf | Out-Null",
                "            icacls.exe $pf /grant \"${me}:(F)\" | Out-Null",
                "            [IO.File]::WriteAllText($pf, ($j | ConvertTo-Json -Depth 9))",
                "            # владельца возвращаем, пока права ещё полные: потом права урезаются до чтения",
                "            icacls.exe $pf /setowner '*S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464' | Out-Null",
                "            icacls.exe $pf /grant:r \"${me}:(RX)\" | Out-Null",
                "        }",
                "    } catch { Write-Warning $_ }",
                "}");

            Tw t = Add(g, "nosounds", "Отключить системные звуки и звук запуска", "Схема «Без звука» для всех новых пользователей.", "", null,
                "Get-ChildItem -Path 'Registry::HKU\\DefUser\\AppEvents\\Schemes\\Apps\\*\\*' -ErrorAction SilentlyContinue | Get-ChildItem | Where-Object { $_.PSChildName -eq '.Current' } | Set-ItemProperty -Name '(Default)' -Value ''",
                Reg("HKU\\DefUser\\AppEvents\\Schemes", "", "REG_SZ", ".None"),
                Dw(Hklm + "\\Authentication\\LogonUI\\BootAnimation", "DisableStartupSound", 1),
                Dw(Hklm + "\\EditionOverrides", "UserSetting_DisableStartupSound", 1));
            t.UserLines = new string[] {
                "SetReg 'HKCU:\\AppEvents\\Schemes' '(Default)' '.None' String",
                "Get-ChildItem -Path 'HKCU:\\AppEvents\\Schemes\\Apps\\*\\*' -ErrorAction SilentlyContinue | Get-ChildItem | Where-Object { $_.PSChildName -eq '.Current' } | Set-ItemProperty -Name '(Default)' -Value ''" };
            Add(g, "nomouseprecision", "Отключить повышенную точность указателя мыши", "Движение курсора без «ускорения».", "", null,
                Reg("HKU\\DefUser\\Control Panel\\Mouse", "MouseSpeed", "REG_SZ", "0"),
                Reg("HKU\\DefUser\\Control Panel\\Mouse", "MouseThreshold1", "REG_SZ", "0"),
                Reg("HKU\\DefUser\\Control Panel\\Mouse", "MouseThreshold2", "REG_SZ", "0"));
            Add(g, "superhidden", "Показывать защищённые системные файлы", "Вместе со скрытыми файлами и папками.", "", "Легко случайно удалить системный файл.",
                Dw(DefAdvanced, "Hidden", 1),
                Dw(DefAdvanced, "ShowSuperHidden", 1));
            Add(g, "noinfotip", "Не показывать всплывающие описания файлов и папок", null, "", null,
                Dw(DefAdvanced, "ShowInfoTip", 0));
            Add(g, "endtask", "«Снять задачу» в меню панели задач", "Пункт появляется по правому щелчку на значке программы.", "11", null,
                Dw(DefAdvanced + "\\TaskbarDeveloperSettings", "TaskbarEndTask", 1));
            t = Add(g, "nojunctions", "Удалить скрытые точки соединения (Documents and Settings и т. п.)", "Выполняется при первом входе.", "", "Старые программы, которые обращаются по этим путям, перестанут работать.", new string[0]);
            t.LogonFile = "DeleteJunctions.ps1";
            t.LogonBody = JunctionsPs1;

            Register(g);
        }

        static void Register(TwGroup g)
        {
            foreach (Tw it in g.Items) Cat.TwIndex[it.Id] = it;
            Cat.Tweaks.Add(g);
        }
    }
}
