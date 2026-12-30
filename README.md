# Napominalka

Лёгкий виджет списка дел и напоминаний для рабочего стола Windows 11.

![Platform](https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows11)
![Framework](https://img.shields.io/badge/.NET-WPF-512BD4?style=flat-square&logo=dotnet)
![Mode](https://img.shields.io/badge/Offline-Local%20Data-2EA44F?style=flat-square)

## Возможности

- Работа в режиме виджета рабочего стола или плавающего окна, иконка в трее и автозапуск.
- Список дел с иерархией подзадач и перетаскиванием (drag-and-drop).
- Выполненные задачи зачёркиваются и переносятся в архив по итогам дня, а незавершённые автоматически переходят на следующий день.
- Гибкие напоминания и будильники: по времени и с повторением до выполнения, со звуком и тихим режимом.
- Планирование на конкретные даты, регулярные задачи и отдельный список отложенных дел.
- Настраиваемый внешний вид в стиле Windows 11: светлая/тёмная тема, акцентный цвет и прозрачность.
- Локальное хранение данных с выбором папки и резервным копированием.

## Сборка и запуск

```powershell
dotnet build Napominalka.sln -c Release
dotnet run --project tests\Napominalka.Tests -c Debug
.\src\Napominalka.App\bin\Release\net11.0-windows\Napominalka.exe
```

## Синхронизация

```powershell
git pull
git add -A
git commit -m "Описание изменений"
git push
```

> Пользовательские задачи и настройки хранятся отдельно от кода — при необходимости папку данных можно выбрать в облачном хранилище.
