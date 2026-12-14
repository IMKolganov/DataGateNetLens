using System.Globalization;

namespace DataGateNetLens.Installer;

/// <summary>All texts of the installer in both languages. The window takes them as resources by key.</summary>
internal static class InstallerText
{
    public const string English = "en", Russian = "ru";

    public static string Language { get; set; } =
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Russian ? Russian : English;

    public static readonly IReadOnlyDictionary<string, (string En, string Ru)> All =
        new Dictionary<string, (string, string)>
        {
            ["WindowTitle"] = ("DataGate NetLens Setup", "Установка DataGate NetLens"),
            ["ThemeLight"] = ("Light", "Светлая"),
            ["ThemeDark"] = ("Dark", "Тёмная"),
            ["Back"] = ("Back", "Назад"),
            ["Next"] = ("Next", "Далее"),
            ["Cancel"] = ("Cancel", "Отмена"),
            ["Uninstall"] = ("Uninstall", "Удалить"),
            ["Install"] = ("Install", "Установить"),
            ["Update"] = ("Update", "Обновить"),
            ["Finish"] = ("Finish", "Готово"),
            ["Retry"] = ("Retry", "Повторить"),
            ["Version"] = ("Version {0}", "Версия {0}"),

            ["Step"] = ("Step {0} of 4", "Шаг {0} из 4"),
            ["StepInstall"] = ("Installation", "Установка"),
            ["StepUninstall"] = ("Removal", "Удаление"),

            ["WelcomeTitle"] = ("Welcome", "Добро пожаловать"),
            ["WelcomeBody"] = (
                "This wizard installs the DataGate NetLens network monitor: a background service that counts the traffic of every application, and an interface with a tray icon.",
                "Мастер установит монитор сети DataGate NetLens: фоновую службу, которая считает трафик по приложениям, и интерфейс со значком в трее."),
            ["WelcomeInstalled"] = (
                "The program is already installed in {0}. You can update or uninstall it.",
                "Программа уже установлена в {0}. Её можно обновить или удалить."),
            ["WelcomeNext"] = ("Press “Next” to continue.", "Нажмите «Далее», чтобы продолжить."),

            ["PolicyTitle"] = ("Data and components", "О данных и компонентах"),
            ["PolicyAccept"] = ("I have read this and want to continue", "Я прочитал(а) и согласен(на) продолжить"),
            ["PolicyBody"] = (
                """
                What is collected. The program records which applications of this computer exchange data with which addresses, and how much. The history is kept only on this computer for 31 days and is not sent anywhere.

                Network requests. To show host names the program makes reverse DNS lookups. The network scanner queries the devices of the local subnet only when you start it or turn auto scan on.

                Rights. The service runs with system rights, the interface runs without elevation. No drivers are installed.

                Components. IP Geolocation by DB-IP (db-ip.com), CC BY 4.0 license. Map: Natural Earth. Flags: Flagpedia (flagcdn.com). The .NET, Avalonia, CommunityToolkit, TraceEvent and SQLite libraries are distributed under their own licenses.
                """,
                """
                Что собирается. Программа записывает, какие приложения этого компьютера с какими адресами обмениваются данными и сколько. История хранится только на этом компьютере 31 день и никуда не отправляется.

                Обращения в сеть. Чтобы показать имена хостов, программа делает обратные DNS-запросы. Сканер сети опрашивает устройства локальной подсети, только когда вы его запускаете или включаете автосканирование.

                Права. Служба работает с правами системы, интерфейс запускается без повышенных прав. Драйверы не устанавливаются.

                Компоненты. IP Geolocation by DB-IP (db-ip.com), лицензия CC BY 4.0. Карта: Natural Earth. Флаги: Flagpedia (flagcdn.com). Библиотеки .NET, Avalonia, CommunityToolkit, TraceEvent и SQLite распространяются на условиях их лицензий.
                """),

            ["PathTitle"] = ("Folder and shortcuts", "Папка и ярлыки"),
            ["Browse"] = ("Browse...", "Обзор..."),
            ["PathHint"] = ("Only inside {0}: the service runs with system rights.", "Только внутри {0}: служба работает с правами системы."),
            ["PathUpdate"] = ("The program is already installed and will be updated in the same folder.", "Программа уже установлена, она будет обновлена в той же папке."),
            ["Autostart"] = ("Start in the tray when I sign in to Windows", "Запускать в трее при входе в Windows"),
            ["StartMenu"] = ("Shortcut in the Start menu", "Ярлык в меню «Пуск»"),
            ["Desktop"] = ("Shortcut on the desktop", "Ярлык на рабочем столе"),
            ["FolderDialog"] = ("Installation folder", "Папка установки"),

            ["UninstallTitle"] = ("Uninstall the program", "Удаление программы"),
            ["UninstallBody"] = ("The service, program files, shortcuts and autostart will be removed.", "Будут удалены служба, файлы программы, ярлыки и автозапуск."),
            ["RemoveData"] = ("Delete the collected traffic history and my settings too", "Удалить также накопленную историю трафика и мои настройки"),

            ["Installing"] = ("Installing...", "Устанавливаем..."),
            ["Uninstalling"] = ("Uninstalling...", "Удаляем..."),
            ["InstallFailed"] = ("Installation failed", "Установить не получилось"),
            ["UninstallFailed"] = ("Removal failed", "Удалить не получилось"),
            ["Error"] = ("Error: {0}", "Ошибка: {0}"),
            ["Installed"] = ("Installation complete", "Установка завершена"),
            ["Uninstalled"] = ("The program is removed", "Программа удалена"),
            ["InstalledBody"] = ("The service is running and has started counting traffic.", "Служба запущена и начала считать трафик."),
            ["UninstalledBody"] = ("DataGate NetLens has been removed from this computer.", "DataGate NetLens удалён с этого компьютера."),
            ["Launch"] = ("Start DataGate NetLens", "Запустить DataGate NetLens"),

            ["ServiceDescription"] = ("Network traffic accounting by application", "Учёт сетевого трафика по приложениям"),
            ["LogNoPayload"] = (
                "This build of the installer does not contain the program. Build it with scripts\\Build-Installer.ps1.",
                "В этой сборке установщика нет самой программы. Соберите его через scripts\\Build-Installer.ps1."),
            ["LogFolder"] = ("Installation folder: {0}", "Папка установки: {0}"),
            ["LogUnpack"] = ("Unpacking files...", "Распаковка файлов..."),
            ["LogStopOld"] = ("Stopping the previous version...", "Остановка прежней версии..."),
            ["LogReplace"] = ("Replacing files...", "Замена файлов..."),
            ["LogSecureData"] = ("Setting rights on the data folder...", "Настройка прав на папку данных..."),
            ["LogService"] = ("Registering and starting the service...", "Регистрация и запуск службы..."),
            ["LogShortcuts"] = ("Shortcuts and autostart...", "Ярлыки и автозапуск..."),
            ["LogDone"] = ("Done.", "Готово."),
            ["LogRemoveService"] = ("Stopping and removing the service...", "Остановка и удаление службы..."),
            ["LogRemoveEntries"] = ("Removing shortcuts, autostart and the system entry...", "Удаление ярлыков, автозапуска и записи в системе..."),
            ["LogRemoveFiles"] = ("Removing files...", "Удаление файлов..."),
            ["LogDataRemoved"] = ("The history is deleted.", "История удалена."),
            ["LogDataKept"] = ("The history stays in {0}", "История осталась в {0}"),
            ["LogRemoved"] = ("The program is removed.", "Программа удалена."),

            ["ErrorFullPath"] = ("Enter the full path of the installation folder.", "Укажите полный путь к папке установки."),
            ["ErrorOutside"] = ("The program can be installed only inside {0}.", "Программу можно установить только внутри {0}."),
            ["Downgrade"] = ("Version {0} is installed, this setup has the older {1}. Install the older one?",
                "Установлена версия {0}, а в этом установщике более старая {1}. Поставить старую?"),
            ["AlreadyRunning"] = ("The setup is already running.", "Установщик уже запущен."),
            ["ErrorForeign"] = ("The folder is not empty and has no DataGate NetLens in it. Choose another one.", "Папка не пуста и в ней нет DataGate NetLens. Выберите другую."),
            ["ErrorPackagePath"] = ("Invalid path in the package: {0}", "Недопустимый путь в пакете: {0}"),
            ["ErrorPackagePart"] = ("The package has no {0} folder.", "В пакете нет папки {0}."),
            ["ErrorLink"] = ("{0} is a link, the installation is stopped.", "{0} является ссылкой, установка остановлена."),
            ["ErrorTool"] = ("{0} exited with code {1}. {2}", "{0} завершился с кодом {1}. {2}"),
        };

    public static string T(string key, params object[] args)
    {
        var (en, ru) = All[key];
        var text = Language == Russian ? ru : en;
        return args.Length == 0 ? text : string.Format(text, args);
    }
}
