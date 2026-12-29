# Changelog

## [10.10.12.0]

- TMDB ищется по русскому названию и сначала отдаёт постеры с языком `ru`
- Русские обложки TMDB больше не отсекаются лимитом первых 15 картинок общего списка

## [10.10.11.0]

- Поиск по названию повторяется, если API КиноПоиска отвечает ошибкой `Status code '-1'`
- Если `/search-by-keyword` недоступен, плагин ищет фильм через `/api/v2.2/films?keyword=`
- Сбой поиска больше не обрывает обновление метаданных файла

## [10.10.10.0]

- Постер КиноПоиска больше не отбрасывается, если проверка URL не удалась; есть запасная ссылка по id фильма
- Повтор запросов API при лимите и временных ошибках, как в плагине Plex
- Дополнительные источники обложек: TMDB, FanArt.tv, iTunes, MovieMania — включаются в параметрах плагина

## [10.10.9.0]

- Загрузка изображений только с хостов КиноПоиска и Яндекса, без внутренних адресов и произвольных редиректов
- Прокси только по HTTP(S); трейлеры только с YouTube; внешние ссылки только для числового id
- В журнале API больше не пишется полное тело ответа; ключ API убран из тестовых кассет

## [10.10.8.0]

- В параметрах плагина можно выбрать типы загружаемых изображений (головной, задник, эскиз, баннер)
- В окне поиска изображений под карточкой показывается размер в пикселях (`ширина x высота`)

## [10.10.7.0]

- Задники и фоновые кадры с КиноПоиска (`/frames`, stills, wallpaper, fan art)
- Дополнительные постеры и обложки (COVER как Banner)
- Длительность фильма/серии, студии и дата мировой премьеры
- Статус сериала и дата окончания
- Названия, описания и даты выхода серий

## [10.10.6.0]

- Возрастной рейтинг без HTML: в списках больше не показывается `<span…>`
- После обновления плагина HTML-рейтинги в библиотеке переписываются автоматически
- Номер версии увеличен, чтобы Jellyfin предложил обновление с 10.10.5.0

## [10.10.5.0]

- Совместимость с Jellyfin 12.4 (сборка net10.0, `targetAbi` 12.0.0.0) и серверов от 10.10 (net9.0)
- Настройка HTTP(S)-прокси для API и постеров
- Ссылка на донат в параметрах плагина
- Каталог обновлений: [manifest на ветке `dev`](https://raw.githubusercontent.com/MorfeiSYS/jellyfin-plugin-kinopoisk/dev/dist/manifest.json), [релизы MorfeiSYS](https://github.com/MorfeiSYS/jellyfin-plugin-kinopoisk/releases)
- Исправлены MD5 в manifest для архивов релиза `10.10.5` (должны совпадать с загруженными на GitHub zip); `Sync-ManifestChecksums.ps1`, синхронизация `-SyncChecksumsFromRelease` в `Build-PluginRelease.ps1` (manifest по умолчанию)
- Цветной возрастной рейтинг: маркер 🟢/🟡/🔴 + `N+` вместо HTML (корректно в списках Jellyfin)

## [10.10.4.0]

- Возрастной рейтинг: отображение `0+` / `6+` / `12+` / `18+` вместо `age18+`; цветовая подсветка в web (настройка в параметрах плагина)
- Скрипты локальной сборки `scripts/Build-PluginRelease.ps1` и обновления `dist/manifest.json`

## [10.10.3.0]

Исправлена совместимость с 10.10.*

## [10.10.2.0]

Исправлена совместимость с 10.11.(0-4)

## [10.10.1.0]

Реализован IExternalUrlProvider (ссылки на кинопоиск)

## [10.9.8.0]

Перенесён значимый код из форка уважаемого @VD42

## [10.9.7.0]

Fixed pluginId

## [10.9.6.0]

Added YANDEX_DISK video source

## [10.9.5.0]

Fix staff to person kind matcher (by @bsv798)

## [10.9.0.0]

new release

## [10.8.9.3]

new release

## [10.8.9.2]

new release

## [10.8.9.1]

new release

## [10.7.5.6]

Update to .NET 7

## [10.7.5.4]

Search fixed in case of null premiere date

## [10.7.5.3]

Results parsing fixes due to upstream service changes (api 2.2)

## [10.7.5.2]

Results parsing fixes due to upstream service changes

## [10.7.5.1]

Results parsing fixes

## [10.7.5.0]

Short: Huge improvement in auto-identifying of movies. Rus: Значительно улучшено авто-привязка фильмов при добавлении в медиатеку. Пытаюсь найти идентификатор кинопоиска по паттерну kp-12345 или kp12345 в имени файла/папки. Пытаюсь найти единственное совпадение на кинопоиске по имени + году. Пытаюсь перебрать все совпадения по имени + сравнение IMDB ID.

## [10.7.0.5]

Added trailers filtering: jellyfin-web can only play youtube trailers, not kinopoisk-hosted

## [10.7.0.4]

Added person info, person image, trailers fetching

## [10.7.0.3]

Don't provide empty poster Added kinopoisk hyperlink in people info

## [10.7.0.2]

Fixed rating parsing

## [10.7.0.1]

Fixed some actor professions parsing

## [10.7.0.0]

Jellyfin v10.7 compat

## [10.6.0.2]

fix NRE in person provider

## [10.6.0.1]

new release

## [10.6.0.0]

new release
