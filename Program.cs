using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Globalization;

namespace DiscordGameDetector;

public class ExecutableInfo
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("os")] public string Os { get; set; } = "";
    [JsonPropertyName("is_launcher")] public bool IsLauncher { get; set; }
    [JsonPropertyName("arguments")] public string? Arguments { get; set; }
}

public class DetectableGame
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("aliases")] public string[]? Aliases { get; set; }
    [JsonPropertyName("executables")] public ExecutableInfo[]? Executables { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("appid")] public string? AppId { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? "Unknown" : Name;

    // Известные переопределения: Discord детектит только конкретные имена процессов.
    // executable берется из detectable.json для каждой версии;
    // если executables пуст — fallback на MinecraftLauncher.exe.
    private static readonly Dictionary<string, string> ExeOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Minecraft"] = "minecraft.windows.exe",
        ["Minecraft: Java Edition"] = "MinecraftLauncher.exe",
        ["MinecraftLauncher.exe"] = "minecraft.windows.exe",
        ["Minecraft Preview"] = "MinecraftLauncher.exe",
        ["Minecraft: Java & Bedrock Edition"] = "MinecraftLauncher.exe",
        ["Minecraft Dungeons"] = "dungeons-win64-shipping.exe",
        ["MINECRAFT: Legends"] = "minecraftlegends.windows.exe",
        ["Minecraft: Story Mode - Season Two"] = "minecraft2.exe",
        ["Minecraft: Story Mode"] = "minecraftstorymode.exe",
        ["Minecraft Dungeons II"] = "MinecraftLauncher.exe",
        ["Minecraft: Story Mode - A Telltale Games Series: Season Pass Disc"] = "MinecraftLauncher.exe",
        ["Minecraft: Story Mode Season Two - Episode 1: Hero in Residence"] = "MinecraftLauncher.exe",
    };

    // Публичный доступ к ExeOverrides для Manual Mode.
    public static bool TryGetOverride(string name, out string? exe)
    {
        return ExeOverrides.TryGetValue(name, out exe);
    }

    public string ExeName
    {
        get
        {
            // 1. Известные переопределения (приоритет)
            if (ExeOverrides.TryGetValue(Name, out var overrideExe))
                return overrideExe;

            // 2. Из executables[].name в detectable.json
            if (Executables != null)
            {
                foreach (var ex in Executables)
                {
                    if (ex == null) continue;
                    var os = ex.Os ?? "";
                    if (!string.Equals(os, "win32", StringComparison.OrdinalIgnoreCase) &&
                        !string.IsNullOrEmpty(os)) continue;
                    var raw = ex.Name ?? "";
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    if (raw.StartsWith(">")) raw = raw.Substring(1);
                    var lastSlash = raw.LastIndexOf('/');
                    var fileName = lastSlash >= 0 ? raw.Substring(lastSlash + 1) : raw;
                    if (!string.IsNullOrWhiteSpace(fileName))
                        return fileName.Trim();
                }
            }

            // 3. Fallback: генерация из Name
            return GenerateExeName(Name);
        }
    }

    public string ExeNameNoExt => Path.GetFileNameWithoutExtension(ExeName);

    public bool IsSteam => string.Equals(Type, "steam", StringComparison.OrdinalIgnoreCase);

    private static string GenerateExeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "unknown.exe";
        var sb = new StringBuilder();
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        var baseName = sb.ToString();
        if (string.IsNullOrEmpty(baseName)) baseName = "unknown";
        if (!baseName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            baseName += ".exe";
        return baseName;
    }
}

// ---------- Темизация ----------
public enum AppTheme { Auto, Light, Dark }

public static class ThemeManager
{
    private static readonly Color LightBack = Color.White;
    private static readonly Color LightFore = Color.Black;
    private static readonly Color LightControl = Color.FromArgb(245, 245, 245);
    private static readonly Color LightBorder = Color.FromArgb(180, 180, 180);
    private static readonly Color LightButtonBack = Color.FromArgb(235, 235, 235);
    private static readonly Color LightButtonFore = Color.Black;
    private static readonly Color LightListBack = Color.White;
    private static readonly Color LightListFore = Color.Black;
    private static readonly Color LightSelectedBack = Color.FromArgb(0, 120, 215);
    private static readonly Color LightSelectedFore = Color.White;
    private static readonly Color LightLogBack = Color.FromArgb(250, 250, 250);
    private static readonly Color LightLogFore = Color.Black;

    private static readonly Color DarkBack = Color.FromArgb(32, 32, 32);
    private static readonly Color DarkFore = Color.FromArgb(230, 230, 230);
    private static readonly Color DarkControl = Color.FromArgb(45, 45, 45);
    private static readonly Color DarkBorder = Color.FromArgb(60, 60, 60);
    private static readonly Color DarkButtonBack = Color.FromArgb(55, 55, 55);
    private static readonly Color DarkButtonFore = Color.FromArgb(230, 230, 230);
    private static readonly Color DarkListBack = Color.FromArgb(38, 38, 38);
    private static readonly Color DarkListFore = Color.FromArgb(230, 230, 230);
    private static readonly Color DarkSelectedBack = Color.FromArgb(0, 120, 215);
    private static readonly Color DarkSelectedFore = Color.White;
    private static readonly Color DarkLogBack = Color.FromArgb(30, 30, 30);
    private static readonly Color DarkLogFore = Color.FromArgb(200, 200, 200);

    public static AppTheme Current { get; set; } = AppTheme.Auto;

