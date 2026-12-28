# jellyfin-plugin-kinopoisk

Fetches metadata from https://www.kinopoisk.ru/. This site is popular in the Russian-speaking community and contains almost no English-language information, so further description will be in Russian.

## Установка

Администрирование - Панель - Расширенное - Плагины - вкладка Репозитории — добавить адрес:

`https://raw.githubusercontent.com/MorfeiSYS/jellyfin-plugin-kinopoisk/dev/dist/manifest.json`

Релизы: [github.com/MorfeiSYS/jellyfin-plugin-kinopoisk/releases](https://github.com/MorfeiSYS/jellyfin-plugin-kinopoisk/releases).

После этого на вкладке Каталог найти "КиноПоиск" (раздел Метаданные) и установить.

Альтернатива для Emby - [luzmane/emby.kinopoisk.ru](https://github.com/luzmane/emby.kinopoisk.ru)

## Настройка

Параметры плагина искать в: Администрирование - Панель - Расширенное - Плагины - вкладка "Мои плагины" - КиноПоиск - "три точки" - Параметры

Если плагин не работает или работает плохо - попробуйте зарегистрировать (и указать в параметрах) свой собственный ApiToken (на сайте https://kinopoiskapiunofficial.tech). По-умолчанию прописан общий, ограничение порядка 10 запросов/сек - для общего ApiToken быстро заканчивается.

## Использование

Поддерживаются:
- Фильмы
- Сериалы

На данный момент грузятся:
- Рейтинг
- Описание
- Постеры и задники
- Актёры
- Трейлеры (только те, что лежат на ютубе - Jellyfin-Web не умеет играть трейлеры, лежащие на самом КиноПоиске)

Плагин будет пытаться найти в имени файла (для фильмов) или имени корневой папки (для сериалов) паттерн вида "kp-12345" или "kp12345", где число - id фильма на сайте КиноПоиск.

Возрастное ограничение с КиноПоиска показывается как `0+`, `6+`, `12+`, `18+` (не `age18+`). В web-клиенте доступна цветная пометка кружком (🟢/🟡/🔴 перед `N+`, в т.ч. в режиме списка) — переключатель «Цветная подсветка возрастного рейтинга». Jellyfin не рисует HTML в списках; если после старых версий плагина в списке или в фильтре «Возрастные категории» виден текст `<span…>`, установите актуальный плагин и для библиотеки выполните **Обновить метаданные → заменить все метаданные** (источник КиноПоиск).

## Сборка release и manifest

Версия берётся из верхней секции [CHANGELOG.md](CHANGELOG.md) (или параметр `-Version`).

```powershell
pwsh -File scripts/Build-PluginRelease.ps1 -UpdateManifest
```

Создаются два архива для разных версий Jellyfin:

| Файл | Jellyfin | `targetAbi` |
|------|----------|-------------|
| `jellyfin-plugin-kinopoisk_<версия>.zip` | 10.10 – 11.x (net9.0) | `10.10.0` |
| `jellyfin-plugin-kinopoisk_<версия>-jf12.zip` | 12.x, в т.ч. 12.4 (net10.0) | `12.0.0.0` |

При `-UpdateManifest` в `dist/manifest.json` для одной версии плагина добавляются **две** записи с общим `version`, но разными `targetAbi` и `sourceUrl`. Jellyfin при установке/обновлении оставляет только записи, у которых `targetAbi` не выше версии сервера; при нескольких подходящих записях с одинаковым `version` берётся **первая** в списке — поэтому в manifest сначала идёт сборка для 12.x (`-jf12.zip`), затем для &lt; 12 (обычный zip).

| Jellyfin на сервере | Скачивается |
|---------------------|-------------|
| 10.10 – 11.x | `jellyfin-plugin-kinopoisk_<версия>.zip` (`targetAbi` **10.10.0**) |
| 12.0 и выше | `jellyfin-plugin-kinopoisk_<версия>-jf12.zip` (`targetAbi` **12.0.0.0**) |

Параметры: `-Version`, `-TargetAbi`, `-TargetAbiJellyfin12`, `-ReleaseTag`, `-Repository`, `-SourceUrl`, `-Changelog`, `-Configuration`, `-NoPause`. По умолчанию `-Repository MorfeiSYS/jellyfin-plugin-kinopoisk`; тег GitHub Release для `10.10.5.0` — `10.10.5` (без префикса `v`).

В параметрах плагина можно указать **Proxy URL** для доступа к API через прокси.

На Linux/WSL: `scripts/build-release.sh -UpdateManifest`.

После сборки в релиз на GitHub нужно загружать **те же** файлы из `dist/kinopoisk/`, что использовались при `-UpdateManifest` — иначе Jellyfin откажется ставить плагин из‑за несовпадения `checksum` (MD5). Если zip в релизе уже заменили, выполните:

```powershell
pwsh -File scripts/Sync-ManifestChecksums.ps1 -PluginVersion 10.10.5.0
pwsh -File scripts/Verify-ManifestChecksums.ps1 -PluginVersion 10.10.5.0
```

и запушьте обновлённый `dist/manifest.json` в ветку `dev`.

## Поддержать автора

- [CloudTips](https://pay.cloudtips.ru/p/0141a1b4)
