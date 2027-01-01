<div align="center">

<img src="docs/assets/logo.png" width="84" alt="Логотип NagMe" />

# NagMe

[English](README.md) · **Русский**

Лёгкий виджет списка дел и настойчивых напоминаний для рабочего стола Windows 11.

[![Platform](https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows11)](https://github.com/Sirendil/NagMe)
[![Framework](https://img.shields.io/badge/.NET%2011-WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![Build & Test](https://github.com/Sirendil/NagMe/actions/workflows/build.yml/badge.svg)](https://github.com/Sirendil/NagMe/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/Sirendil/NagMe?style=flat-square&color=2EA44F)](https://github.com/Sirendil/NagMe/releases/latest)
[![License](https://img.shields.io/github/license/Sirendil/NagMe?style=flat-square)](LICENSE)

<img src="docs/screenshots/main-russian.png" alt="NagMe — русский интерфейс в стилях Fluent 2 и Parchment Craftbook" />

</div>

## Возможности

- **Гибкие режимы окна:** закрепление на рабочем столе, плавающее окно, поверх всех окон, блокировка позиции, компактный режим и почти прозрачный режим (до 0%) с проявлением при наведении, автозапуск и горячая клавиша (`Ctrl + Win + Alt + Space`).
- **Задачи и иерархия:** до 2 уровней подзадач с плавной анимацией раскрытия, перетаскивание (drag-and-drop), цветовые метки, пометка важности и разворачивание заметок по клику.
- **Настойчивые напоминания:** однократные, интервальные и комбинированные будильники, объединение пропущенных сигналов, откладывание, встроенные или свои звуки и тихий режим.
- **Планирование:** календарь в шапке, задачи на будущие даты, повторы (ежедневно, по дням недели, ежемесячно, ежегодно) с шаблонами подзадач, поиск в отложенных делах, архив и автоперенос.
- **Скины и оформление:** стандартный **Fluent 2** и 5 тем (**Parchment Craftbook**, **Sakura Craftbook**, **Mint Breeze Craftbook**, **Lavender Cloud Craftbook**, **Starlight Night**), свои скины и загрузка JSON по URL, фоновая картинка, выбор шрифта и размера.
- **Единый стиль Fluent 2:** меню в трее, контекстное меню, календарь, подсказки и списки в одном стиле с выбранным скином.
- **Русский и английский:** автоматический выбор по региону системы (Россия → русский, иначе английский) и переключение на лету в настройках.
- **Локальные данные:** работа полностью офлайн, хранение в JSON с выбором папки и экспортом/импортом резервных копий.

## Скриншоты

<details>
<summary><b>Показать все скриншоты</b> (скины, заметки, компактный режим, вкладки, редактор, настройки и меню)</summary>

<p align="center">
  <img src="docs/screenshots/hero-skins.png" alt="Три скина: Fluent 2 Dark, Parchment Craftbook Light, Starlight Night" /><br/>
  <img src="docs/screenshots/main-fluent-dark.png" alt="Раскрытие заметки и строка быстрого добавления подзадачи" /><br/>
  <img src="docs/screenshots/skins-craftbook-variants.png" alt="Пастельные варианты Craftbook" /><br/>
  <img src="docs/screenshots/compact-and-popups.png" alt="Компактный режим, календарь Fluent 2 и палитра цветов" /><br/>
  <img src="docs/screenshots/tabs-overview.png" alt="Вкладки План, Отложенные и Архив" /><br/>
  <img src="docs/screenshots/editor-and-alarm.png" alt="Редактор задачи и всплывающее окно будильника" /><br/>
  <img src="docs/screenshots/settings-all-tabs.png" alt="Все 4 вкладки настроек" /><br/>
  <img src="docs/screenshots/menus-fluent2.png" alt="Контекстное меню и Fluent 2 меню в трее" />
</p>

</details>

## Скачать

Актуальную сборку для Windows можно скачать в разделе **[Releases](https://github.com/Sirendil/NagMe/releases/latest)**:

- **`NagMe-v1.0.0-win-x64-portable.zip`** — автономная сборка, не требует установки .NET.
- **`NagMe-v1.0.0-win-x64-slim.zip`** — облегчённая сборка (нужен .NET 11 Desktop Runtime).

Распакуйте архив и запустите `NagMe.exe`. Данные от прежнего названия (*Napominalka*) переносятся автоматически при первом запуске.

## Свои скины

Откройте **Настройки → Скины → Загрузить из сети...** и вставьте ссылку на JSON-файл скина.
Пример формата: [`docs/examples/retro-sunset-skin.json`](docs/examples/retro-sunset-skin.json).

## Сборка из исходников

```powershell
dotnet build NagMe.sln -c Release
dotnet run --project tests\NagMe.Tests -c Debug
.\src\NagMe.App\bin\Release\net11.0-windows\NagMe.exe
```

## Лицензия

Проект распространяется по лицензии [MIT](LICENSE). История версий — в [CHANGELOG.md](CHANGELOG.md).