    public static bool IsDark
    {
        get
        {
            if (Current == AppTheme.Light) return false;
            if (Current == AppTheme.Dark) return true;
            return IsSystemDark();
        }
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key == null) return false;
            var val = key.GetValue("AppsUseLightTheme");
            if (val is int i) return i == 0;
        }
        catch { }
        return false;
    }

    public static Color Back => IsDark ? DarkBack : LightBack;
    public static Color Fore => IsDark ? DarkFore : LightFore;
    public static Color Control => IsDark ? DarkControl : LightControl;
    public static Color Border => IsDark ? DarkBorder : LightBorder;
    public static Color ButtonBack => IsDark ? DarkButtonBack : LightButtonBack;
    public static Color ButtonFore => IsDark ? DarkButtonFore : LightButtonFore;
    public static Color ListBack => IsDark ? DarkListBack : LightListBack;
    public static Color ListFore => IsDark ? DarkListFore : LightListFore;
    public static Color SelectedBack => IsDark ? DarkSelectedBack : LightSelectedBack;
    public static Color SelectedFore => IsDark ? DarkSelectedFore : LightSelectedFore;
    public static Color LogBack => IsDark ? DarkLogBack : LightLogBack;
    public static Color LogFore => IsDark ? DarkLogFore : LightLogFore;

    public static void ApplyToControl(Control c)
    {
        c.BackColor = Back;
        c.ForeColor = Fore;
        foreach (Control child in c.Controls)
            ApplyToControlRecursive(child);
    }

    private static void ApplyToControlRecursive(Control c)
    {
        switch (c)
        {
            case Form f:
                f.BackColor = Back;
                f.ForeColor = Fore;
                break;
            case Label l:
                l.BackColor = Back;
                l.ForeColor = Fore;
                break;
            case Button b:
                b.BackColor = ButtonBack;
                b.ForeColor = ButtonFore;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Border;
                break;
            case TextBox t:
                t.BackColor = ListBack;
                t.ForeColor = ListFore;
                t.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListBox lb:
                lb.BackColor = LogBack;
                lb.ForeColor = LogFore;
                lb.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListView lv:
                lv.BackColor = ListBack;
                lv.ForeColor = ListFore;
                break;
        }
        foreach (Control child in c.Controls)
            ApplyToControlRecursive(child);
    }

    public static void ApplyToListView(ListView lv)
    {
        lv.BackColor = ListBack;
        lv.ForeColor = ListFore;
        foreach (ColumnHeader ch in lv.Columns)
        {
            // ColumnHeader colors are system-drawn; we only set Back/Fore.
        }
    }
}

// ---------- Локализация ----------
public enum AppLanguage { Auto, Russian, English }

public static class LocalizationManager
{
    private static readonly Dictionary<string, Dictionary<string, string>> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ru"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AppTitle"] = "Discord Game Detector — Fake Process Launcher",
            ["TosWarning"] = "! ВНИМАНИЕ: Это может нарушать Условия обслуживания Discord (ToS). Используйте на свой страх и риск. Мы не несем ответственности за блокировки аккаунтов.",
            ["SearchLabel"] = "Поиск игры:",
            ["ThemeLabel"] = "Тема:",
            ["LanguageLabel"] = "Язык:",
            ["ThemeAuto"] = "Авто",
            ["ThemeLight"] = "Светлая",
            ["ThemeDark"] = "Тёмная",
            ["LangRussian"] = "Русский",
            ["LangEnglish"] = "English",
            ["ColumnGame"] = "Игра",
            ["ColumnExecutable"] = "Исполняемый файл",
            ["ColumnType"] = "Тип",
            ["ColumnStatus"] = "Статус",
            ["BtnRun"] = "Run (выбранную)",
            ["BtnStop"] = "Stop (выбранную)",
            ["BtnRefresh"] = "Обновить список",
            ["ManualLabel"] = "Manual Mode (имя процесса):",
            ["BtnManualRun"] = "Run Manual",
            ["BtnManualStop"] = "Stop Manual",
            ["LogLabel"] = "Лог:",
            ["StatusReady"] = "Готово",
            ["MsgNoGameSelected"] = "Не выбрана игра.",
            ["MsgEnterExeName"] = "Введите имя исполняемого файла.",
            ["MsgManualNotFound"] = "Manual: {0} — не найдено в detectable.json, Discord может не отобразить",
            ["MsgAlreadyRunningSystem"] = "{0} уже запущен в системе.",
            ["MsgAlreadyRunningApp"] = "{0} уже запущен этим приложением.",
            ["MsgCopying"] = "[1/4] Копирование: {0}",
            ["MsgStarting"] = "[2/4] Запуск процесса: {0} (путь: {1})",
            ["MsgWaitingWindow"] = "[3/4] Окно: ожидание создания (PID={1}, имя процесса: {0})",
            ["MsgWindowShown"] = "[4/4] Окно {0} ({1}) показано в углу экрана 160x90 (HWND=0x{2:X})",
            ["MsgWindowNotFound"] = "[4/4] Не удалось найти окно для {0} ({1})",
            ["MsgWindowShowFailed"] = "Не удалось показать окно {0}: {1}",
            ["MsgStarted"] = "Запущен: {0} ({1}) PID={2}",
            ["MsgErrorStart"] = "Ошибка запуска {0}: {1}",
            ["MsgStackTrace"] = "  StackTrace: {0}",
            ["MsgStopped"] = "Остановлен: {0} PID={1}",
            ["MsgErrorStop"] = "Ошибка остановки {0}: {1}",
            ["MsgNotRunningApp"] = "{0} не запущен этим приложением.",
            ["MsgSteamNotFound"] = "Steam не найден (steamapps). Укажите путь вручную.",
            ["MsgCacheBad"] = "Кэш битый, качаем с сети: {0}",
            ["MsgCacheStack"] = "  StackTrace: {0}",
            ["MsgLoadingNetwork"] = "Загрузка списка detectable-игр с Discord API...",
            ["MsgLoadedNetwork"] = "Загружено {0} игр из сети. Кэш: {1}",
            ["MsgNetworkUnavailable"] = "Сеть недоступна: {0}. Используем встроенный список.",
            ["MsgErrorLoad"] = "Ошибка загрузки: {0}",
            ["MsgErrorLoadStack"] = "  StackTrace: {0}",
            ["MsgFallbackBuiltIn"] = "Используем встроенный список.",
            ["MsgCreatedManifest"] = "Создан appmanifest: {0}",
            ["MsgCreateManifestFailed"] = "Не удалось создать appmanifest: {0}",
        },
        ["en"] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AppTitle"] = "Discord Game Detector — Fake Process Launcher",
            ["TosWarning"] = "! WARNING: This may violate Discord's Terms of Service. Use at your own risk. We are not responsible for account bans.",
            ["SearchLabel"] = "Search game:",
            ["ThemeLabel"] = "Theme:",
            ["LanguageLabel"] = "Language:",
            ["ThemeAuto"] = "Auto",
            ["ThemeLight"] = "Light",
            ["ThemeDark"] = "Dark",
            ["LangRussian"] = "Русский",
            ["LangEnglish"] = "English",
            ["ColumnGame"] = "Game",
            ["ColumnExecutable"] = "Executable",
            ["ColumnType"] = "Type",
            ["ColumnStatus"] = "Status",
            ["BtnRun"] = "Run (selected)",
            ["BtnStop"] = "Stop (selected)",
            ["BtnRefresh"] = "Refresh list",
            ["ManualLabel"] = "Manual Mode (process name):",
            ["BtnManualRun"] = "Run Manual",
            ["BtnManualStop"] = "Stop Manual",
            ["LogLabel"] = "Log:",
            ["StatusReady"] = "Ready",
            ["MsgNoGameSelected"] = "No game selected.",
            ["MsgEnterExeName"] = "Enter an executable file name.",
            ["MsgManualNotFound"] = "Manual: {0} — not found in detectable.json, Discord may not display it",
            ["MsgAlreadyRunningSystem"] = "{0} is already running in the system.",
            ["MsgAlreadyRunningApp"] = "{0} is already running by this application.",
            ["MsgCopying"] = "[1/4] Copying: {0}",
            ["MsgStarting"] = "[2/4] Starting process: {0} (path: {1})",
            ["MsgWaitingWindow"] = "[3/4] Window: waiting for creation (PID={1}, process name: {0})",
            ["MsgWindowShown"] = "[4/4] Window {0} ({1}) shown at screen corner 160x90 (HWND=0x{2:X})",
            ["MsgWindowNotFound"] = "[4/4] Could not find window for {0} ({1})",
            ["MsgWindowShowFailed"] = "Failed to show window {0}: {1}",
            ["MsgStarted"] = "Started: {0} ({1}) PID={2}",
            ["MsgErrorStart"] = "Error starting {0}: {1}",
            ["MsgStackTrace"] = "  StackTrace: {0}",
            ["MsgStopped"] = "Stopped: {0} PID={1}",
            ["MsgErrorStop"] = "Error stopping {0}: {1}",
            ["MsgNotRunningApp"] = "{0} is not running by this application.",
            ["MsgSteamNotFound"] = "Steam not found (steamapps). Specify path manually.",
            ["MsgCacheBad"] = "Cache corrupted, downloading from network: {0}",
            ["MsgCacheStack"] = "  StackTrace: {0}",
            ["MsgLoadingNetwork"] = "Loading detectable games list from Discord API...",
            ["MsgLoadedNetwork"] = "Loaded {0} games from network. Cache: {1}",
            ["MsgNetworkUnavailable"] = "Network unavailable: {0}. Using built-in list.",
            ["MsgErrorLoad"] = "Load error: {0}",
            ["MsgErrorLoadStack"] = "  StackTrace: {0}",
            ["MsgFallbackBuiltIn"] = "Using built-in list.",
            ["MsgCreatedManifest"] = "Created appmanifest: {0}",
            ["MsgCreateManifestFailed"] = "Failed to create appmanifest: {0}",
        },
    };

    public static AppLanguage Current { get; set; } = AppLanguage.Auto;

    private static string CurrentLanguageCode()
    {
        if (Current == AppLanguage.Russian) return "ru";
        if (Current == AppLanguage.English) return "en";
        // Auto: определить по текущей культуре UI Windows
        try
        {
            var ci = CultureInfo.CurrentUICulture;
            if (ci.Name.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return "ru";
        }
        catch { }
        return "en";
    }

    public static string L(string key)
    {
        var code = CurrentLanguageCode();
        if (Strings.TryGetValue(code, out var dict) && dict.TryGetValue(key, out var val))
            return val;
        return key;
    }

    public static string L(string key, params object[] args)
    {
        return string.Format(L(key), args);
    }
}

