# Разработка ИИ-агентов: домашние задания

Домашние задания курса OTUS «Разработка ИИ-агентов». Все они развивают один проект: агента, который помогает проводить ревью pull request'ов в Azure DevOps для кода на C#.

| № | Задание | Статус |
|---|---|---|
| 1 | [Проектирование архитектуры агента](docs/homeworks/01-architecture/README.md) | принято |
| 2 | [Инструменты агента](docs/homeworks/02-tool/README.md) | в работе |
| 3 | Подключение контекста и streaming | – |
| 4 | Память агента | – |
| 5 | Логика выполнения агента | – |
| 6 | Контроль качества агента | – |

## Устройство репозитория

```text
OtusAiAgents.slnx             решение: открывается в Visual Studio, Rider и VS Code
├── docs/
│   ├── homeworks/            описание каждой домашки
│   └── training-prs.md       учебные PR со спрятанными ошибками и ответы к ним
├── src/PrReviewAgent/        агент, каждая домашка добавляет к нему новую часть
│   ├── Agents/               цикл Reason → Act → Observe
│   ├── Tools/                инструменты: код и JSON-схема каждого в своей папке
│   ├── Skills/               навыки: инструкции (SOP) для модели
│   ├── Models/               языковые модели
│   ├── PullRequests/         откуда берутся PR: сейчас GitHub
│   ├── Http/                 повторы при сбоях
│   ├── Configuration/        настройки из переменных среды
│   └── Common/               общее
└── tests/PrReviewAgent.Tests/   тесты, папки повторяют src
```

## Команды

Запуск агента, нужен ключ OpenRouter ([подробности](docs/homeworks/02-tool/README.md#как-запустить)):

```powershell
dotnet run --project src/PrReviewAgent -- "Посмотри PR 1"
```

Тесты, ключ и сеть не нужны:

```powershell
dotnet test
```
