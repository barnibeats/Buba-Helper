// Проверки сборки ISO. Сам oscdimg запускается, только если assets\oscdimg.exe лежит в репозитории
// (в git его нет - файл Microsoft); проверка аргументов идёт всегда.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using WinInstaller;

static partial class Tests
{
    static string RepoFile(string relative)
    {
        for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            string p = Path.Combine(d.FullName, relative);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    [Test] static void Iso_BuildsInCyrillicFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "buba-iso-" + Guid.NewGuid().ToString("N"));
        string work = Path.Combine(root, "Рабочий стол", "_buba_work"), iso = Path.Combine(work, "iso");
        try
        {
            foreach (string f in new[] { @"boot\etfsboot.com", @"efi\microsoft\boot\efisys.bin", @"sources\a.txt" })
            {
                string p = Path.Combine(iso, f);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, new byte[4096]);
            }
            string outIso = Path.Combine(work, "out.iso");
            string args = OscdimgArgs.Build(work, iso, "Windows", false, outIso);
            True(args.All(c => c < 128), "в аргументах oscdimg кириллица, он такие пути не открывает: " + args);

            string exe = RepoFile(@"assets\oscdimg.exe");
            if (exe == null) return;
            ProcessStartInfo psi = new ProcessStartInfo(exe, args) { WorkingDirectory = work, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process pr = Process.Start(psi))
            {
                var output = pr.StandardOutput.ReadToEndAsync();
                string errors = pr.StandardError.ReadToEnd();
                pr.WaitForExit();
                True(pr.ExitCode == 0, "oscdimg завершился с кодом " + pr.ExitCode + ": " + errors);
            }
            True(File.Exists(outIso), "ISO не создан");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
