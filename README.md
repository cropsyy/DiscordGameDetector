# DiscordGameDetector

Имитатор запуска игр для Discord Game Activity. Запускает свою же копию под именем целевого процесса, чтобы Discord детектил игру в статусе "Играет в ...".

## Что делает

- Загружает список detectable-игр с `https://discord.com/api/applications/detectable` (кеш в `detectable.json` рядом с `.exe`).
- Копирует свой `.exe` в папку `games\` под именем целевого процесса (или в `steamapps/common/<игра>/` для Steam) и запускает с аргументом `--fakegame`.
- Окно фейк-процесса 160×90, видимое в углу экрана (Discord требует видимое окно).
- Кнопки Run/Stop для списка, Manual Mode для любого имени процесса, лог этапов [1/4]…[4/4].
- Поддерживает все версии Minecraft (Java Edition, Dungeons, Legends, Story Mode, Preview, Bedrock и др.) с соответствиями имён процессов из `detectable.json`.

## Требования

- Windows 10/11
- .NET 8 Runtime (если не self-contained)

## Сборка

```bash
dotnet publish -c Release -r win-x64 --self-contained false /p:PublishSingleFile=true
```

Итоговый `DiscordGameDetector.exe` — в `bin\Release\net8.0-windows\win-x64\publish\`.

## Установка

1. Положите `DiscordGameDetector.exe` в `C:\Users\<you>\AppData\Local\DiscordGameDetector\`.
2. `detectable.json`, `games\` и `settings.json` создаются рядом с `.exe` автоматически.
3. Ярлык на рабочем столе (опционально) должен иметь `WorkingDirectory` = папку с `.exe`.

## Темы оформления

В UI есть переключатель "Тема: Авто / Светлая / Тёмная".

- **Авто** — подбирает тему из реестра Windows (`HKCU\...\Themes\Personalize`, `AppsUseLightTheme`) и переключается при смене темы в системе.
- **Светлая** / **Тёмная** — фиксированная тема независимо от системы.

Выбор сохраняется в `settings.json` рядом с `.exe`.

## ⚠️ Предупреждение о ToS Discord

Проект **не патчит и не инжектит Discord** — он только запускает фейк-процессы с именами игр. Использование может нарушать Условия обслуживания Discord (ToS) и привести к блокировке аккаунта. Используйте на свой страх и риск. Автор не несет ответственности за блокировки.

## Лицензия

MIT