// ---------- Настройки ----------
public class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Auto;
    public AppLanguage Language { get; set; } = AppLanguage.Auto;
}

public static class SettingsStore
{
    private static readonly string SettingsFilePath = Path.Combine(
        Path.GetDirectoryName(Application.ExecutablePath) ?? AppContext.BaseDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var s = JsonSerializer.Deserialize<AppSettings>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (s != null) return s;
            }
        }
        catch { }
        return new AppSettings();
    }

    public static void Save(AppSettings s)
    {
        try
        {
            var json = JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFilePath, json);
        }
        catch { }
    }
}

public class MainForm : Form
{
    private const string DiscordApiUrl = "https://discord.com/api/applications/detectable";
    private const string FakeGameArg = "--fakegame";

    private static readonly HttpClient httpClient = new() { Timeout = TimeSpan.FromSeconds(15) };

    private readonly string exePath = Application.ExecutablePath;
    private readonly string appDir = Path.GetDirectoryName(Application.ExecutablePath) ?? AppContext.BaseDirectory;

    private readonly string gamesDir;
    private readonly string detectableJsonPath;
    private readonly string settingsPath;

    private List<DetectableGame> allGames = new();
    private readonly Dictionary<int, Process> runningByPid = new();
    private readonly Dictionary<string, Process> runningByName = new(StringComparer.OrdinalIgnoreCase);

    private bool gamesLoaded = false;
    private AppSettings settings = new();
    private AppLanguage language = AppLanguage.Auto;
    private bool isApplying = false;

    private TextBox searchBox = null!;
    private ListView gameList = null!;
    private Button btnRun = null!;
    private Button btnStop = null!;
    private Button btnRefresh = null!;
    private ComboBox cboTheme = null!;
    private ComboBox cboLanguage = null!;
    private TextBox txtManualExe = null!;
    private Label lblManual = null!;
    private Label lblSearch = null!;
    private Label lblTheme = null!;
    private Label lblLanguage = null!;
    private Label lblLog = null!;
    private Button btnManual = null!;
    private Button btnStopManual = null!;
    private ListBox logList = null!;
    private Label lblTos = null!;
    private Label lblStatus = null!;

