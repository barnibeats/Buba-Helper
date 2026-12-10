// Эталоны: случайные наборы настроек и результат генерации по ним. Так проверяется, что при выключенных новых
// возможностях файл ответов не изменился ни на символ.
//   golden save  <папка> [N]  - создать входные файлы и эталонные результаты (запускать на проверенной версии)
//   golden check <папка>      - сгенерировать по сохранённым входным файлам и сравнить
//   golden dump  <папка> <куда> - то же и записать новые результаты в другую папку
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using WinInstaller;

static class Golden
{
    static readonly string[] Str = { "", " ", "a", "User", "bob", "it's", "x&y<z>\"q\"", "C:\\Tools\\", "D:\\a b", "  pad  ", "kms.example.com", "10.0.0.5", "256.1.1.1",
        "192.168.1.1", "ABCDE-FGHIJ-KLMNO-PQRST-UVWXY", "Администратор", "Иван", "HKLM\\SOFTWARE\\X", "HKCU\\Software\\Z", "pass'word", "Foo.Bar\nbad id;x",
        "line1\r\nline2", "a;b;c", ".iso\nvhdx", "C:", "d:", "E", "1", "03:00", "25:99", "Ethernet", "My PC", "PC-01", "corp.local", "OU=a,DC=b", "echo hi", "Write-Host 1", "12345678", "short" };

    static T Pick<T>(Random r, IList<T> a) { return a[r.Next(a.Count)]; }

    static object Mutate(Random r, object v, double p)
    {
        JObj o = v as JObj;
        if (o != null) { JObj res = new JObj(); foreach (string k in o.Keys) res[k] = Mutate(r, o[k], p); return res; }
        if (v is List<object>) return v;
        if (r.NextDouble() >= p) return v;
        if (v is bool) return !(bool)v;
        if (v is int || v is double) return Pick(r, new[] { 0, 1, 2, 5, 16, 100, 300, 1000, 3389, 20000, 65535, 999999999, -1 });
        return Pick(r, Str);
    }

    static string RandomState(Random r)
    {
        double p = Pick(r, new[] { 0.05, 0.2, 0.5 }), q = Pick(r, new[] { 0.0, 0.1, 0.4, 0.9 });
        JObj s = (JObj)Mutate(r, GenState.Defaults(), p);
        s["mode"] = Pick(r, new[] { "clean", "sysprep" });
        s["os"] = Pick(r, new[] { "10", "11" });
        s["arch"] = Pick(r, new[] { "amd64", "amd64", "x86", "arm64" });
        s.O("install")["editionMode"] = Pick(r, new[] { "generic", "custom", "index", "ask" });
        s.O("install")["diskMode"] = Pick(r, new[] { "uefi", "bios", "manual" });
        s.O("install")["edition"] = Pick(r, Cat.Editions).Name;
        s.O("sys")["netMode"] = Pick(r, new[] { "workgroup", "domain" });
        s.O("sys")["netLoc"] = Pick(r, new[] { "Work", "Home", "Other", "" });
        s.O("sys")["wifiAuth"] = Pick(r, new[] { "WPA2PSK", "open" });
        s.O("def")["mode"] = Pick(r, new[] { "keep", "off", "hard" });
        s.O("act")["mode"] = Pick(r, new[] { "none", "kms", "key" });
        s.O("sysprep")["rename"] = Pick(r, new[] { "none", "serial", "mac" });
        s.O("apps")["mgr"] = Pick(r, new[] { "winget", "choco" });
        s.O("wall")["style"] = Pick(r, new[] { "center", "tile", "stretch", "fit", "fill", "span" });
        JObj tw = new JObj(), bl = new JObj(), pk = new JObj();
        foreach (TwGroup g in Cat.Tweaks) foreach (Tw t in g.Items) if (r.NextDouble() < q) tw[t.Id] = true;
        foreach (string[] f in Cat.Features) if (r.NextDouble() < q) tw["ft_" + f[0]] = true;
        foreach (BloatItem b in Cat.Bloat) if (r.NextDouble() < q) bl[b.Id] = true;
        foreach (Pkg x in Cat.Packages) if (r.NextDouble() < q) pk[x.Id] = true;
        s["tweaks"] = tw; s["bloat"] = bl; s.O("apps")["pkgs"] = pk;
        List<object> users = new List<object>(), regs = new List<object>(), cmds = new List<object>(), tasks = new List<object>();
        for (int i = r.Next(4); i > 0; i--) { JObj u = (JObj)Mutate(r, GenState.DefaultUser(), 0.4); u["name"] = Pick(r, new[] { "User", "bob", "Admin", "o'neil", "Иван", "bad:name" }); u["group"] = Pick(r, new[] { "Administrators", "Users" }); users.Add(u); }
        for (int i = r.Next(3); i > 0; i--) { JObj u = (JObj)Mutate(r, GenState.DefaultReg(), 0.6); u["type"] = Pick(r, Cat.RegTypes); u["name"] = Pick(r, Str); regs.Add(u); }
        for (int i = r.Next(4); i > 0; i--) { JObj u = (JObj)Mutate(r, GenState.DefaultCmd(), 0.5); u["phase"] = Pick(r, new[] { "specialize", "firstlogon" }); u["kind"] = Pick(r, new[] { "ps", "cmd", "exe" }); u["body"] = Pick(r, Str); cmds.Add(u); }
        for (int i = r.Next(3); i > 0; i--)
        {
            JObj u = (JObj)Mutate(r, GenState.DefaultTask(), 0.4);
            u["name"] = Pick(r, Str); u["program"] = Pick(r, Str);
            u["trigger"] = Pick(r, new[] { "logon", "startup", "daily", "weekly", "once", "interval" });
            u["runAs"] = Pick(r, new[] { "system", "users", "current", "user" });
            tasks.Add(u);
        }
        s["users"] = users; s["regs"] = regs; s["cmds"] = cmds; s["tasks"] = tasks;
        s.O("autologon")["user"] = r.Next(-1, 3);
        return Json.Stringify(s);
    }

