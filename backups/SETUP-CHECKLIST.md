# SETUP — быстрый чек-лист (новый сотрудник)

Полная версия с объяснениями: [SETUP.md](SETUP.md). Пункты — строго по порядку.

1. Склонируй репозиторий и открой папку проекта.
2. `winget install Microsoft.DotNet.SDK.11 Microsoft.OpenJDK.17` (если ещё нет) → `dotnet --version` печатает 11.x
3. `winget install AllureCommandLine` — нужен только для HTML-отчётов (`/test-report`)
4. Один раз: `infisical login` (аккаунт команды, ссылка/домен — в SETUP §4)
5. `./Scripts/sync-secrets.ps1` — проверка: вывод «loaded 5 required keys», ничего не сохраняется на диск
6. `./Scripts/install-playwright.ps1` — разово (Chromium для UI-тестов)
7. `dotnet build Gredja.slnx` — сборка без ошибок
8. Зарегистрируй автозагрузку Slack-пайплайна — команда `Register-ScheduledTask` из SETUP §3.2 (путь к клону подставь свой)
9. Открой проект в MiMoCode → `/nightly-check` — однострочный вердикт = GitHub-токен и CI живы
10. Каждое начало работы — ритуал «Старт сессии» (SETUP, шаг 7): sync-secrets → `/nightly-check` → `start-slack-inbox.ps1`

**Если упёрся:** UI-тесты без `.auth/github-ui-state.json` не ходят (файл не в репо, обновление ручное — SETUP, раздел Auth) · что-то спросить у агента в MiMoCode → он отдаст точную команду из SETUP.
