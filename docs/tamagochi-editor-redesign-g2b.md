# G.2B — новый Tamagochi Editor

База — `05b02d7` (G.2A) в `main`. Редактор `Tools/tamagochi_editor.py` по-прежнему общается с игрой только через `TamagochiEditorBridge`: файл снимка `tamagochi-editor-state.json` и файл запроса `tamagochi-editor-request.json` в папке профиля. Подписи интерфейса — на английском.

## Было и стало

| До | После |
|---|---|
| ![](images/g2b/before/general.png) | ![](images/g2b/after/general.png) |
| ![](images/g2b/before/stats.png) | ![](images/g2b/after/stats.png) |
| ![](images/g2b/before/hidden.png) | ![](images/g2b/after/reproduction.png) |

До редизайна:

- одиннадцать вкладок шли в одну строку, а параметры лежали в них без групп и пояснений;
- служебные поля (SocialDuplicates, GardenSleepAvailability) стояли рядом с именем и выглядели редактируемыми;
- в списке Тамагочи были только имена;
- справки не было;
- окно не прокручивалось.

## Компоновка

Три панели в `PanedWindow` с перетаскиваемыми границами. Окно открывается размером 1240×760, минимальный размер — 710×540. Каждая вкладка прокручивается.

- **Левая панель — список Тамагочи** (Name, Color, Stage, Location). Ниже — раздел Player со Stars. Пустые слоты серые. В них остаётся кнопка Create Tamagochi.
- **Центральная панель — вкладки**: General, Stats, Evolution, Personality, Experience, Emotions, Relationships, Reproduction, Lessons, Toys, Appearance, DNA, Diagnostics. Кнопки вкладок переносятся на следующую строку при любой ширине окна. Внутри вкладок — сворачиваемые разделы.
- **Правая панель — справка**. Срабатывает по наведению и фокусу. Показывает назначение, диапазон, редактируемость, источник, обновление модели, влияние на текущее действие и отличия от похожих параметров (Joy и Fun, Points и Level).

Сверху находятся:

- текущий Тамагочи и состояние соединения;
- кнопки Read from game, Apply changes и Discard edits;
- метка профиля.

Строка статуса — внизу.

Элемент управления выбирается по типу данных:

- `bool` — флажок;
- `choice` — выпадающий список;
- число с диапазоном до 1000 — поле и ползунок, связанные в обе стороны;
- прочее — поле ввода;
- только для чтения — серая подпись «· read-only».

Diagnostics — вложенные разделы: Action and decisions, Route, Social executors, Voice, Idle gestures, Memory, Runtime values. Всё в них только для чтения.

| Personality | Not implemented (DNA) | Diagnostics |
|---|---|---|
| ![](images/g2b/after/personality.png) | ![](images/g2b/after/not-implemented.png) | ![](images/g2b/after/diagnostics.png) |

## Правила редактирования

- **Только мост.** Правки уходят запросом через `TamagochiEditorBridge` и применяются игрой. Редактор не пишет `pet.json`.
- **Только по явному подтверждению.** Ничего не отправляется, пока не нажата Apply changes. Отправляются только изменённые редактируемые поля. Поля только для чтения и устаревшие адаптеры (Curiosity, Kindness, Glutton, Crybaby) в запрос не попадают.
- **Проверка до отправки.** Числовые диапазоны из каталога и длина Name (1…18). При ошибке запрос не создаётся, а строка статуса называет поле.
- **Статистика.** У каждой способности отдельные поля Grade, Level, Points и Progress. Ползунок двигает только Points. Пресеты Run Lv99 / E·C·S меняют поля и ничего не отправляют.
- **Смена Тамагочи.** Неотправленные правки не переносятся на другого Тамагочи: строка статуса сообщает «Unsaved edits of X were discarded».
- **Обновления игры.** Обновления не перезаписывают поле, которое сейчас редактируется. Значения только для чтения и сводки (жизненный цикл, ухаживание, родители) обновляются вживую раз в секунду.
- **Соединение.**
  - Без живой игры, или если сердцебиение старше 8 с, Apply changes отключена и правки отклоняются.
  - Снимок другой сессии (после перезапуска игры) перечитывается.
  - Устаревший снимок не перезаписывает более новое состояние.
- **Соревнования.** Ограничения на время соревнования сохранены, их проверяет игра.

Неготовые разделы помечены «— Not implemented», в них нет полей ввода и стоит надпись «Editing disabled»:

- Evolution — выравнивание Hero/Dark;
- Lessons;
- Toys — коллекция;
- Appearance;
- DNA — G.10;
- Relationships — социальные черты.

## Инвентарь параметров

