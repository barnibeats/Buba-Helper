// Проверки возможностей генератора: настраиваем состояние, генерируем файл и смотрим, что в нём получилось.
// Каждая проверка - метод с атрибутом [Test]; запускаются все или те, чьё имя содержит фильтр из командной строки.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using WinInstaller;

[AttributeUsage(AttributeTargets.Method)]
class TestAttribute : Attribute { }

/// <summary>Результат генерации с удобными выборками.</summary>
class Out
{
    public GenResult R;
    public XmlDocument Doc = new XmlDocument();
    public XmlNamespaceManager Ns;

    public Out(JObj st)
    {
        R = Generator.Generate(st);
        Doc.LoadXml(R.Xml);
        Ns = new XmlNamespaceManager(Doc.NameTable);
        Ns.AddNamespace("u", "urn:schemas-microsoft-com:unattend");
        Ns.AddNamespace("f", "urn:autounattend-generator:files");
    }

    /// <summary>Все узлы по XPath (элементы unattend - с префиксом u:).</summary>
    public List<XmlNode> All(string xpath) { return Doc.SelectNodes(xpath, Ns).Cast<XmlNode>().ToList(); }
    public string Text(string xpath) { XmlNode n = Doc.SelectSingleNode(xpath, Ns); return n == null ? null : n.InnerText; }
    /// <summary>Содержимое вшитого скрипта по имени файла (null - такого нет).</summary>
    public string Script(string name) { GenFile f = R.Files.FirstOrDefault(x => x.Path.EndsWith("\\" + name, StringComparison.OrdinalIgnoreCase)); return f == null ? null : f.Content; }
    public string AllScripts { get { return string.Join("\n", R.Files.Select(f => f.Content)); } }
    public List<string> Pe { get { return All("//u:settings[@pass='windowsPE']//u:RunSynchronousCommand/u:Path").Select(n => n.InnerText).ToList(); } }
    public List<string> Logon { get { return All("//u:FirstLogonCommands/u:SynchronousCommand/u:CommandLine").Select(n => n.InnerText).ToList(); } }
    public bool Warned(string part) { return R.Warnings.Any(w => w.Text.Contains(part)); }
}

static partial class Tests
{
    static JObj St(Action<JObj> cfg = null, string os = "10")
    {
        JObj s = GenState.Defaults();
        s["os"] = os;
        if (cfg != null) cfg(s);
        List<string> problems = new List<string>();
        JObj r = GenState.Sanitize(s, problems);   // новые ключи должны переживать проверку настроек
        True(problems.Count == 0, "настройки не прошли проверку: " + string.Join("; ", problems));
        return r;
    }

    static Out Gen(Action<JObj> cfg = null, string os = "10") { return new Out(St(cfg, os)); }

    static void True(bool ok, string what) { if (!ok) throw new Exception(what); }
    static void Has(string text, string part, string where = "") { True(text != null && text.Contains(part), (where.Length > 0 ? where + ": " : "") + "нет «" + part + "»" + (text == null ? " (текста нет)" : "")); }
    static void HasNot(string text, string part, string where = "") { True(text == null || !text.Contains(part), (where.Length > 0 ? where + ": " : "") + "лишнее «" + part + "»"); }

    public static int Run(string filter)
    {
        int ok = 0, bad = 0;
        foreach (MethodInfo m in typeof(Tests).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Where(m => m.GetCustomAttribute<TestAttribute>() != null).OrderBy(m => m.Name))
        {
            if (filter != null && !m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            try { m.Invoke(null, null); ok++; }
            catch (TargetInvocationException ex) { bad++; Console.WriteLine("X " + m.Name + ": " + ex.InnerException.Message); }
        }
        Console.WriteLine("Пройдено: " + ok + ", не пройдено: " + bad);
        return bad == 0 && ok > 0 ? 0 : 1;
    }
}