    public static string Output(string json)
    {
        List<string> problems = new List<string>();
        JObj st = GenState.Sanitize(Json.Parse(json), problems);
        return Render(st, problems);
    }

    static string Render(JObj st, List<string> problems)
    {
        GenResult res = Generator.Generate(st);
        StringBuilder sb = new StringBuilder(res.Xml);
        foreach (string p in problems) sb.Append("настройки: ").Append(p).Append('\n');
        foreach (Warn w in res.Warnings) sb.Append("! ").Append(w.Text).Append('\n');
        if (st.S("mode") == "sysprep") sb.Append(GenLauncher.Launcher(st));
        return sb.ToString();
    }

    static IEnumerable<KeyValuePair<string, string>> Presets()
    {
        foreach (PresetInfo p in Cat.Presets)
            foreach (string mode in new[] { "clean", "sysprep" })
                foreach (string os in new[] { "10", "11" })
                {
                    JObj s = GenState.Defaults(); s["mode"] = mode; s["os"] = os;
                    GenPresets.Apply(p.Id, s);
                    yield return new KeyValuePair<string, string>("preset-" + p.Id + "-" + mode + "-" + os, Render(s, new List<string>()));
                }
    }

    public static int Run(string[] a)
    {
        string dir = a[1];
        UTF8Encoding enc = new UTF8Encoding(false);
        if (a[0] == "save")
        {
            Directory.CreateDirectory(dir);
            int n = a.Length > 2 ? int.Parse(a[2]) : 1500;
            Random r = new Random(12345);
            for (int i = 0; i < n; i++)
            {
                string json = RandomState(r);
                File.WriteAllText(Path.Combine(dir, i + ".json"), json, enc);
                File.WriteAllText(Path.Combine(dir, i + ".out"), Output(json), enc);
            }
            foreach (KeyValuePair<string, string> p in Presets()) File.WriteAllText(Path.Combine(dir, p.Key + ".out"), p.Value, enc);
            Console.WriteLine("Сохранено эталонов: " + Directory.GetFiles(dir, "*.out").Length);
            return 0;
        }
        // dump: результаты по сохранённым входным файлам в другую папку - чтобы сравнить расхождения целиком
        if (a[0] == "dump") Directory.CreateDirectory(a[2]);
        int done = 0, bad = 0;
        Dictionary<string, string> presets = new Dictionary<string, string>();
        foreach (KeyValuePair<string, string> p in Presets()) presets[p.Key] = p.Value;
        foreach (string f in Directory.GetFiles(dir, "*.out"))
        {
            string name = Path.GetFileNameWithoutExtension(f), inFile = Path.Combine(dir, name + ".json");
            string got = File.Exists(inFile) ? Output(File.ReadAllText(inFile, enc)) : presets[name];
            string exp = File.ReadAllText(f, enc);
            if (a[0] == "dump") File.WriteAllText(Path.Combine(a[2], name + ".out"), got, enc);
            done++;
            if (got == exp) continue;
            if (++bad > 5) continue;
            string[] x = exp.Split('\n'), y = got.Split('\n');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                string l = i < x.Length ? x[i] : "<нет>", m = i < y.Length ? y[i] : "<нет>";
                if (l != m) { Console.WriteLine("X " + name + ", строка " + (i + 1) + "\n   было:  " + l + "\n   стало: " + m); break; }
            }
        }
        Console.WriteLine("Эталонов: " + done + ", расхождений: " + bad);
        return bad == 0 && done > 0 ? 0 : 1;
    }
}