    public MainForm()
    {
        settings = SettingsStore.Load();
        ThemeManager.Current = settings.Theme;
        language = settings.Language;
        LocalizationManager.Current = settings.Language;

        gamesDir = Path.Combine(appDir, "games");
        detectableJsonPath = Path.Combine(appDir, "detectable.json");
        settingsPath = Path.Combine(appDir, "settings.json");

        Text = LocalizationManager.L("AppTitle");
        Size = new Size(900, 650);
        MinimumSize = new Size(700, 500);
        StartPosition = FormStartPosition.CenterScreen;

        // Применяем тему до показа формы, чтобы не было мигания белым.
        ThemeManager.ApplyToControl(this);

        BuildUI();

        // Применяем язык к UI (без перезапуска).
        ApplyLanguage();

        // Применяем тему к только что созданным контролам.
        ApplyTheme();

        // Иконка формы и окна.
        try
        {
            var iconPath = Path.Combine(appDir, "icon.ico");
            if (File.Exists(iconPath))
                Icon = new Icon(iconPath);
        }
        catch { }

        // Подписка на смену темы Windows (для режима Авто).
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        // Загружаем список в фоне — UI не блокируется.
        Task.Run(LoadDetectableGamesAsync);
    }

    private void BuildUI()
    {
        SuspendLayout();

        var mainPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(10, 10, 10, 10),
        };
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // ToS
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // поиск + тема
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 55)); // список
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // кнопки Run/Stop/Обновить
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // Manual Mode
        mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 45)); // лог
        mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // статус

        lblTos = new Label
        {
            Text = LocalizationManager.L("TosWarning"),
            ForeColor = Color.DarkRed,
            Font = new Font(Font.FontFamily, 9f, FontStyle.Bold),
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 6, 8, 6),
            AutoSize = false,
            Height = 44,
            BackColor = Color.LightYellow,
        };
        mainPanel.Controls.Add(lblTos, 0, 0);

        // Строка поиска + выбор темы
        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, 0, 0, 8),
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        var searchPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0) };
        var searchInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
        };
        searchInner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        lblSearch = new Label { Text = LocalizationManager.L("SearchLabel"), AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 8, 4) };
        searchBox = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0) };
        searchBox.TextChanged += (_, _) => PopulateListSafe(searchBox.Text);
        searchInner.Controls.Add(lblSearch, 0, 0);
        searchInner.Controls.Add(searchBox, 1, 0);
        searchPanel.Controls.Add(searchInner);

        var themePanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        var themeInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
        };
        themeInner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        themeInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        lblTheme = new Label { Text = LocalizationManager.L("ThemeLabel"), AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 8, 4) };
        cboTheme = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Items = { LocalizationManager.L("ThemeAuto"), LocalizationManager.L("ThemeLight"), LocalizationManager.L("ThemeDark") },
            SelectedIndex = (int)settings.Theme,
            Margin = new Padding(0),
        };
        cboTheme.SelectedIndexChanged += (_, _) =>
        {
            settings.Theme = (AppTheme)cboTheme.SelectedIndex;
            ThemeManager.Current = settings.Theme;
            SettingsStore.Save(settings);
            ApplyTheme();
        };
        themeInner.Controls.Add(lblTheme, 0, 0);
        themeInner.Controls.Add(cboTheme, 1, 0);
        themePanel.Controls.Add(themeInner);

        var languagePanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        var languageInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
        };
        languageInner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        languageInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        lblLanguage = new Label { Text = LocalizationManager.L("LanguageLabel"), AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 8, 4) };
        cboLanguage = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Items = { LocalizationManager.L("LangRussian"), LocalizationManager.L("LangEnglish") },
            SelectedIndex = (int)settings.Language,
            Margin = new Padding(0),
        };
        cboLanguage.SelectedIndexChanged += (_, _) =>
        {
            language = (AppLanguage)cboLanguage.SelectedIndex;
            LocalizationManager.Current = language;
            settings.Language = language;
            SettingsStore.Save(settings);
            ApplyLanguage();
        };
        languageInner.Controls.Add(lblLanguage, 0, 0);
        languageInner.Controls.Add(cboLanguage, 1, 0);
        languagePanel.Controls.Add(languageInner);

        topBar.Controls.Add(searchPanel, 0, 0);
        topBar.Controls.Add(themePanel, 1, 0);
        topBar.Controls.Add(languagePanel, 2, 0);
        mainPanel.Controls.Add(topBar, 0, 1);

        // Список игр
        gameList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Clickable,
        };
        gameList.Columns.Add(LocalizationManager.L("ColumnGame"), 240);
        gameList.Columns.Add(LocalizationManager.L("ColumnExecutable"), 200);
        gameList.Columns.Add(LocalizationManager.L("ColumnType"), 80);
        gameList.Columns.Add(LocalizationManager.L("ColumnStatus"), 100);
        gameList.ColumnClick += (_, e) =>
        {
            gameList.ListViewItemSorter = new ListViewItemComparer(e.Column);
            gameList.Sort();
        };
        gameList.SelectedIndexChanged += (_, _) => UpdateStopButtonSafe();
        ThemeManager.ApplyToListView(gameList);
        mainPanel.Controls.Add(gameList, 0, 2);

        // Кнопки Run / Stop / Обновить
        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 8, 0, 0),
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
        };
        btnRun = new Button { Text = LocalizationManager.L("BtnRun"), Width = 150, Height = 34 };
        btnRun.Click += (_, _) => RunSelected();
        btnStop = new Button { Text = LocalizationManager.L("BtnStop"), Width = 150, Height = 34, Enabled = false };
        btnStop.Click += (_, _) => StopSelected();
        btnRefresh = new Button { Text = LocalizationManager.L("BtnRefresh"), Width = 150, Height = 34 };
        btnRefresh.Click += (_, _) =>
        {
            gamesLoaded = false;
            Task.Run(LoadDetectableGamesAsync);
        };
        btnPanel.Controls.Add(btnRun);
        btnPanel.Controls.Add(btnStop);
        btnPanel.Controls.Add(btnRefresh);
        mainPanel.Controls.Add(btnPanel, 0, 3);

        // Manual Mode
        var manualPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };
        var manualLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
        };
        manualLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        manualLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        manualLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        lblManual = new Label { Text = LocalizationManager.L("ManualLabel"), Dock = DockStyle.Fill, Padding = new Padding(0, 4, 8, 4) };
        txtManualExe = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0) };
        btnManual = new Button { Text = LocalizationManager.L("BtnManualRun"), Width = 120, Height = 30, Dock = DockStyle.Fill };
        btnManual.Click += (_, _) => RunManual();
        btnStopManual = new Button { Text = LocalizationManager.L("BtnManualStop"), Width = 120, Height = 30, Dock = DockStyle.Fill, Enabled = false };
        btnStopManual.Click += (_, _) => StopManual();

        manualLayout.Controls.Add(lblManual, 0, 0);
        manualLayout.Controls.Add(txtManualExe, 1, 0);
        manualLayout.Controls.Add(btnManual, 2, 0);
        manualLayout.Controls.Add(new Label { Dock = DockStyle.Fill }, 0, 1);
        manualLayout.Controls.Add(new Label { Dock = DockStyle.Fill }, 1, 1);
        manualLayout.Controls.Add(btnStopManual, 2, 1);

        manualPanel.Controls.Add(manualLayout);
        mainPanel.Controls.Add(manualPanel, 0, 4);

        // Лог
        var logPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 0) };
        var logLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
        };
        logLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        logLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        lblLog = new Label { Text = LocalizationManager.L("LogLabel"), Dock = DockStyle.Fill, Padding = new Padding(0, 2, 0, 2) };
        logList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
        };
        lblStatus = new Label { Text = LocalizationManager.L("StatusReady"), Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 4), AutoSize = false, Height = 20 };

        logLayout.Controls.Add(lblLog, 0, 0);
        logLayout.Controls.Add(logList, 0, 1);
        logLayout.Controls.Add(lblStatus, 0, 2);
        logPanel.Controls.Add(logLayout);
        mainPanel.Controls.Add(logPanel, 0, 5);

        Controls.Add(mainPanel);
        ResumeLayout(false);
    }

    private void ApplyTheme()
    {
        if (isApplying) return;
        isApplying = true;
        try
        {
            ThemeManager.ApplyToControl(this);
            ThemeManager.ApplyToListView(gameList);
            lblStatus.BackColor = ThemeManager.Back;
            lblStatus.ForeColor = ThemeManager.Fore;
            lblTos.BackColor = Color.LightYellow;
            lblTos.ForeColor = Color.Black; // Контрастно и в тёмной, и в светлой теме
            Invalidate();
            Refresh();
        }
        finally
        {
            isApplying = false;
        }
    }

    private void ApplyLanguage()
    {
        if (isApplying) return;
        isApplying = true;
        try
        {
            // Заголовок формы
            Text = LocalizationManager.L("AppTitle");

        // ToS
        if (lblTos != null && !lblTos.IsDisposed)
            lblTos.Text = LocalizationManager.L("TosWarning");

        // Подписи
        if (lblSearch != null && !lblSearch.IsDisposed)
            lblSearch.Text = LocalizationManager.L("SearchLabel");
        if (lblTheme != null && !lblTheme.IsDisposed)
            lblTheme.Text = LocalizationManager.L("ThemeLabel");
        if (lblLanguage != null && !lblLanguage.IsDisposed)
            lblLanguage.Text = LocalizationManager.L("LanguageLabel");
        if (lblManual != null && !lblManual.IsDisposed)
            lblManual.Text = LocalizationManager.L("ManualLabel");
        if (lblLog != null && !lblLog.IsDisposed)
            lblLog.Text = LocalizationManager.L("LogLabel");

        // ComboBox тем
        if (cboTheme != null && !cboTheme.IsDisposed)
        {
            cboTheme.Items.Clear();
            cboTheme.Items.Add(LocalizationManager.L("ThemeAuto"));
            cboTheme.Items.Add(LocalizationManager.L("ThemeLight"));
            cboTheme.Items.Add(LocalizationManager.L("ThemeDark"));
            cboTheme.SelectedIndex = (int)ThemeManager.Current;
        }

        // ComboBox языков
        if (cboLanguage != null && !cboLanguage.IsDisposed)
        {
            cboLanguage.Items.Clear();
            cboLanguage.Items.Add(LocalizationManager.L("LangRussian"));
            cboLanguage.Items.Add(LocalizationManager.L("LangEnglish"));
            cboLanguage.SelectedIndex = (int)LocalizationManager.Current;
        }

        // Кнопки
        if (btnRun != null && !btnRun.IsDisposed) btnRun.Text = LocalizationManager.L("BtnRun");
        if (btnStop != null && !btnStop.IsDisposed) btnStop.Text = LocalizationManager.L("BtnStop");
        if (btnRefresh != null && !btnRefresh.IsDisposed) btnRefresh.Text = LocalizationManager.L("BtnRefresh");
        if (btnManual != null && !btnManual.IsDisposed) btnManual.Text = LocalizationManager.L("BtnManualRun");
        if (btnStopManual != null && !btnStopManual.IsDisposed) btnStopManual.Text = LocalizationManager.L("BtnManualStop");

        // Колонки ListView
        if (gameList != null && !gameList.IsDisposed && gameList.Columns.Count >= 4)
        {
            gameList.Columns[0].Text = LocalizationManager.L("ColumnGame");
            gameList.Columns[1].Text = LocalizationManager.L("ColumnExecutable");
            gameList.Columns[2].Text = LocalizationManager.L("ColumnType");
            gameList.Columns[3].Text = LocalizationManager.L("ColumnStatus");
        }

        // Статус
        if (lblStatus != null && !lblStatus.IsDisposed)
            lblStatus.Text = LocalizationManager.L("StatusReady");

        // Перезаполнить список, чтобы обновить статусы/имена
        PopulateListSafe(searchBox?.Text ?? "");
        Invalidate();
        Refresh();
        }
        finally
        {
            isApplying = false;
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General) return;
        if (ThemeManager.Current != AppTheme.Auto) return;
        BeginInvoke(new Action(ApplyTheme));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        foreach (var kvp in runningByPid.ToList())
        {
            try { if (!kvp.Value.HasExited) kvp.Value.Kill(); } catch { }
            kvp.Value.Dispose();
        }
        runningByPid.Clear();
        runningByName.Clear();
        base.OnFormClosing(e);
    }

    private void Log(string msg)
    {
        try
        {
            if (logList.InvokeRequired) { logList.Invoke(new Action<string>(Log), msg); return; }
            if (logList.IsDisposed) return;
            logList.Items.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
            logList.TopIndex = logList.Items.Count - 1;
        }
        catch { }
    }

    private async Task LoadDetectableGamesAsync()
    {
        try
        {
            List<DetectableGame> games;

            if (File.Exists(detectableJsonPath) && new FileInfo(detectableJsonPath).Length > 0 && !gamesLoaded)
            {
                try
                {
                    var json = File.ReadAllText(detectableJsonPath);
                    games = JsonSerializer.Deserialize<List<DetectableGame>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
                    // Убираем записи с null/пустым именем — они ломают ExeName и отображение.
                    games = games.Where(g => !string.IsNullOrWhiteSpace(g?.Name)).ToList();
                    // Кэш загружается молча — без спама в лог при каждом запуске.
                }
                catch (Exception ex)
                {
                    Log(LocalizationManager.L("MsgCacheBad", ex.Message));
                    Log(LocalizationManager.L("MsgCacheStack", ex.StackTrace));
                    games = await FetchFromNetworkAsync();
                }
            }
            else
            {
                games = await FetchFromNetworkAsync();
            }

            gamesLoaded = true;
            allGames = games;
            PopulateListSafe("");
        }
        catch (Exception ex)
        {
            Log(LocalizationManager.L("MsgErrorLoad", ex.Message));
            Log(LocalizationManager.L("MsgErrorLoadStack", ex.StackTrace));
            allGames = BuiltInGames();
            PopulateListSafe("");
        }
    }

    private async Task<List<DetectableGame>> FetchFromNetworkAsync()
    {
        try
        {
            Log(LocalizationManager.L("MsgLoadingNetwork"));
            var json = await httpClient.GetStringAsync(DiscordApiUrl);
            var games = JsonSerializer.Deserialize<List<DetectableGame>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();

            try { File.WriteAllText(detectableJsonPath, json); } catch { }
            Log(LocalizationManager.L("MsgLoadedNetwork", games.Count, detectableJsonPath));
            return games;
        }
        catch (Exception ex)
        {
            Log(LocalizationManager.L("MsgNetworkUnavailable", ex.Message));
            return BuiltInGames();
        }
    }

    private static List<DetectableGame> BuiltInGames() => new()
    {
        new DetectableGame
        {
            Name = "Minecraft",
            Executables = new[]
            {
                new ExecutableInfo { Name = ">java", Os = "win32" },
                new ExecutableInfo { Name = ">javaw.exe", Os = "win32" },
                new ExecutableInfo { Name = "content/minecraft.exe", Os = "win32" },
                new ExecutableInfo { Name = "minecraft.windows.exe", Os = "win32" },
                new ExecutableInfo { Name = "minecraft/runtime/jre-x64/1.8.0_25/bin/javaw.exe", Os = "win32" }
            }
        },
        new DetectableGame { Name = "Minecraft: Java Edition", Executables = Array.Empty<ExecutableInfo>() },
        new DetectableGame { Name = "Minecraft Preview", Executables = Array.Empty<ExecutableInfo>() },
        new DetectableGame { Name = "Minecraft: Java & Bedrock Edition", Executables = Array.Empty<ExecutableInfo>() },
        new DetectableGame
        {
            Name = "Minecraft Dungeons",
            Executables = new[] { new ExecutableInfo { Name = "win64/dungeons-win64-shipping.exe", Os = "win32" } }
        },
        new DetectableGame
        {
            Name = "MINECRAFT: Legends",
            Executables = new[] { new ExecutableInfo { Name = "minecraftlegends/minecraftlegends.windows.exe", Os = "win32" } }
        },
        new DetectableGame
        {
            Name = "Minecraft: Story Mode - Season Two",
            Executables = new[] { new ExecutableInfo { Name = "minecraft story mode - season two/minecraft2.exe", Os = "win32" } }
        },
        new DetectableGame
        {
            Name = "Minecraft: Story Mode",
            Executables = new[] { new ExecutableInfo { Name = "minecraft story mode - a telltale game series/minecraftstorymode.exe", Os = "win32" } }
        },
        new DetectableGame { Name = "Minecraft Dungeons II", Executables = Array.Empty<ExecutableInfo>() },
        new DetectableGame { Name = "Minecraft: Story Mode - A Telltale Games Series: Season Pass Disc", Executables = Array.Empty<ExecutableInfo>() },
        new DetectableGame { Name = "Minecraft: Story Mode Season Two - Episode 1: Hero in Residence", Executables = Array.Empty<ExecutableInfo>() },
        new DetectableGame { Name = "Among Us", Executables = new[] { new ExecutableInfo { Name = "Among Us.exe", Os = "win32" } } },
        new DetectableGame { Name = "Roblox", Executables = new[] { new ExecutableInfo { Name = "RobloxPlayerBeta.exe", Os = "win32" } } },
        new DetectableGame { Name = "Counter-Strike 2", Executables = new[] { new ExecutableInfo { Name = "cs2.exe", Os = "win32" } }, Type = "steam", AppId = "730" },
        new DetectableGame { Name = "Dota 2", Executables = new[] { new ExecutableInfo { Name = "dota2.exe", Os = "win32" } }, Type = "steam", AppId = "570" },
        new DetectableGame { Name = "Apex Legends", Executables = new[] { new ExecutableInfo { Name = "r5apex.exe", Os = "win32" } }, Type = "steam", AppId = "1172470" },
        new DetectableGame { Name = "PUBG", Executables = new[] { new ExecutableInfo { Name = "TslGame.exe", Os = "win32" } }, Type = "steam", AppId = "578080" },
        new DetectableGame { Name = "Rust", Executables = new[] { new ExecutableInfo { Name = "RustClient.exe", Os = "win32" } }, Type = "steam", AppId = "252490" },
        new DetectableGame { Name = "Valorant", Executables = new[] { new ExecutableInfo { Name = "VALORANT.exe", Os = "win32" } } },
        new DetectableGame { Name = "League of Legends", Executables = new[] { new ExecutableInfo { Name = "LeagueClient.exe", Os = "win32" } } },
        new DetectableGame { Name = "Fortnite", Executables = new[] { new ExecutableInfo { Name = "FortniteClient-Win64-Shipping.exe", Os = "win32" } } },
        new DetectableGame { Name = "Cyberpunk 2077", Executables = new[] { new ExecutableInfo { Name = "Cyberpunk2077.exe", Os = "win32" } }, Type = "steam", AppId = "1091500" },
        new DetectableGame { Name = "Elden Ring", Executables = new[] { new ExecutableInfo { Name = "eldenring.exe", Os = "win32" } }, Type = "steam", AppId = "1245620" },
        new DetectableGame { Name = "Genshin Impact", Executables = new[] { new ExecutableInfo { Name = "GenshinImpact.exe", Os = "win32" } } },
        new DetectableGame { Name = "The Sims 4", Executables = new[] { new ExecutableInfo { Name = "TS4.exe", Os = "win32" } }, Type = "steam", AppId = "1222670" },
    };

    private void PopulateListSafe(string filter)
    {
        if (gameList.IsDisposed) return;
        if (gameList.InvokeRequired) { gameList.Invoke(new Action<string>(PopulateListSafe), filter); return; }
        PopulateList(filter);
    }

    private void PopulateList(string filter)
    {
        if (gameList.IsDisposed) return;
        gameList.BeginUpdate();
        try
        {
            gameList.Items.Clear();
            var term = filter.ToLowerInvariant();
            foreach (var g in allGames.Where(g => string.IsNullOrEmpty(term) || g.DisplayName.ToLowerInvariant().Contains(term)))
            {
                var status = runningByName.ContainsKey(g.ExeName) ? "Running" : "-";
                var item = new ListViewItem(new[] { g.DisplayName, g.ExeName, g.IsSteam ? "Steam" : "-", status }) { Tag = g };
                gameList.Items.Add(item);
            }
            if (gameList.Items.Count > 0 && gameList.SelectedItems.Count == 0)
                gameList.Items[0].Selected = true;
        }
        finally
        {
            gameList.EndUpdate();
        }
        UpdateStopButtonSafe();
    }

    private void UpdateStatusColumnSafe()
    {
        if (gameList.IsDisposed) return;
        if (gameList.InvokeRequired) { gameList.Invoke(new Action(UpdateStatusColumnSafe)); return; }
        UpdateStatusColumn();
    }

    private void UpdateStatusColumn()
    {
        if (gameList.IsDisposed) return;
        foreach (ListViewItem item in gameList.Items)
        {
            if (item.Tag is DetectableGame g)
            {
                item.SubItems[3].Text = runningByName.ContainsKey(g.ExeName) ? "Running" : "-";
            }
        }
    }

    private void UpdateStopButtonSafe()
    {
        if (btnStop.IsDisposed) return;
        if (btnStop.InvokeRequired) { btnStop.Invoke(new Action(UpdateStopButtonSafe)); return; }
        UpdateStopButton();
    }

    private DetectableGame? GetSelectedGame()
    {
        if (gameList.IsDisposed || gameList.SelectedItems.Count == 0) return null;
        return gameList.SelectedItems[0].Tag as DetectableGame;
    }

    private void UpdateStopButton()
    {
        var sel = GetSelectedGame();
        btnStop.Enabled = sel != null && runningByName.ContainsKey(sel!.ExeName);
    }

    private void RunSelected()
    {
        var game = GetSelectedGame();
        if (game == null) { Log(LocalizationManager.L("MsgNoGameSelected")); return; }
        RunGame(game);
    }

    private void RunManual()
    {
        var rawName = txtManualExe.Text.Trim();
        if (string.IsNullOrEmpty(rawName)) { Log(LocalizationManager.L("MsgEnterExeName")); return; }

        string exeToRun;
        bool known;

        // 1. ExeOverrides — известные имена (в т.ч. MinecraftLauncher.exe → minecraft.windows.exe)
        if (DetectableGame.TryGetOverride(rawName, out var overrideExe))
        {
            exeToRun = overrideExe;
            known = true;
        }
        // 2. Поиск в detectable.json — по имени игры или по имени исполняемого файла в записи
        else
        {
            var match = allGames.FirstOrDefault(g =>
                string.Equals(g.Name, rawName, StringComparison.OrdinalIgnoreCase) ||
                (g.Executables?.Any(e => e != null && string.Equals(e.Name, rawName, StringComparison.OrdinalIgnoreCase)) == true));
            if (match != null)
            {
                exeToRun = match.ExeName;
                known = true;
            }
            else
            {
                exeToRun = rawName;
                known = false;
            }
        }

        if (!known)
        {
            Log(LocalizationManager.L("MsgManualNotFound", rawName));
        }

        var game = new DetectableGame
        {
            Name = "Manual: " + rawName,
            Executables = new[] { new ExecutableInfo { Name = exeToRun, Os = "win32" } }
        };
        RunGame(game, manual: true);
    }

    private void StopSelected()
    {
        var game = GetSelectedGame();
        if (game == null) return;
        StopGameByName(game.ExeName);
    }

    private void StopManual()
    {
        var rawName = txtManualExe.Text.Trim();
        if (string.IsNullOrEmpty(rawName)) return;

        string exeToStop;
        if (DetectableGame.TryGetOverride(rawName, out var overrideExe))
        {
            exeToStop = overrideExe;
        }
        else
        {
            var match = allGames.FirstOrDefault(g =>
                string.Equals(g.Name, rawName, StringComparison.OrdinalIgnoreCase) ||
                (g.Executables?.Any(e => e != null && string.Equals(e.Name, rawName, StringComparison.OrdinalIgnoreCase)) == true));
            exeToStop = match != null ? match.ExeName : rawName;
        }

        StopGameByName(exeToStop);
    }

    private void RunGame(DetectableGame game, bool manual = false)
    {
        try
        {
            var exeName = game.ExeName;

            // Проверка: процесс с таким именем уже запущен в системе?
            if (ProcessAlreadyRunning(game.ExeNameNoExt))
            {
                Log(LocalizationManager.L("MsgAlreadyRunningSystem", exeName));
                UpdateStatusColumn();
                UpdateStopButton();
                return;
            }
            if (runningByName.ContainsKey(exeName))
            {
                Log(LocalizationManager.L("MsgAlreadyRunningApp", exeName));
                return;
            }

            Directory.CreateDirectory(gamesDir);

            string targetExe;
            string workingDir;

            if (game.IsSteam && !string.IsNullOrEmpty(game.AppId))
            {
                var steamApps = DetectSteamAppsDir();
                if (steamApps == null)
                {
                    Log(LocalizationManager.L("MsgSteamNotFound"));
                    return;
                }
                targetExe = Path.Combine(steamApps, "common", game.Name, exeName);
                workingDir = Path.Combine(steamApps, "common", game.Name);
                Directory.CreateDirectory(workingDir);
                CreateSteamAppManifest(steamApps, game.AppId, game.Name);
            }
            else
            {
                targetExe = Path.Combine(gamesDir, exeName);
                workingDir = gamesDir;
            }

            Log(LocalizationManager.L("MsgCopying", targetExe));
            File.Copy(exePath, targetExe, overwrite: true);

            Log(LocalizationManager.L("MsgStarting", exeName, targetExe));
            var psi = new ProcessStartInfo
            {
                FileName = targetExe,
                Arguments = FakeGameArg,
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                CreateNoWindow = false,
                WindowStyle = ProcessWindowStyle.Normal
            };

            var proc = Process.Start(psi);
            if (proc == null) { Log($"Не удалось запустить {targetExe}"); return; }

            runningByPid[proc.Id] = proc;
            runningByName[exeName] = proc;

            Log(LocalizationManager.L("MsgWaitingWindow", exeName, proc.Id));

            Task.Run(() => PositionWindowVisible(proc, game.DisplayName, exeName));

            Log(LocalizationManager.L("MsgStarted", game.DisplayName, exeName, proc.Id));
            UpdateStatusColumn();
            UpdateStopButton();

            if (manual)
            {
                btnStopManual.Enabled = true;
                btnManual.Enabled = false;
            }
        }
        catch (Exception ex)
        {
            Log(LocalizationManager.L("MsgErrorStart", game.DisplayName, ex.Message));
            Log(LocalizationManager.L("MsgStackTrace", ex.StackTrace));
        }
    }

    private bool ProcessAlreadyRunning(string exeNameNoExt)
    {
        try
        {
            return Process.GetProcessesByName(exeNameNoExt).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private void StopGameByName(string exeName)
    {
        if (!runningByName.TryGetValue(exeName, out var proc)) { Log(LocalizationManager.L("MsgNotRunningApp", exeName)); return; }
        StopProcess(proc, exeName);
    }

    private void StopProcess(Process proc, string label)
    {
        try
        {
            if (!proc.HasExited) proc.Kill();
            proc.WaitForExit(3000);
            runningByPid.Remove(proc.Id);
            runningByName.Remove(label);
            Log(LocalizationManager.L("MsgStopped", label, proc.Id));
        }
        catch (Exception ex)
        {
            Log(LocalizationManager.L("MsgErrorStop", label, ex.Message));
        }
        finally
        {
            proc.Dispose();
        }
        UpdateStatusColumn();
        UpdateStopButton();
        btnStopManual.Enabled = false;
        btnManual.Enabled = true;
    }

    private void PositionWindowVisible(Process proc, string gameName, string exeName)
    {
        IntPtr hWnd = IntPtr.Zero;
        for (int i = 0; i < 100; i++)
        {
            if (proc.HasExited) return;
            try { hWnd = proc.MainWindowHandle; } catch { }
            if (hWnd != IntPtr.Zero) break;
            Task.Delay(200).Wait();
        }

        if (hWnd == IntPtr.Zero)
        {
            Log(LocalizationManager.L("MsgWindowNotFound", gameName, exeName));
            return;
        }

        try
        {
            // Делаем окно маленьким и видимым в углу экрана (Discord требует видимое окно)
            SetWindowPos(hWnd, IntPtr.Zero, 0, 0, 160, 90, 0x0004 | 0x0010); // SWP_NOZORDER | SWP_NOACTIVATE
            ShowWindow(hWnd, 5); // SW_SHOW
            Log(LocalizationManager.L("MsgWindowShown", gameName, exeName, hWnd.ToInt64()));
        }
        catch (Exception ex)
        {
            Log(LocalizationManager.L("MsgWindowShowFailed", gameName, ex.Message));
        }
    }

    private string? DetectSteamAppsDir()
    {
        var candidates = new[]
        {
            @"C:\Program Files (x86)\Steam\steamapps",
            @"C:\Program Files\Steam\steamapps",
            @"C:\Program Files (x86)\Steam\SteamApps",
        };
        foreach (var c in candidates)
        {
            if (Directory.Exists(c)) return c;
        }
        return null;
    }

    private void CreateSteamAppManifest(string steamApps, string appId, string gameName)
    {
        var manifestPath = Path.Combine(steamApps, $"appmanifest_{appId}.acf");
        if (File.Exists(manifestPath)) return;

        var acf = $$"""
            "AppState"
            {
                "appid" "{{appId}}"
                "name" "{{gameName}}"
                "installed" "1"
                "StateFlags" "4"
            }
            """;
        try
        {
            File.WriteAllText(manifestPath, acf);
            Log(LocalizationManager.L("MsgCreatedManifest", manifestPath));
        }
        catch (Exception ex)
        {
            Log(LocalizationManager.L("MsgCreateManifestFailed", ex.Message));
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private class ListViewItemComparer : System.Collections.IComparer
    {
        private readonly int col;
        public ListViewItemComparer(int column) => col = column;
        public int Compare(object? x, object? y)
        {
            if (x is not ListViewItem lx || y is not ListViewItem ly) return 0;
            return string.Compare(lx.SubItems[col].Text, ly.SubItems[col].Text, StringComparison.OrdinalIgnoreCase);
        }
    }
}

public class FakeGameForm : Form
{
    public FakeGameForm(string processName)
    {
        Text = processName;
        Size = new Size(160, 90);
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        Location = new Point(0, 0);
        var lbl = new Label { Text = processName, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
        Controls.Add(lbl);
    }
}

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length > 0 && args.Contains("--fakegame"))
        {
            Application.EnableVisualStyles();
            var procName = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "unknown");
            Application.Run(new FakeGameForm(procName));
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
