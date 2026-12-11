# ZAPRET Control

Графическая оболочка для сборки [zapret от Flowseal](https://github.com/Flowseal/zapret-discord-youtube) на Windows.

![ZAPRET Control](docs/logo.png)

## О приложении

ZAPRET Control помогает управлять службой и стратегиями zapret: запускать и останавливать обход, устанавливать службу Windows, проверять соединение и диагностировать проблемы. Движок обхода не наш — в комплекте используется сборка Flowseal.

## Возможности

- Установка, запуск, остановка и удаление службы zapret
- Выбор стратегии вручную и автоподбор по доступности Discord, YouTube и Google
- Быстрая проверка Discord, YouTube, Google и общего UDP-маршрута (STUN)
- Диагностика причин, по которым обход не запускается
- Game Filter, IPSet Filter, YouTube WS и диагностика
- Автообновление приложения с GitHub Releases
- Темы и эффекты; анимация приостанавливается при свёрнутом окне

## Требования

- Windows 10/11, 64-бит
- .NET Framework 4.8
- Права администратора для управления службой

## Сборка из исходников

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Сборка использует `csc.exe` из .NET Framework. Готовый файл появляется в `dist\ZAPRETControl.exe`.

## Установка готового архива

1. Распакуйте ZIP целиком в папку без кириллицы, например `C:\zapret-control`.
2. Запустите `ZAPRETControl.exe` или `Start.bat` от имени администратора.
3. Нажмите «Установить службу» или «Автоподбор».

## Важно

- Файлы zapret в комплекте взяты из сборки Flowseal и не изменяются приложением.
- Если Windows SmartScreen предупреждает о неподписанном приложении, проверьте источник архива перед запуском.
- WinDivert — драйвер, необходимый для работы zapret; некоторые антивирусы могут помечать его как RiskTool/PUA.
- UDP-проверка — общий STUN-тест, а не проверка конкретной голосовой сессии Discord.

## Источники и лицензии

- Приложение: [MIT](LICENSE)
- Сборка zapret: [Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube)
- Оригинальный проект zapret: [bol-van/zapret](https://github.com/bol-van/zapret)
- WinDivert распространяется по LGPL
