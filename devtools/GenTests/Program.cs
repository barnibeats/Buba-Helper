// Тесты генератора файлов ответов.
//   dotnet run --project devtools\GenTests                          - проверки возможностей (Tests.cs)
//   dotnet run --project devtools\GenTests -- golden save <папка>   - эталоны (см. Golden.cs)
//   dotnet run --project devtools\GenTests -- golden check <папка>
//   dotnet run --project devtools\GenTests -- all <10|11> <файл.json>   - настройки «всё включено» (см. AllOptions.cs)
using System;
using System.Linq;

static class Program
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        // как в самой программе (Program.Main)
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;
        if (args.Length >= 3 && args[0] == "golden") return Golden.Run(args.Skip(1).ToArray());
        if (args.Length == 3 && args[0] == "all") return AllOptions.Run(args[1], args[2]);
        return Tests.Run(args.Length > 0 ? args[0] : null);
    }
}