Таблицу строит `tamagochi_editor_catalog.inventory()` из того же каталога, по которому строятся поля и справка. Поэтому она не расходится с интерфейсом: `test_catalogue_is_consistent` и `test_tab_order_and_every_parameter_has_one_control` проверяют, что у каждого параметра ровно одно поле.

| Вкладка | Параметр | Тип | Диапазон / значения | Правка | Источник | Обновление модели | Влияние на текущее действие |
|---|---|---|---|---|---|---|---|
| General | Name | text | 1…18 | editable | PetState | yes | none |
| General | Joy | float | 0…100 | editable | PetState | yes | Mood and expression change at once; the running action continues. |
| General | AgeSeconds | float | 0…10000000 | editable | PetState | no | none |
| General | IsEgg | bool | — | editable | PetState | yes | Turning it on ends every action (an egg cannot act). |
| General | EggSeconds | float | 0…100000 | editable | PetState | no | none |
| General | CocoonSeconds | float | 0…100000 | editable | PetState | yes | A cocoon ends every action and courtship. |
| General | BestScore | int | 0…8 | editable | PetState | no | none |
| Stats | Agility | int | 0…100000 | editable | PetState | no | none |
| Stats | Initiative | int | 0…990 | editable | PetState | no | none |
| Evolution | Form | choice | seed / bloom / comet / tide / swift / stone | editable | PetState | yes | The model is rebuilt; a running action continues. |
| Evolution | RecentAnimalSkill | choice | ∅ / Swim / Fly / Run / Power | editable | PetState | no | none |
| Evolution | ChildSeconds | float | 0…10000000 | editable | PetState | no | none |
| Evolution | AdultSeconds | float | 0…10000000 | editable | PetState | no | none |
| Evolution | EvolutionFoodSeconds | float | 0…10000000 | editable | PetState | no | none |
| Personality | FavoriteFruit | choice | Blue Square Fruit / Yellow Triangle Fruit / Red Round Fruit / Green Diamond Fruit | editable | PetState | no | none |
| Personality | Sociability | int | 0…100 | editable | PetState | no | none |
| Personality | ActivityPreference | int | 1…5 | editable | PetState | no | none |
| Personality | Manners | int | 0…100 | editable | PetState | no | none |
| Personality | Aggressiveness | int | -100…100 | editable | PetState | no | none |
| Personality | Clumsy | bool | — | editable | PetState | no | none |
| Personality | Dexterous | bool | — | editable | PetState | no | none |
| Personality | Curiosity | int | — | read-only | Personality (adapter) | no | none |
| Personality | Kindness | int | — | read-only | Personality (adapter) | no | none |
| Personality | Glutton | bool | — | read-only | Personality (adapter) | no | none |
| Personality | Crybaby | bool | — | read-only | Personality (adapter) | no | none |
| Emotions | Fullness | float | 0…100 | editable | PetState | no | The next choice uses the new value; a running meal continues. |
| Emotions | Energy | float | 0…100 | editable | PetState | no | Low values make the next choice a rest. |
| Emotions | Fun | float | 0…100 | editable | PetState | no | none |
| Emotions | SocialNeed | float | 0…100 | editable | PetState | no | none |
| Relationships | Bond | int | 0…100000 | editable | PetState | no | none |
| Relationships | Care | int | 0…100000 | editable | PetState | no | none |
| Reproduction | CourtshipReadiness | float | 0…100 | editable | PetState | yes | Setting 100 lets a free Tamagochi bloom; setting 0 ends a bloom (flowers removed, the Tamagochi stands up). |
| Reproduction | CourtshipBlooming | bool | — | read-only | GardenCourtship / TamagochiPhysiology | no | none |
| Reproduction | BloomRemaining | float | — | read-only | Legacy save | no | none |
| Toys | FavoriteToy | choice | ∅ / Toy Car / Rattle / Beach Ball | editable | PetState | no | none |
| Toys | FavoriteInstrument | choice | Flute / Electric Guitar / Synthesizer / Drums / None | editable | PetState | no | none |
| Toys | LikesToyCars | bool | — | editable | PetState | no | none |
| Toys | BagFruit | int | 0…12 | editable | PetState | no | none |
| Toys | BagHeartFruit | int | 0…12 | editable | PetState | no | none |
| Diagnostics | GardenSleepAvailability | text | — | read-only | TamagochiRest executor | no | none |
| Diagnostics | SocialDuplicates | int | — | read-only | TamagochiSocial | no | none |
| Stats | Swim.Grade/Level/Points/Progress | int | Grade E…S, Level 0…99, Points 0…3266, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Stats | Fly.Grade/Level/Points/Progress | int | Grade E…S, Level 0…99, Points 0…3266, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Stats | Run.Grade/Level/Points/Progress | int | Grade E…S, Level 0…99, Points 0…3266, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Stats | Power.Grade/Level/Points/Progress | int | Grade E…S, Level 0…99, Points 0…3266, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Stats | Stamina.Grade/Level/Points/Progress | int | Grade E…S, Level 0…99, Points 0…3266, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Stats | Intelligence.Grade/Level/Points/Progress | int | Grade 0…255, Level 0…99, Points 0…4000, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Stats | Luck.Grade/Level/Points/Progress | int | Grade 0…255, Level 0…99, Points 0…4000, Progress 0…99 | editable | PetState.Statistics (TamagochiStatistics.ValidateEditor) | no | next ability check |
| Player | Stars | int | 0…999999999 | editable (Set Stars) | PetState.Stars (player request) | no | none |

