# ZAPRET Control

Графическая оболочка для [zapret от Flowseal](https://github.com/Flowseal/zapret-discord-youtube) на Windows — удобное управление обходом блокировок Discord, YouTube и других сайтов.

![ZAPRET Control](docs/logo.png)

## Что это

ZAPRET Control — это WPF-приложение, которое управляет движком zapret: запускает и останавливает обход, ставит службу в автозапуск, помогает подобрать стратегию и проверить конфигурацию. Собственного движка обхода внутри нет — используется проверенная сборка [Flowseal](https://github.com/Flowseal/zapret-discord-youtube).

## Возможности

- Установка, переустановка и удаление службы zapret
- Запуск и остановка обхода, выбор стратегии из `.bat`-файлов
- Game Filter (TCP/UDP) и IPSet Filter
- Замена активных fakes, обновление IPSet и hosts
- Диагностика конфликтов и тесты окружения
- Проверка обновлений и версии
- Темы оформления: готовые и свои цвета
- Анимации: снег, Новый год, Хэллоуин, дождь

## Требования

- Windows 10 или 11 (64-бит)
- .NET Framework 4.8 (в Windows 10/11 уже есть)
- Права администратора для работы со службой

## Сборка

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Готовый файл появится в `dist\ZAPRETControl.exe`. Компилятор — `csc.exe` из .NET Framework, дополнительные SDK не нужны.

## Структура

```
src/            исходники (C#, XAML)
src/assets/     картинки для анимаций
app.ico         иконка приложения
app.manifest    манифест (UAC, DPI)
build.ps1       сборка одним скриптом
```

## Как это работает

1. Приложение работает с папкой zapret, внутри которой лежат `winws2.exe`, стратегии `general*.bat`, списки и драйвер WinDivert.
2. Выбранная стратегия запускается либо напрямую, либо через службу Windows.
3. Диагностика проверяет типичные проблемы: права, конфликты служб, пути с кириллицей, состояние WinDivert.

Файлы zapret берутся из сборки Flowseal и не изменяются.

## Безопасность и антивирусы

- Приложение не содержит рекламы, телеметрии и сетевых запросов, кроме проверки обновлений.
- WinDivert (`WinDivert.dll`, `WinDivert64.sys`) — легитимный драйвер перехвата трафика. Некоторые антивирусы помечают его как RiskTool/PUA: это ложное срабатывание.
- Скачивайте сборки только из официальных источников.

## Благодарности

- [bol-van/zapret](https://github.com/bol-van/zapret) — оригинальный zapret
- [Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) — сборка zapret для Windows
- [basil00/WinDivert](https://github.com/basil00/WinDivert) — драйвер перехвата трафика

## Лицензия

[MIT](LICENSE)
