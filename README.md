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
- Постеры, дополнительные обложки и задники (кадры, stills, обои, fan art); в параметрах плагина можно оставить только нужные типы, например головной и задник
- Дополнительные источники обложек как в Plex: TMDB, FanArt.tv, iTunes и MovieMania (каждый можно выключить)
- Сначала локализованные постеры КиноПоиска для языка метаданных Jellyfin. Если таких постеров нет, первыми загружаются локализованные постеры TMDB
- TMDB: поиск и постеры на языке метаданных библиотеки (`iso_639_1`)
- Длительность, студии, дата премьеры
- Актёры
- Для сериалов: статус, год окончания, названия и описания серий
- Трейлеры (только те, что лежат на ютубе - Jellyfin-Web не умеет играть трейлеры, лежащие на самом КиноПоиске)

После обновления плагина для уже добавленных фильмов выполните **Обновить метаданные → заменить все метаданные** и **Обновить изображения**, иначе Jellyfin оставит старый постер без задников.

Плагин будет пытаться найти в имени файла (для фильмов) или имени корневой папки (для сериалов) паттерн вида "kp-12345" или "kp12345", где число - id фильма на сайте КиноПоиск.

Если в журнале есть `Error in "TheMovieDb"` и `Connection refused (api.themoviedb.org:443)`, сервер Jellyfin не может достучаться до TMDB. Это отдельный плагин TheMovieDb; для КиноПоиска при необходимости укажите Proxy URL. Ошибка КиноПоиска `{"message":"Status code '-1' should be a three-digit positive integer"}` означает сбой на стороне `kinopoiskapiunofficial.tech`; плагин повторяет запрос и пробует запасной поиск. Если в журнале есть `HttpClient.Timeout`, запрос к API или картинке не успел завершиться; плагин повторяет запрос и не отбрасывает задник только из‑за таймаута проверки размера. При сканировании новой медиатеки проверки картинок ограничены шестью одновременными запросами, чтобы API КиноПоиска не ждал свободное соединение. Если в журнале есть `Received non-success result status code 404` и `StaffAllAsync`, у этой карточки на API нет списка актёров; название, описание и остальные поля КиноПоиска при этом сохраняются.

Возрастное ограничение с КиноПоиска показывается как `0+`, `6+`, `12+`, `18+` (не `age18+`). В web-клиенте доступна цветная пометка кружком (🟢/🟡/🔴 перед `N+`, в т.ч. в режиме списка) — переключатель «Цветная подсветка возрастного рейтинга». Jellyfin не рисует HTML в списках; если после старых версий плагина в списке или в фильтре «Возрастные категории» виден текст `<span…>`, установите актуальный плагин и для библиотеки выполните **Обновить метаданные → заменить все метаданные** (источник КиноПоиск).

## Сборка release и manifest

Версия берётся из верхней секции [CHANGELOG.md](CHANGELOG.md) (или параметр `-Version`).

```powershell
pwsh -File scripts/Build-PluginRelease.ps1
# manifest обновляется по умолчанию (отключить: -SkipManifestUpdate)
```

Создаются два архива для разных версий Jellyfin:

| Файл | Jellyfin | `targetAbi` |
|------|----------|-------------|
| `jellyfin-plugin-kinopoisk_<версия>.zip` | 10.10 – 11.x (net9.0) | `10.10.0` |
| `jellyfin-plugin-kinopoisk_<версия>-jf12.zip` | 12.x, в т.ч. 12.4 (net10.0) | `12.0.0.0` |

Скрипт сборки по умолчанию пишет MD5 собранных zip в `dist/manifest.json` (две записи на версию: `targetAbi` 12.x и 10.10). Jellyfin при установке оставляет только подходящие по `targetAbi` записи; при одинаковом `version` берётся **первая** — сначала `-jf12.zip`, затем обычный zip.

**Порядок релиза (чтобы установка из каталога не падала):**

1. `pwsh -File scripts/Build-PluginRelease.ps1 -NoPause`
2. Загрузить **оба** файла из `dist/kinopoisk/` в GitHub Release (тег, например `10.10.8`).
3. Если zip уже заливали вручную и MD5 другие:  
   `pwsh -File scripts/Build-PluginRelease.ps1 -SkipBuild -SyncChecksumsFromRelease -Version 10.10.8.0 -NoPause`
4. Проверка: `pwsh -File scripts/Verify-ManifestChecksums.ps1 -PluginVersion 10.10.8.0`
5. Push `dist/manifest.json` в ветку `dev`, обновить каталог плагинов в Jellyfin.
6. В каталоге должна появиться **новая** версия (Jellyfin не обновляет плагин, если номер версии не изменился).

| Jellyfin на сервере | Скачивается |
|---------------------|-------------|
| 10.10 – 11.x | `jellyfin-plugin-kinopoisk_<версия>.zip` (`targetAbi` **10.10.0**) |
| 12.0 и выше | `jellyfin-plugin-kinopoisk_<версия>-jf12.zip` (`targetAbi` **12.0.0.0**) |

Параметры: `-Version`, `-SkipManifestUpdate`, `-SyncChecksumsFromRelease`, `-VerifyPublishedRelease`, `-SkipBuild`, `-TargetAbi`, `-TargetAbiJellyfin12`, `-ReleaseTag`, `-Repository`, `-SourceUrl`, `-Changelog`, `-Configuration`, `-NoPause`.

В параметрах плагина можно указать **Proxy URL** (`http://` или `https://`) и отдельно включить прокси для КиноПоиска, TMDB, FanArt.tv, iTunes и MovieMania. Там же выбираются типы изображений (головной, задник, эскиз, баннер) и дополнительные источники обложек. Если в журнале `Connection refused` к `api.themoviedb.org`, включите прокси для TMDB или откройте серверу доступ к TMDB. В окне поиска изображений под каждой картинкой показывается размер в пикселях. Плагин скачивает картинки с хостов КиноПоиска, Яндекса и включённых дополнительных каталогов.

На Linux/WSL: `scripts/build-release.sh` (те же параметры, что у `Build-PluginRelease.ps1`).

## Поддержать автора

- [CloudTips](https://pay.cloudtips.ru/p/0141a1b4)

![QR-код для доната](docs/qrCode.png)
