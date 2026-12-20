<div align="center">

<a href="https://github.com/karl-junhky/big-aura-gtx/releases/latest"><img src="docs/art/hero.jpg" width="100%" alt="big-aura: бесплатная сборка AURA для обычных и слабых ПК"></a>

<a href="https://github.com/karl-junhky/big-aura-gtx/releases/latest"><img src="docs/art/btn-download.png" width="330" alt="Скачать последнюю версию"></a> &nbsp; <a href="https://www.donationalerts.com/r/shhriff"><img src="docs/art/btn-support.png" width="330" alt="Ускорить обновления x2"></a>

<a href="https://www.donationalerts.com/r/shhriff"><img src="docs/art/heart.gif" width="90" alt="Пиксельное сердечко: поддержать проект"></a>

[Профили](#выбери-свой-профиль) · [Запуск](#запуск-за-3-шага) · [FPS](#сколько-fps) · [Кадры](#кадры-из-игры) · [Настройка](#настройка-под-себя) · [Поддержать](#вместе-быстрее)

</div>

**big-aura** запускает игру через AURA `v0.7.6` без трассировки лучей и выжимает максимум из карт на 4, 6 и 8 ГБ. Внутри лаунчер: он сам найдёт игру, перенесёт сохранения и подскажет профиль под твою видеокарту. Файлов игры в архиве нет, нужна своя копия.

## Выбери свой профиль

<img src="docs/art/profiles.jpg" width="100%" alt="Профили CleanFast, Turbo, Ghetto и Quality">

| Профиль | Для кого | Картинка | Толпа и трафик |
|---|---|---|---|
| **CleanFast** | 6 ГБ: GTX 1660, 1660 SUPER, RTX 2060 | `720p → 1080p`, дальние тени и мягкий свет, без белых искр на мокром асфальте ночью | `50%` |
| **Turbo** | 4–6 ГБ: GTX 1650, RX 570/580 | `720p → 1080p`, ближе прорисовка | `15%` |
| **Ghetto** | слабый ПК, FPS любой ценой | `367p → 1080p`, без теней от солнца и ламп | `10%` |
| **Quality** | 8 ГБ и больше: RTX 3060 Ti, RX 6700 | `1080p` натив, текстуры `medium` | `50%` |
| **RTX Laptop** | ноутбуки с RTX 4050 / 3050 / 2060, 6 ГБ | `720p → 1080p` через DLSS, свет и тени как в CleanFast | `35%` |
| **RTX Laptop Lite** | то же, если CleanFast упирается в процессор | `626p → 1080p` через DLSS, без света по сетке | `20%` |

> Ноутбук с RTX и FPS ниже 25? Скорее всего, упор в процессор, питание или ОЗУ, а не в видеокарту. Разбор и чек-лист для MSI и других: [docs/LAPTOP-RTX.md](docs/LAPTOP-RTX.md). Проверка ПК: `CHECK-MY-PC.cmd`, итог по логу: `SUMMARY-LAST-LOG.cmd`.

> Миссии лучше проходить на CleanFast. В Ghetto машин почти нет, а персонажи в катсценах могут пропадать.

## Запуск за 3 шага

1. **Скачай** `big-aura-v*-win64.zip` из [последнего релиза](https://github.com/karl-junhky/big-aura-gtx/releases/latest) и распакуй в любую папку.
2. **Открой `big-aura.exe`.** Мастер найдёт игру и сохранения (с бэкапом) и предложит профиль.
3. **Нажми «Играть».** Первый запуск долгий: собираются шейдеры. Можно заранее нажать «Прогреть шейдеры».

Уже стоит старая версия? Лаунчер сам предложит обновиться, сохранения останутся на месте. Проверить вручную: кнопка «Проверить обновления» слева внизу.

`F9` показывает FPS, `F10` открывает настройки, `F11` прячет баннер предупреждения.

<details>
<summary>Запуск без лаунчера, через .cmd</summary>

- `install.cmd`: консольный мастер, создаёт `PLAY.cmd` и ярлык
- `PLAY-6GB-CLEANFAST.cmd`, `PLAY-4-6GB-TURBO.cmd`, `PLAY-GHETTO-60FPS.cmd`, `PLAY-8GB-1080P.cmd`, `PLAY-RTX-LAPTOP.cmd`, `PLAY-RTX-LAPTOP-LITE.cmd`: сразу нужный профиль
- `PREPARE-SHADERS.cmd`: прогрев шейдеров
- `SETUP-PAGEFILE.cmd`: файл подкачки под 16 ГБ ОЗУ и меньше (запрос администратора, потом перезагрузка); то же есть кнопкой в «Опциях»

Мод `TrueKeys` в папке игры не затирается.

</details>

## Сколько FPS

<img src="docs/art/fps.jpg" width="100%" alt="16 FPS на самом первом запуске, 27–35 на CleanFast, 40–60 на Ghetto">

Замер Ghetto короткий, несколько минут игры. Стабильных 60 на GTX 1660 SUPER пока нет. На других видеокартах версия `1.0.5` не проверялась: пришли свой результат в [Issues](https://github.com/karl-junhky/big-aura-gtx/issues), это сильно помогает.

### Версия 1.0.5, по логам

**Стенд:** Ryzen 5 5600X · 32 GB RAM · GTX 1660 SUPER 6 GB (драйвер `621.47`, Win10), выход `1080p`. Считаются 5-секундные окна с игровым миром (`draws ≥ 500`), город.

| Профиль | Прогон | FPS (avg) | p10 – p90 | Max |
|---|---|---|---|---|
| **Ghetto** (`653×367 → 1080p`) | 19.12, 3 мин | **`40.1`** | `35.6 – 45.8` | `48.9` |
| **Ghetto** (`653×367 → 1080p`) | 19.12, 3 мин | **`42.6`** | `30.7 – 55.4` | `60.0` |
| **CleanFast** (`720p → 1080p`) | 19.12, 4 коротких прогона по 1–2 мин | **`29.3–34.5`** | `24.0 – 40.0` | `40.3` |
| **CleanFast** (`720p → 1080p`) | 18.12, 61 мин | **`29.3`** | `24.3 – 40.0` | `40.5` |
| **CleanFast** (`720p → 1080p`) | 18.12, 86 мин | **`27.0`** | `19.5 – 35.7` | `40.5` |

> Ghetto даёт примерно `+10` FPS к CleanFast, но пока только на коротких прогонах. Длинной сессии на Ghetto в логах нет. Потолок `40` на CleanFast — лимит кадра в профиле.

<details>
<summary>Первый запуск, сток и разгон (старые замеры по логам)</summary>

**Тестовый стенд:** Ryzen 5 5600X (6C/12T) · 32 GB RAM · GTX 1660 SUPER 6 GB (драйвер `621.47`, Win10, `1080p`). Все цифры взяты напрямую из игровых логов (`draws ≥ 500`, интервалы по 5 сек).

### Первый запуск

| Этап / лог | Сцена / настройки | FPS (avg) | Min / Max | Главная проблема |
|---|---|---|---|---|
| **Самый ранний запуск** (`13.12`) | Город, с включённым FG | **`16.4`** | `3.1` / `25.6` | `prep_ms avg 10.3 ms` (пики `31.7`), `VRAM 5652 / 4700 MB`, `no_room = 21 293` |

### Сток и разгон GPU после оптимизаций (`v0.7.6` + `BindShape` + `-ReflexOff` + `CleanFast`)

> Сравнение: **`16.4 → 30.5–35.7 FPS`** (почти **×2** по среднему FPS, `0` отказов выделения памяти и `0` фризов `≥ 100 ms`).

| Режим / прогон | Сцена / длительность | FPS (avg) | Диапазон / перцентили | Состояние CPU и VRAM |
|---|---|---|---|---|
| **Сток GPU (без разгона)** | Город (`CleanFast`, `720p → 1080p`) | **`23.6–25.0`** | `23–26 FPS` (`1% low: 11`) | Упор в сток-частоты GTX 1660S и лимитер `VRAM 4.6 / 5.0 GB` |
| **OC `+120/+600` (короткие прогоны)** | Город (`CardBudget 4850`, `Stream 1050`) | **`32.7–35.7`** | `28.0` – `40.0 FPS` | `prep_ms 6.5–8.6 ms`, `reflex = 0 ms`, `card_mb 4.3–4.4 GB`, **`no_room = 0`** |
| **OC `+120/+600` (длинная сессия)** | Город, **51 минута** (611 замеров) | **`30.5`** | p10 `23.3` · p90 `40.0` · max `40.2` | `prep_ms avg 7.39 ms`, **`0` фризов `≥ 100 ms`**, старт `32.4` → конец `30.0` |

> *Примечание: таблица замеров снята по логам на `v0.7.6 + BindShape + -ReflexOff + CleanFast`. В текущий релизный `engine\aura.exe` дополнительно добавлен механизм `LARP_VRAM_GIVE_BACK=1` + D3D12 `SetResidencyPriority(LOW)` для холодных ресурсов (`LARP_COLD_RESIDENCY=1`), чтобы дольше держать VRAM в рамках бюджета.*

</details>

<details>
<summary>Что пробовали и выкинули</summary>

| Что пробовали | Результат в логах | Почему убрали |
|---|---|---|
| `-Fp16` (`15.12`, 20 мин) | `avg 17.6 FPS` (`min 9.8`) | На GTX 16xx даёт просадку вместо буста |
| `-CardBudget 4350 -StreamBudget 700` | `20.8–27.7 FPS`, `window_refused = 76 880` | Зажатый бюджет выкидывает текстуры в ОЗУ по PCIe |
| `-SkipShadow` + `lod_scale = 0.25` | `22.9–27.3 FPS` | Прироста нет, но тени обрезаются прямо под ногами |
| `-LightRt` / `LARP_SOFT_RT` | — | Белые/розовые засветы и поломка освещения |
| `LARP_VRS` (`2x1` / `2x2`) | — | Пальмы, заборы и NPC превращаются в «пиксельную кашу 90-х» |

</details>

## Кадры из игры

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/02-downtown-night.jpg" alt="Ночной центр города"></td>
    <td width="50%"><img src="docs/screenshots/01-city-highway-night.jpg" alt="Ночная трасса и небоскрёбы"></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/03-sunset-highway.jpg" alt="Закат на шоссе"></td>
    <td width="50%"><img src="docs/screenshots/04-interior-lighting.jpg" alt="Интерьер с подсветкой"></td>
  </tr>
</table>

<sub>GTX 1660 SUPER, `720p → 1080p`, ранние версии сборки. Скриншоты сжаты.</sub>

## Настройка под себя

<details>
<summary>Что сильнее всего влияет на FPS</summary>

| Настройка | Эффект | Почему это работает |
|---|---|---|
| **`-ReflexOff`** (`LARP_REFLEX=off`) | **+++ FPS** | Убирает сон драйвера NVAPI Reflex (`13–26 ms` на спайках) |
| **`1280×720 → 1080p`** (`-Scale 0.667` + `FSR Balanced`) | **+++ FPS** | Резко снижает нагрузку на заполнение и VRAM на 6 GB картах |
| **`frame_generation = off`** (на 6 GB) | **+ Стабильность** | Встроенный FG на 6 GB съедает лишнюю VRAM (перелив до `5.9 GB`) и даёт двоение |
| **`CardBudget 4850` / `StreamBudget 1050`** (6 GB) | **+ Стабильность** | Не опускать ниже `4600`, иначе начинаются отказы копий (`window_refused`) |
| **Разгон GPU** (`Core +120`, `Mem +600`, `PL 108%`) | **++ FPS** | На GTX 1660 SUPER вытягивает город с `23–26` до **`30–40 FPS`** |
| **`LARP_VRAM_GIVE_BACK=1` + `LARP_COLD_RESIDENCY=1`** | **Долгая игра** | Понижает резидентность холодной памяти (`SetResidencyPriority`), удерживая VRAM под порогом |

</details>

<details>
<summary>Параметры запуска и пресеты</summary>

Все профили запускают `launch\play.ps1` с пресетами из `presets\*.ini`. Главные параметры `.cmd`:

- **`-CardBudget <MB>`** — бюджет VRAM под кэш (`4 GB`: `3000–3300` · `6 GB`: `4600–4850` · `8 GB`: `6500–6800` · `12 GB+`: `9500+`).
- **`-StreamBudget <MB>`** — бюджет стриминга текстур (`900` / `1050` / `1400+`).
- **`-Scale <0.667..1.0>`** — внутренний рендер (`0.667` = `720p`, `0.75` = `810p`, `1.0` = `1080p`).
- **`-FrameRate <30|40|60>`** — целевой лимит/пейсинг FPS.
- **`-NoSendPrep`** — отключает `LARP_SEND_AS_PREPARED` (стоит проверить при слабом CPU).
- **`LARP_VRAM_FULL_PCT`** (по умолчанию `86`) — порог включения освобождения/демоута холодной VRAM.
- В `presets\*.ini`: `crowd_density` и `traffic_density` (`15%–50%`) сильнее всего регулируют CPU `draw calls` в городе.

</details>

<details>
<summary>Готовый промпт, чтобы спросить ИИ про свой ПК</summary>

Скопируй и приложи последние ~150 строк свежего лога `logs\<дата>\log.err`:

```text
У меня сборка big-aura (RT OFF). Железо: [CPU, RAM, GPU и объём VRAM, монитор].
Использую пресет [PLAY-6GB-CLEANFAST / PLAY-4-6GB-TURBO / PLAY-8GB-1080P / PLAY-GHETTO-60FPS].
Проблема: [низкий FPS в городе / фризы при езде / падает FPS через 20 мин / предупреждение VRAM].
Вот мои текущие флаги .cmd и конец лога log.err — подскажи, что подкрутить в CardBudget, StreamBudget, Scale, ThinThreads, PipelineWorkers и presets\*.ini без ухудшения картинки.
```

Полезные вопросы к ИИ:
1. *«Хватает ли моему GPU `CardBudget` по `log.err` или там есть `no_room` / `window_refused`?»*
2. *«Упор у меня сейчас в GPU или в CPU (`prep_ms` / `thin_wait_ms` / `draws`)?»*
3. *«Какой `-Scale` и `upscaler_mode` оптимальны под мою видеокарту и монитор?»*

</details>

## Исходный код

- **Лаунчер**: папка [`launcher-src`](launcher-src).
- **Движок `engine/aura.exe`**: ветка [`engine-source`](https://github.com/karl-junhky/big-aura-gtx/tree/engine-source).
- **Движок `engine/aura-ghetto.exe`**: ветка [`engine-source-ghetto`](https://github.com/karl-junhky/big-aura-gtx/tree/engine-source-ghetto).

В обеих ветках первый коммит — исходники [VODKA](https://github.com/skuza-oss/vodka) без правок, следующие — изменения big-aura. Внутри есть работа [AURA](https://github.com/nogueiraaaabb/aura) и порты из других форков. Лицензия GPL-3.0.

## Вместе быстрее

<a href="https://www.donationalerts.com/r/shhriff"><img src="docs/art/support.jpg" width="100%" alt="Вместе быстрее: поддержать проект"></a>

<div align="center">

<a href="https://www.donationalerts.com/r/shhriff"><img src="docs/art/heart.gif" width="120" alt="Пиксельное сердечко: поддержать проект"></a>

<a href="https://www.donationalerts.com/r/shhriff"><img src="docs/art/btn-support.png" width="330" alt="Ускорить обновления x2"></a>

</div>

Любая сумма двигает проект. Оставь в комментарии к донату ник или Telegram: помогу с настройкой под твой ПК вне очереди.

**Нет денег? Тоже можно помочь:**
- поставь звезду репозиторию, так его найдут другие
- скинь сборку другу со слабым ПК
- напиши в [Issues](https://github.com/karl-junhky/big-aura-gtx/issues) свою видеокарту, профиль и FPS
