# Discord Game Detector

[English version: README.md](README.md)

Утилита для Discord, которая запускает «фейковые» процессы игр, чтобы Discord показывал статус **«Играет в …»** (Game Activity) в профиле без установки самих игр.

## Зачем это нужно

Иногда хочется, чтобы в Discord отображался статус игры, но саму игру устанавливать не хочется или она недоступна. Программа копирует свою же копию под именем целевого процесса и запускает его — Discord видит процесс и подтягивает статус и иконку из своего списка detectable-игр.

## Что внутри

- Загружает список detectable-игр с Discord API (`https://discord.com/api/applications/detectable`) и кэширует его в `detectable.json`.
- Ищет игру по имени, запускает процесс с аргументом `--fakegame`.
- Окно фейк-процесса размером 160×90 в углу экрана — Discord требует видимое окно для детекта.
- Кнопки Run / Stop для игр из списка, ручной ввод любого имени процесса (Manual Mode), лог этапов запуска [1/4]…[4/4].
- Поддержка всех версий Minecraft (Java Edition, Bedrock, Dungeons, Legends, Story Mode, Preview и др.) с правильными именами исполняемых файлов из списка Discord.
- Steam-игры: копирует процесс в `steamapps/common/<игра>/` и создаёт `appmanifest_<appid>.acf`.

## Переключатель языка и темы

- **Язык:** Русский / English. Автоматически определяется по языку системы Windows, выбор сохраняется в `settings.json`.
- **Тема:** Авто / Светлая / Тёмная. В режиме «Авто» следует за оформлением Windows, выбор сохраняется в `settings.json`.

## Как пользоваться

1. Установите **.NET 8 Desktop Runtime** (ещё не установлен): https://dotnet.microsoft.com/download/dotnet/8.0
2. Запустите `DiscordGameDetector.exe`.
3. Найдите игру через поиск или введите имя процесса вручную в Manual Mode.
4. Нажмите **Run**. Чтобы остановить — **Stop**.
5. В Discord появится статус игры с иконкой.

## Ручной режим (Manual Mode)

Ручной режим позволяет запустить любое имя процесса, которого нет в списке detectable. Просто введите имя исполняемого файла (например, `minecraft.windows.exe`) и нажмите Run — программа скопирует себя под этим именем и запустит.

## Где хранятся данные

Все файлы программы лежат в `%LOCALAPPDATA%\DiscordGameDetector` (по умолчанию `C:\Users\<имя>\AppData\Local\DiscordGameDetector`):

- `DiscordGameDetector.exe` — сама программа
- `detectable.json` — кэш списка игр Discord
- `games\` — копии запускаемых процессов
- `settings.json` — выбор языка и темы
- `icon.ico` — иконка программы

Ярлык на рабочем столе опционален; его `WorkingDirectory` должен указывать на папку с программой.

## ⚠️ Предупреждение о ToS Discord

Программа **не патчит и не инжектит Discord** — она только запускает отдельные процессы с именами игр. Использование может нарушать Условия обслуживания Discord (ToS) и привести к блокировке аккаунта. Вы используете программу на свой страх и риск. Автор не несет ответственности за блокировки.

## Сборка из исходников

Требуется .NET 8 SDK.

```bash
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

Готовый `DiscordGameDetector.exe` окажется в `bin\Release\net8.0-windows\win-x64\publish\`.

## Лицензия

MIT License

Copyright (c) 2026 cropsyy
