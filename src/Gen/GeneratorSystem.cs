// Дополнения Buba-Helper: своя политика паролей и блокировки учётных записей.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace WinInstaller
{
    static partial class Generator
    {
        static string N(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        static string QuotedList(List<string> items)
        {
            List<string> q = new List<string>();
            foreach (string s in items) q.Add(Q(s));
            return string.Join(", ", q.ToArray());
        }

        static void RemoveComponentLines(List<string> tl, List<string> caps, List<string> features)
        {
            if (caps.Count > 0)
            {
                tl.Add("# Удаление компонентов по требованию");
                tl.Add("$caps = @(" + QuotedList(caps) + ")");
                tl.Add("Get-WindowsCapability -Online | Where-Object { $_.State -eq 'Installed' } | Where-Object { $n = ($_.Name -split '~')[0]; $caps | Where-Object { $n -like $_ } } | ForEach-Object {");
                tl.Add("    Write-Output \"Удаляется компонент: $($_.Name)\"");
                tl.Add("    try { Remove-WindowsCapability -Online -Name $_.Name | Out-Null } catch { Write-Warning $_ }");
                tl.Add("}");
                tl.Add("");
            }
            if (features.Count > 0)
            {
                tl.Add("# Отключение компонентов Windows");
                tl.Add("$features = @(" + QuotedList(features) + ")");
                tl.Add("Get-WindowsOptionalFeature -Online | Where-Object { $_.State -eq 'Enabled' -and $features -contains $_.FeatureName } | ForEach-Object {");
                tl.Add("    Write-Output \"Отключается компонент: $($_.FeatureName)\"");
                tl.Add("    try { Disable-WindowsOptionalFeature -Online -FeatureName $_.FeatureName -NoRestart | Out-Null } catch { Write-Warning $_ }");
                tl.Add("}");
                tl.Add("");
            }
        }

        static void PolicyLines(JObj st, List<string> tl, Func<string, bool> twOn, Action<string, string, string> wn)
        {
            JObj p = st.O("policy");
            int days = p.I("pwdDays");
            if (days > 0)
            {
                tl.Add("# Срок действия паролей, дней");
                tl.Add("net.exe accounts /maxpwage:" + N(days) + " | Out-Null");
                tl.Add("");
                if (twOn("pwdexp") || twOn("nominpw")) wn("Срок действия паролей задан дважды: твик отключает его, а политика паролей задаёт " + N(days) + " дн. Сработает политика.", "users", "policy.pwdDays");
            }
            if (p.B("lockCustom"))
            {
                int window = p.I("lockWindow"), time = p.I("lockTime");
                if (time < window) { wn("Длительность блокировки не может быть меньше окна подсчёта попыток — использовано " + N(window) + " мин.", "users", "policy.lockTime"); time = window; }
                tl.Add("# Блокировка учётных записей при неверном пароле");
                tl.Add("net.exe accounts /lockoutthreshold:" + N(p.I("lockTries")) + " /lockoutwindow:" + N(window) + " /lockoutduration:" + N(time) + " | Out-Null");
                tl.Add("");
                if (twOn("nolockout")) wn("Своя политика блокировки противоречит твику «не блокировать учётные записи» — сработает политика.", "users", "policy.lockCustom");
            }
        }
    }
}
