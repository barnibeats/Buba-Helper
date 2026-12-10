// Каталоги внешнего вида: визуальные эффекты, значки рабочего стола, папки в «Пуске». Нужны и генератору, и окну.
namespace WinInstaller
{
    static partial class GenExtras
    {
        // {имя ключа в VisualEffects, подпись}
        public static readonly string[][] Effects = {
            new[] { "ControlAnimations", "Анимация элементов в окнах" }, new[] { "AnimateMinMax", "Анимация окон при свёртывании и развёртывании" },
            new[] { "TaskbarAnimations", "Анимация на панели задач" }, new[] { "DWMAeroPeekEnabled", "Aero Peek" },
            new[] { "MenuAnimation", "Плавное появление меню" }, new[] { "TooltipAnimation", "Плавное появление всплывающих подсказок" },
            new[] { "SelectionFade", "Затухание меню после щелчка" }, new[] { "DWMSaveThumbnailEnabled", "Сохранять эскизы панели задач" },
            new[] { "CursorShadow", "Тень под указателем мыши" }, new[] { "ListviewShadow", "Тени значков на рабочем столе" },
            new[] { "ThumbnailsOrIcon", "Эскизы вместо значков" }, new[] { "ListviewAlphaSelect", "Прозрачный прямоугольник выделения" },
            new[] { "DragFullWindows", "Содержимое окна при перетаскивании" }, new[] { "ComboBoxAnimation", "Плавное раскрытие списков" },
            new[] { "FontSmoothing", "Сглаживание шрифтов" }, new[] { "ListBoxSmoothScrolling", "Плавная прокрутка списков" },
            new[] { "DropShadow", "Тени под окнами" } };

        // {ключ настройки, подпись, GUID}
        public static readonly string[][] DeskIcons = {
            new[] { "thispc", "Этот компьютер", "{20d04fe0-3aea-1069-a2d8-08002b30309d}" }, new[] { "userfiles", "Файлы пользователя", "{59031a47-3f72-44a7-89c5-5595fe6b30ee}" },
            new[] { "network", "Сеть", "{f02c1a0d-be21-4350-88b0-7367fc96ef3c}" }, new[] { "recyclebin", "Корзина", "{645ff040-5081-101b-9f08-00aa002f954e}" },
            new[] { "controlpanel", "Панель управления", "{5399e694-6ce5-4d6c-8fce-1d8870fdcba0}" }, new[] { "desktop", "Рабочий стол", "{b4bfcc3a-db2c-424c-b029-7fe99a87c641}" },
            new[] { "documents", "Документы", "{a8cdff1c-4878-43be-b5fd-f8091c1c60d0}" }, new[] { "downloads", "Загрузки", "{374de290-123f-4565-9164-39c4925e467b}" },
            new[] { "music", "Музыка", "{1cf1260c-4dd0-4ebb-811f-33c572699fde}" }, new[] { "pictures", "Изображения", "{3add1653-eb32-4cb0-bbd7-dfa0abb5acca}" },
            new[] { "videos", "Видео", "{a0953c92-50dc-43bf-be83-3742fed03c9c}" }, new[] { "gallery", "Галерея (Windows 11)", "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}" },
            new[] { "home", "Главная (Windows 11)", "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}" } };

        // {ключ настройки, подпись, 16 байт значения VisiblePlaces в Base64}
        public static readonly string[][] StartFolders = {
            new[] { "settings", "Параметры", "hghzUqpRQ0Kfeyd2WEZZ1A==" }, new[] { "explorer", "Проводник", "vCSKFAzWiUKggG7Zu6JIgg==" },
            new[] { "documents", "Документы", "ztU0LVr6Q0WC8iLm6vd3PA==" }, new[] { "downloads", "Загрузки", "L7Nn496JVUO/zmHzexipNw==" },
            new[] { "music", "Музыка", "IAYLsFF/MkyqHjTMVH9zFQ==" }, new[] { "pictures", "Изображения", "oAc/OArogEywWobbhF28TQ==" },
            new[] { "videos", "Видео", "xaWzQoZ99EKApJP6ynqItQ==" }, new[] { "network", "Сеть", "RIF1/g0IrkKL2jTtl7ZjlA==" },
            new[] { "personal", "Личная папка", "SrC9dEr5aE+L1kOYBx2ovA==" } };
    }
}
