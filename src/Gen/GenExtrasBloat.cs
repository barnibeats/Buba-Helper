// Что ещё можно удалить: приложения, которых нет в каталоге оригинала, компоненты по требованию («cap:») и дополнительные
// компоненты Windows («feat:»). Несколько шаблонов в одном пункте разделяются «;», префикс повторяется у каждого.
namespace WinInstaller
{
    static partial class GenExtras
    {
        static void Item(string id, string label, string os = "")
        {
            BloatItem b = new BloatItem();
            b.Id = id; b.Label = label; b.Os = os; b.Extra = true;
            Cat.Bloat.Add(b);
        }

        static void PatchBloat()
        {
            Item("Microsoft.Paint", "Paint", "11");
            Item("Microsoft.WindowsNotepad", "Блокнот (новый)", "11");
            Item("Microsoft.WindowsTerminal", "Терминал Windows", "11");
            Item("Microsoft.Edge.GameAssist", "Edge Game Assist", "11");

            Item("cap:Browser.InternetExplorer", "Компонент: Internet Explorer");
            Item("cap:Microsoft.Windows.WordPad", "Компонент: WordPad");
            Item("cap:Media.WindowsMediaPlayer", "Компонент: Проигрыватель Windows Media (старый)");
            Item("cap:Microsoft.Windows.PowerShell.ISE", "Компонент: PowerShell ISE");
            Item("cap:OpenSSH.Client", "Компонент: клиент OpenSSH");
            Item("cap:App.StepsRecorder", "Компонент: Средство записи действий");
            Item("cap:MathRecognizer", "Компонент: Распознаватель формул (Math Input)");
            Item("cap:Language.Handwriting", "Компонент: рукописный ввод (все языки)");
            Item("cap:Language.Speech;cap:Language.TextToSpeech", "Компонент: распознавание и синтез речи (все языки)");
            Item("cap:Hello.Face*", "Компонент: распознавание лиц Windows Hello");
            Item("cap:OneCoreUAP.OneSync", "Компонент: OneSync (синхронизация почты и календаря)");
            Item("cap:Microsoft.Windows.MSPaint", "Компонент: Paint", "10");
            Item("cap:Microsoft.Windows.Notepad", "Компонент: Блокнот (старый)", "10");
            Item("cap:Microsoft.Windows.Notepad.System", "Компонент: Блокнот (старый)", "11");
            Item("cap:App.Support.QuickAssist", "Компонент: Быстрая помощь", "10");

            Item("feat:MicrosoftWindowsPowerShellV2Root", "Компонент: PowerShell 2.0");
            Item("feat:MediaPlayback", "Компонент: средства мультимедиа (Media Features)");
            Item("feat:Microsoft-RemoteDesktopConnection", "Компонент: клиент удалённого рабочего стола", "11");
            Item("feat:Recall", "Компонент: Recall", "11");
        }
    }
}
