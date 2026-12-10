using System;
using System.IO;

namespace WinInstaller
{
    /// <summary>Командная строка oscdimg.exe для сборки загрузочного ISO.</summary>
    static class OscdimgArgs
    {
        /// <summary>Пути в аргументах - относительно work, поэтому oscdimg нужно запускать с этой рабочей папкой:
        /// кириллицу в самих аргументах он не понимает («Error 3: The system cannot find the path specified»).</summary>
        public static string Build(string work, string isoDir, string label, bool noPrompt, string outIso)
        {
            return "-m -o -u2 -udfver102 -l\"" + label + "\" " + BootData(work, isoDir, noPrompt)
                + " \"" + Path.GetRelativePath(work, isoDir) + "\" \"" + Path.GetRelativePath(work, outIso) + "\"";
        }

        static string BootData(string work, string isoDir, bool noPrompt)
        {
            string bios = Path.Combine(isoDir, @"boot\etfsboot.com");
            string efiDir = Path.Combine(isoDir, @"efi\microsoft\boot");
            string efi = Path.Combine(efiDir, noPrompt ? "efisys_noprompt.bin" : "efisys.bin");
            if (!File.Exists(efi)) efi = Path.Combine(efiDir, "efisys.bin");
            bool hasBios = File.Exists(bios), hasEfi = File.Exists(efi);
            bios = Path.GetRelativePath(work, bios);
            efi = Path.GetRelativePath(work, efi);
            if (hasBios && hasEfi) return "-bootdata:2#p0,e,b\"" + bios + "\"#pEF,e,b\"" + efi + "\"";
            if (hasBios) return "-b\"" + bios + "\"";
            if (hasEfi) return "-bootdata:1#pEF,e,b\"" + efi + "\"";
            throw new Exception("В образе нет загрузочных файлов (boot\\etfsboot.com, efi\\microsoft\\boot\\efisys.bin) - это не загрузочный ISO Windows.");
        }
    }
}