## Исправления по живой проверке

Живой прогон с игрой выявил три ошибки. Все исправлены, на каждую добавлен тест.

1. **Опрос соединения останавливался.** После перехода на пустой слот следующий опрос обращался к уничтоженным виджетам диагностики решений (комбобокс и текст), и цикл `refresh_roster` прерывался исключением. После этого редактор не замечал отключения игры. Ошибка была и до G.2B.
   - Исправление: проверка `winfo_exists()`, а повтор опроса перенесён в `finally`.
   - Тест: `test_live_refresh_survives_an_empty_slot_page`.
2. **Вкладка Lessons обрезалась.** Кнопки вкладок раскладывались в общую сетку, и ширины колонок разных строк складывались.
   - Исправление: раскладка по строкам через `place`.
   - Тест: `test_every_tab_button_is_visible_at_any_width` при 1240, 960 и 710 px.
3. **Колонка Grade сжималась до нуля.**
   - Исправление: уступает только колонка ползунка.
   - Тест: `test_statistics_fields_keep_their_size`.

Кроме того, поле «Blooming» показывало значение на момент выбора Тамагочи. Теперь значения только для чтения обновляются вживую (`test_read_only_values_follow_the_game_live`).

## Проверки

- `Tests/test_tamagochi_editor_layout.py` — 17 тестов:
  - список и его колонки;
  - порядок вкладок и одно поле на параметр;
  - поля только для чтения не отправляются;
  - синхронизация ползунка и поля, проверка диапазона;
  - ползунок статистики меняет только Points;
  - сброс правок при смене Тамагочи;
  - обновление игры не перезаписывает правку;
  - блокировка без соединения;
  - родители в Reproduction;
  - в неготовых разделах нет полей;
  - справка;
  - три панели в минимальном окне;
  - вкладки и поля статистики при разных ширинах;
  - живые значения только для чтения;
  - согласованность каталога.
- `Tests/test_tamagochi_editor_slots.py` — добавлен тест опроса после пустого слота.
- Весь Python-набор — 132 теста OK. Тесты personality и memory теперь выбирают вкладки по названию; проверки не ослаблены.
- Сцены, связанные с мостом (editor-fixes, player-stars, learned-editor, personality-editor, companion-walk), — OK. Сцена courtship-lifecycle проверяет, что снимок редактора сразу показывает новое яйцо и его родителей.

### Живая проверка с игрой

`python Tests/editor_g2b_live_check.py <repo> <profile> [<shots>]` запускает настоящую игру и редактор на копии сохранения внутри `artifacts`. Личный сад скрипт отказывается открывать. Итог — `EDITOR_G2B_LIVE OK`, 29 пунктов:

- переключение между несколькими Тамагочи;
- статистика Run (Level 99, Grade C, Points 1881);
- Joy и черта характера;
- готовность 100: бодрствующий Тамагочи цветёт, шкала убывает, 0 заканчивает период. Спящий Тамагочи не цветёт и не просыпается. Если спят все, проверка ставит одному Энергию 100 и ждёт естественного пробуждения;
- Stars 1234;
- живое изменение нужд;
- новый Тамагочи в пустом слоте со стадией Child;
- взрослый Тамагочи;
- остановка игры: Disconnected, Apply отключена, правка отклонена;
- перезапуск: переподключение к новой сессии, правки сохранились;
- обслуживался только скопированный профиль.

Две особенности окружения, которые учитывает проверка:

- Mori ставит себя на паузу, когда окно теряет фокус. На время живых измерений проверка передаёт фокус окну игры.
- `Godot…_console.exe` — обёртка над процессом игры. Поэтому игра останавливается целым деревом процессов (`taskkill /T`), в том числе при сбое шага.

## Ограничения

- Внешний вид, уроки, коллекция игрушек, ДНК, выравнивание и социальные черты не редактируются: в игре этих данных нет.
- Пока окно редактора в фокусе, игра стоит на паузе. Это прежнее поведение игры, оно не менялось. Живые значения начинают двигаться, когда фокус возвращается в Mori.
