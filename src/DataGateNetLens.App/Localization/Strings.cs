using System.Globalization;

namespace DataGateNetLens.App.Localization;

/// <summary>
/// All texts of the interface in both languages. The service sends language neutral values,
/// so everything a person reads is chosen here.
/// </summary>
public static class Strings
{
    public const string English = "en", Russian = "ru";

    public static string Language { get; set; } = English;

    /// <summary>For numbers and dates.</summary>
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Language == Russian ? "ru-RU" : "en-US");

    internal static readonly IReadOnlyDictionary<string, (string En, string Ru)> All =
        new Dictionary<string, (string, string)>
        {
            ["NavTraffic"] = ("Traffic", "Трафик"),
            ["NavApps"] = ("Apps", "Приложения"),
            ["NavLog"] = ("Log", "Журнал"),
            ["NavScanner"] = ("Network scanner", "Сканер сети"),
            ["NavHardware"] = ("Resources", "Ресурсы"),
            ["Theme"] = ("Theme", "Тема"),
            ["Language"] = ("Language", "Язык"),
            ["ThemeSystem"] = ("System", "Как в системе"),
            ["ThemeLight"] = ("Light", "Светлая"),
            ["ThemeDark"] = ("Dark", "Тёмная"),
            ["MapCredit"] = ("map: Natural Earth", "карта: Natural Earth"),
            ["TrayOpen"] = ("Open", "Открыть"),
            ["TrayExit"] = ("Exit", "Выход"),
            ["TrayPause"] = ("Pause notifications", "Приостановить уведомления"),

            ["NavSettings"] = ("Settings", "Настройки"),
            ["DataPlan"] = ("Data limit", "Лимит трафика"),
            ["PlanPeriod"] = ("Period", "Период"),
            ["PlanOff"] = ("No limit", "Без лимита"),
            ["PlanDay"] = ("Day", "Сутки"),
            ["PlanMonth"] = ("Month", "Месяц"),
            ["PlanSize"] = ("Limit, GB", "Лимит, ГБ"),
            ["PlanResetDay"] = ("Starts on day", "Начинается с числа"),
            ["PlanApply"] = ("Apply", "Применить"),
            ["PlanHint"] = ("Counts internet traffic, without the local network. Warns at 80% and 100%; nothing is blocked. With a limit, history is kept for at least a month.",
                "Считается интернет-трафик, без локальной сети. Предупреждает на 80% и 100%, ничего не блокирует. С лимитом история хранится не меньше месяца."),
            ["PlanUsed"] = ("Limit: {0} of {1} ({2}%)", "Лимит: {0} из {1} ({2}%)"),
            ["DataLimit"] = ("Data limit", "Лимит трафика"),
            ["EventDataLimit"] = ("{0}% of the data limit is used", "израсходовано {0}% лимита трафика"),
            ["NotifyDataLimit"] = ("The data limit is nearly or fully used", "Лимит трафика почти или полностью израсходован"),
            ["Export"] = ("Export to CSV", "Экспорт в CSV"),
            ["CsvPath"] = ("File", "Файл"),
            ["CsvDown"] = ("Received, bytes", "Получено, байт"),
            ["CsvUp"] = ("Sent, bytes", "Отправлено, байт"),
            ["CsvType"] = ("Type", "Тип"),
            ["Appearance"] = ("Appearance", "Внешний вид"),
            ["Behaviour"] = ("Behaviour", "Поведение"),
            ["Autostart"] = ("Start with Windows, in the tray", "Запускать вместе с Windows, в трее"),
            ["CloseToTray"] = ("The close button keeps the program in the tray", "Крестик сворачивает программу в трей"),
            ["Notifications"] = ("Notifications", "Уведомления"),
            ["NotificationsOn"] = ("Show notifications", "Показывать уведомления"),
            ["NotifyFirstActivity"] = ("An app goes online for the first time", "Программа впервые выходит в сеть"),
            ["NotifyAppChanged"] = ("An app was updated", "Программа обновилась"),
            ["NotifyNewDevice"] = ("A new device in the network", "Новое устройство в сети"),
            ["NotifyRemoteDesktop"] = ("Remote desktop connection to this computer", "Подключение к этому компьютеру по удалённому столу"),
            ["NotifyNetworkSettings"] = ("Change of DNS, proxy, the hosts file or network adapters", "Смена DNS, прокси, файла hosts или сетевых адаптеров"),
            ["NotifyInternet"] = ("The internet is lost or back", "Интернет пропал или вернулся"),
            ["NotifyDevicePresence"] = ("A device left the network or came back", "Устройство ушло из сети или вернулось"),
            ["RemoteDesktop"] = ("Remote desktop", "Удалённый доступ"),
            ["DnsChanged"] = ("DNS servers", "DNS-серверы"),
            ["ProxyChanged"] = ("Proxy", "Прокси"),
            ["InternetAccess"] = ("Internet access", "Доступ в интернет"),
            ["HostsChanged"] = ("System file", "Системный файл"),
            ["AdaptersChanged"] = ("Network adapters", "Сетевые адаптеры"),
            ["DeviceLeft"] = ("Device gone", "Устройство ушло"),
            ["DeviceBack"] = ("Device back", "Устройство вернулось"),
            ["EventRemoteDesktop"] = ("connected over remote desktop, user {0}", "подключился по удалённому рабочему столу, пользователь {0}"),
            ["EventDns"] = ("DNS changed: {0}", "сменились DNS: {0}"),
            ["EventProxy"] = ("proxy changed: {0}", "сменился прокси: {0}"),
            ["EventInternetLost"] = ("access is lost", "доступ пропал"),
            ["EventInternetRestored"] = ("access is back after {0} min", "доступ вернулся, не было {0} мин"),
            ["EventHosts"] = ("was changed: {0}", "файл изменён: {0}"),
            ["EventAdapterAdded"] = ("adapter appeared", "появился адаптер"),
            ["EventAdapterRemoved"] = ("adapter is gone", "адаптер пропал"),
            ["EventDeviceLeft"] = ("left the network {0}", "ушло из сети {0}"),
            ["EventDeviceBack"] = ("is back on the network {0}", "вернулось в сеть {0}"),
            ["Vendor"] = ("Manufacturer", "Производитель"),
            ["RandomAddress"] = ("random address", "случайный адрес"),
            ["History"] = ("History", "История"),
            ["KeepHistory"] = ("Keep traffic history", "Хранить историю трафика"),
            ["Days7"] = ("7 days", "7 дней"),
            ["Days31"] = ("1 month", "1 месяц"),
            ["Days92"] = ("3 months", "3 месяца"),
            ["Days366"] = ("1 year", "1 год"),
            ["ClearHistory"] = ("Clear history…", "Очистить историю…"),
            ["ClearConfirm"] = ("Delete all traffic and the log", "Удалить весь трафик и журнал"),
            ["Cancel"] = ("Cancel", "Отмена"),
            ["Cleared"] = ("The history is cleared.", "История очищена."),
            ["NeedsService"] = ("Available when the service is running.", "Доступно, когда служба запущена."),
            ["About"] = ("About", "О программе"),
            ["VersionText"] = ("Version {0}", "Версия {0}"),
            ["DataSources"] = ("Country lookup: IP Geolocation by DB-IP (db-ip.com), CC BY 4.0. Map: Natural Earth. Flags: flagcdn.com. Manufacturers: IEEE registry.",
                "Определение стран: IP Geolocation by DB-IP (db-ip.com), CC BY 4.0. Карта: Natural Earth. Флаги: flagcdn.com. Производители: реестр IEEE."),
            ["Libraries"] = ("Built with .NET, Avalonia, TraceEvent and SQLite.", "Собрано на .NET, Avalonia, TraceEvent и SQLite."),
            ["OpenLogs"] = ("Open the program's log folder", "Открыть папку с журналом ошибок"),

            ["StillRunning"] = ("Still running in the tray. Click here or the tray icon to open.",
                "Программа осталась в трее. Нажмите сюда или на значок, чтобы открыть."),
            ["DemoBanner"] = ("Demo mode: every program and number here is invented.",
                "Демо-режим: все программы и цифры здесь выдуманные."),
            ["StartService"] = ("Start the service", "Запустить службу"),
            ["ServiceMissing"] = ("The monitoring service is not installed. Run DataGateNetLensSetup.",
                "Служба мониторинга не установлена. Запустите установщик DataGateNetLensSetup."),
            ["OpenFolder"] = ("Open file location", "Открыть расположение файла"),
            ["CopyPath"] = ("Copy path", "Скопировать путь"),
            ["CopyHosts"] = ("Copy hosts", "Скопировать хосты"),

            ["Connecting"] = ("Connecting to the service…", "Подключение к службе…"),
            ["ServiceDown"] = ("The monitoring service is not running.", "Служба мониторинга не запущена."),
            ["Status.monitoring"] = ("Monitoring is on", "Мониторинг включён"),
            ["Status.needs-admin"] = ("No administrator rights: run the service elevated", "Нет прав администратора: службу нужно запустить с повышенными правами"),
            ["Status.not-started"] = ("The monitor is not started", "Монитор не запущен"),
            ["Status.demo"] = ("Demo mode: the data is not real", "Демо-режим: данные ненастоящие"),
            ["Status.unsupported"] = ("Monitoring is not implemented on this system yet", "Мониторинг на этой системе ещё не реализован"),

            ["Range5Minutes"] = ("5 minutes", "5 минут"),
            ["Range3Hours"] = ("3 hours", "3 часа"),
            ["Range24Hours"] = ("24 hours", "24 часа"),
            ["RangeWeek"] = ("Week", "Неделя"),
            ["RangeMonth"] = ("Month", "Месяц"),
            ["Graph"] = ("Graph", "График"),
            ["Summary"] = ("Summary", "Сводка"),
            ["Map"] = ("Map", "Карта"),
            ["Filter"] = ("Filter: app, host, address", "Фильтр: приложение, хост, адрес"),
            ["Apps"] = ("Apps", "Приложения"),
            ["Hosts"] = ("Hosts", "Хосты"),
            ["TrafficTypes"] = ("Traffic types", "Типы трафика"),
            ["Countries"] = ("Countries", "Страны"),
            ["PerSecond"] = ("per second", "в секунду"),
            ["PerMinutes"] = ("per {0} min", "за {0} мин"),
            ["More"] = ("{0} more", "ещё {0}"),
            ["Less"] = ("Show fewer", "Свернуть"),
            ["Host"] = ("Host", "Хост"),
            ["Country"] = ("Country", "Страна"),
            ["Period"] = ("Period", "Отрезок"),
            ["RemoveFilter"] = ("Remove the filter", "Снять фильтр"),

            ["Type.Other"] = ("Other", "Другое"),
            ["Type.Remote Desktop"] = ("Remote Desktop", "Удалённый рабочий стол"),
            ["Type.IPP (printing)"] = ("IPP (printing)", "IPP (печать)"),
            ["LocalNetwork"] = ("Local network", "Локальная сеть"),
            ["UnknownCountry"] = ("Other", "Другое"),

            ["Search"] = ("Search", "Поиск"),
            ["Close"] = ("Close", "Закрыть"),
            ["NoTraffic"] = ("No traffic at this time", "В это время трафика не было"),
            ["App"] = ("App", "Приложение"),
            ["Version"] = ("Version", "Версия"),
            ["Total"] = ("Total", "Всего"),
            ["Traffic"] = ("Traffic", "Трафик"),

            ["Important"] = ("Important", "Важные"),
            ["All"] = ("All", "Все"),
            ["AllTime"] = ("All time", "За всё время"),
            ["Today"] = ("Today", "Сегодня"),
            ["Yesterday"] = ("Yesterday", "Вчера"),
            ["Last7Days"] = ("Last 7 days", "За 7 дней"),
            ["MarkAllRead"] = ("Mark all as read", "Отметить все прочитанными"),
            ["FirstActivity"] = ("First network activity", "Первая сетевая активность"),
            ["AppChanged"] = ("App changed", "Приложение изменилось"),
            ["NewDevice"] = ("New device", "Новое устройство"),
            ["Monitoring"] = ("Monitoring", "Мониторинг"),
            ["EventFirstActivity"] = ("went online for the first time: {0}", "впервые вышло в сеть: {0}"),
            ["EventAppChanged"] = ("changed version: {0}", "изменилась версия: {0}"),
            ["EventNewDevice"] = ("new device on network {0}", "новое устройство в сети {0}"),
            ["NewEvents"] = ("New events: {0}", "Новых событий: {0}"),

            ["Scan"] = ("Scan", "Сканировать"),
            ["Scanning"] = ("Scanning…", "Сканирование…"),
            ["ScannedAt"] = ("Scanned: {0}", "Просканировано: {0}"),
            ["AutoScan"] = ("Auto scan", "Автоскан"),
            ["NoNetwork"] = ("No network", "Нет сети"),
            ["Type"] = ("Type", "Тип"),
            ["Name"] = ("Name", "Имя"),
            ["System"] = ("System", "Система"),
            ["MacAddress"] = ("MAC address", "MAC-адрес"),
            ["LastSeen"] = ("Last seen", "Был в сети"),
            ["FirstSeen"] = ("First seen", "Появился"),
            ["Device.this-computer"] = ("This computer", "Этот компьютер"),
            ["Device.router"] = ("Router", "Роутер"),
            ["Device.device"] = ("Device", "Устройство"),

            ["Cpu"] = ("Processor", "Процессор"),
            ["MemoryUsed"] = ("Memory used", "Память занята"),
            ["DiskRead"] = ("Disk read", "Чтение диска"),
            ["DiskWrite"] = ("Disk write", "Запись на диск"),
            ["Gpu"] = ("Graphics card", "Видеокарта"),
            ["GpuMemory"] = ("Video memory", "Видеопамять"),
            ["Memory"] = ("Memory", "Память"),
            ["WholeComputer"] = ("Whole computer", "Весь компьютер"),
            ["ColCpu"] = ("CPU", "ЦП"),
            ["ColRead"] = ("Read", "Чтение"),
            ["ColWrite"] = ("Write", "Запись"),
            ["ColGpu"] = ("GPU", "ГП"),
            ["InputOutput"] = ("Read and write", "Чтение и запись"),
            ["IoHint"] = ("Everything the program reads and writes: files, also from the cache, and pipes.",
                "Всё, что программа читает и пишет: файлы, в том числе из кэша, и каналы."),
            ["ProcessCount"] = ("Processes: {0}", "Процессов: {0}"),
            ["Disk"] = ("Disk", "Диск"),

            ["Byte"] = ("B", "Б"),
            ["KiloByte"] = ("KB", "КБ"),
            ["MegaByte"] = ("MB", "МБ"),
            ["GigaByte"] = ("GB", "ГБ"),
            ["Second"] = ("s", "с"),
        };

    public static string T(string key) =>
        All.TryGetValue(key, out var text) ? Language == Russian ? text.Ru : text.En : key;

    public static string F(string key, params object[] args) => string.Format(Culture, T(key), args);

    /// <summary>Translates a value sent by the service, an unknown one is shown as it came.</summary>
    public static string Value(string group, string value)
    {
        if (All.ContainsKey($"{group}.{value}"))
            return T($"{group}.{value}");

        // "Other:7680" is the unknown traffic of a port.
        return group == "Type" && value.StartsWith("Other:", StringComparison.Ordinal)
            ? $"{T("Type.Other")} {value["Other:".Length..]}"
            : value;
    }
}
