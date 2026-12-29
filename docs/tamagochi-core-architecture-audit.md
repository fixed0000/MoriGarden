# U.1 — Архитектурный аудит Tamagochi Core

**Проверенный коммит:** `a913bdd3db77552e563048531ff2263d7cfe4ba2` (main, 2026-12-12)
**Объём:** 270 файлов `Scripts/*.cs` (~38 000 строк), 43 файла модульных проверок `Tests/*.cs`, сценарные проверки `GardenGame.*Checks.cs`, средства запуска.
**Характер документа:** аудит. Код и баланс на этапе U.1 не менялись (кроме средств запуска, см. раздел 10).

## Как читать

- **Состояние:**
  - ✅ унифицировано;
  - 🟡 частично;
  - 🔴 дублируется;
  - ⚪ различие намеренное (правило режима).
- **«Подтверждено»** — несогласованность видна в коде, с указанием места.
- **«Риск»** — возможная проблема, которую ещё нужно проверить. Не ошибка.
- **Режимы:**
  - **Mori** — главный Тамагочи: `GardenGame.MoriMovement`, `friend`;
  - **Жители** — `GardenEgg`;
  - **Спутники** — `ExpeditionCompanion` / `ExpeditionTeam`;
  - **Гонка** — `TamagochiRace` / `RaceTraversal` / `RaceCourse`;
  - **Карате** — `TamagochiKarate`.

## 1. Сводка главных находок

1. **Две параллельные копии цикла автономии сада.** 🔴
   - `GardenGame.MoriMovement.MoveFriend` (Mori) и `GardenEgg.AdvanceTamagochi` (жители) по отдельности перечисляют одни и те же шаги: вылазки на возвышенности и маршрут по скалам, сон и подъём, интересы, досуг, плавание, жёсткие приземления, удар о камень.
   - Каждое исправление приходится вносить дважды.
   - Подтверждённое расхождение: при ударе о камень и жёстком приземлении Joy снижается в двух местах (`GardenEgg.cs:235,431`, `MoriMovement.cs:85,285`), с одинаковыми, но независимо записанными числами (−8/−5).
2. **Пять независимых алгоритмов выбора действия.** 🔴
   - Координатор сада: `TamagochiActivityCoordinator` с потребностями, весами характера, привычками и ритмом дня.
   - `ExpeditionDecisions.Weight` — свои формулы и только «сырые» черты.
   - `DiscoveryDecisions.Choose`.
   - Оценка переправы `ExpeditionCompanion.ChooseCrossing`.
   - Вероятность вылазки `TamagochiPerchChoice.Chance`.
   - Общий источник весов характера (`TamagochiPersonalityActivityWeights`) используется только в первом.
3. **Пороги способностей заданы в разных шкалах.** 🔴
   - Порог «умеет плавать» `Swim>=100` в **очках** повторён в 12 местах. Переправа проверяет `SwimAbility>=40` уже в **Ability**: 100 очков ≈ 30 Ability, 40 Ability ≈ 132 очка.
   - Полёт: пороги `FlyAbility>=120` (сад), `>=100` (переправа), `>=450` (гонка).
   - Прыжок: ступенька `PowerAbility>=100` (сила прыжка 10,6 против 6,9).
4. **`p.Intelligence/990f`: сырые очки делятся на шкалу Ability.** 🔴 Подтверждено в `ExpeditionCompanion.Water.cs:144`. Очки Intelligence доходят до 4000, поэтому «навык» насыщается уже на 990 очках (≈245 Ability).
5. **Шесть формул длительности размышления.** 🔴 В трёх из них Intelligence удлиняет или укорачивает мысль, хотя по принципу U.3 он должен задавать качество оценки (раздел 5).
6. **Шесть механизмов резервирования, жизненный цикл действия у каждого свой.** 🔴 Подъём на руки обрабатывается тремя разными списками отмен.
7. **Скорости движения разведены по режимам.**
   - Бег: ✅ общий (`TamagochiWalkingPace`).
   - Лазание: ✅ общее (`TamagochiTraversalProfile`).
   - Плавание и полёт: 🔴 своя формула в гонке.
   - Прогулка спутников: 🔴 своя формула в `ExpeditionTeam`, без перехода от ползания к ходьбе.

## 2. Аудит по системам

### 2.1 Характеристики, шкалы, развитие — 🟡

- **Источник.**
  - `TamagochiStatistics` (`TamagochiStatistics.cs`): Points 0–3266, скрытые Luck и Intelligence 0–4000.
  - `Ability(points)` = points·990/cap (строка 80).
  - Grade 0–5 (скрытые 0–255), Level 0–99, прибавка за уровень `13+Grade*3±2`.
  - Обёртки `PetState.SwimAbility…IntelligenceAbility` (`PetState.Statistics.cs:35-41`).
- **Подтверждённые несогласованности.**

| Место | Что сравнивает | Шкала | Должно быть |
|---|---|---|---|
| `TamagochiMotion.cs:467`, `GardenEgg.cs:347,411`, `MoriMovement.cs:288-292`, `IslandNap.cs:53,156,157,226,227`, `FruitReaction.cs:107`, `TamagochiInterests.cs:100`, `TamagochiPillarVisit.cs:512`, `WateringCan.cs:236`, `ExpeditionCompanion.Water.cs:279`, `ImportedTamagochi.Racing.cs:19` | `Swim>=100` / `<100` | Points | один предикат `CanSwim` |
| `ExpeditionCompanion.Water.cs:169` | `SwimAbility>=40` | Ability | тот же предикат |
| `TamagochiSwimOuting.cs:23,29,40` | `(Swim-100)/500`, `Swim<100` | Points | общий «навык плавания» |
| `TamagochiWalkingPace.Crawls(int run)` | `run<50` | Points | ✅ общий, но 6 мест пишут `Run<50` напрямую (`TamagochiBallGame.cs:184`, `TamagochiInterests.cs:88`, `TamagochiPillarVisit.cs:61,385`, `ExpeditionTeam.cs:156`, тесты) |
| `ExpeditionCompanion.Water.cs:144` | `Intelligence/990f` | Points / шкала Ability | `IntelligenceAbility/990f` |
| `TamagochiShellPolicy.cs:12` | `Intelligence<30` | Points | порог в Ability или явное обоснование очков |
| `StadiumUi.cs:81` | подсказка по наибольшим очкам | Points | допустимо (подсказка UI), лучше Ability |

- **Последствия.**
  - Тамагочи с 110 очками Swim плавает в саду, но при переправе в экспедиции «не умеет плавать» (Ability ≈33 < 40).
  - Интеллект переоценивается в экспедиции втрое и больше.
- **Единый источник.** Новый статический класс правил способностей рядом с `TamagochiTraversalProfile`, например `TamagochiAbilities`: `CanSwim`, `Crawls`, `SwimSkill`, `FlightSkill`, `ClimbSpeed`, `JumpRise`, все пороги в Ability. `TamagochiWalkingPace` и `TamagochiTraversalProfile` остаются и вызываются из него.
- **Перевести:** все места из таблицы.
- **Этап:** U.2.
- **Риск:** смена шкалы порога плавания меняет, кто умеет плавать. Нужно выбрать порог, совпадающий с нынешним садовым поведением (≈30 Ability), чтобы не менять баланс.
- **Критерии готовности:**
  - вне `TamagochiStatistics` и редактора в игровом коде нет сравнений `.Swim/.Fly/.Run/.Power/.Intelligence` с числами;
  - модульная проверка: каждый предикат согласован в саду, экспедиции и гонке.

### 2.2 Черты характера, предпочтения, индивидуальность — 🔴

- **Источник.**
  - `TamagochiPersonality` (`TamagochiPersonality.cs`): 13 шкал от −100 до 100.
  - Устаревшие поля `Curiosity`/`Kindness` в `PetState.Personality.cs` — алиасы.
  - `TamagochiPersonalityActivityWeights` нормализует черты и даёт поправку к занятию.
  - Ещё отдельно: `TamagochiLearnedPreferences`, `TamagochiActivityHabits`, `TamagochiObjectBiasScorer`, `TamagochiSocialPartnerScorer`, `TamagochiLeisurePreferenceScorer`, `PetState.History.ObjectBias/PlaceBias`.
- **Фактические потребители черт** (прямое чтение, со своими коэффициентами):
  - Curious — 19 файлов;
  - Energetic — 14;
  - Carefree — 11;
  - Solitude — 11;
  - Kindness — 10;
  - Fickle — 5;
  - Skillful — 4;
  - Naive — 3;
  - Charm — 3;
  - Chatty — 3;
  - Vitality, BigEater, Regain — только в `TamagochiPersonalityActivityWeights`.
- **Подтверждено.** `TamagochiPersonalityActivityWeights` создаётся только в `TamagochiActivityCoordinator.cs:33`. Экспедиция, находки, переправа, вылазки, звуки, жесты и выражения пересчитывают влияние характера сами.
- **Направление шкал** (риск, требует решения дизайнера):
  - **Carefree.** Ускоряет решение у переправы (`ExpeditionCompanion.Water.cs:205` — меньше размышления) и снижает риск. Одновременно удлиняет паузы (`TamagochiWanderPause.cs:13`), созерцание (`TamagochiLeisure.cs:175`) и наблюдение (`TamagochiObservationPolicy.cs:17`). Возможная трактовка «беззаботный = непоспешный и бесстрашный» непротиворечива, но нигде не записана.
  - **Naive.** Повышает воспринимаемый риск (`ExpeditionCompanion.Water.cs:147`, +0,0015) и снижает желание лететь (`TamagochiPillarVisit.cs:94`). Если «наивный» означает «недооценивает опасность», знак обратный. Нужно определить.
- **Подмена предпочтений способностями** (подтверждено):
  - `ExpeditionCompanion.Water.cs:154`: «желание плыть» = `(SwimAbility − max(RunAbility,FlyAbility))·0,00012`. Физическая разница способностей выдаётся за предпочтение.
  - `TamagochiPerchChoice.Pick` (`TamagochiPillarVisit.cs`): «летуны любят высокие столбы» через FlightSkill. Это ожидание успеха, а не вкус. Допустимо как «субъективная вероятность успеха», но должно идти отдельным слагаемым.
  - `TamagochiSwimOuting.Chance`: частота плавания растёт с навыком Swim.
- **Единый источник.** `TamagochiPersonalityActivityWeights` (или преемник в U.3) выдаёт нормализованные черты и их вклад по контексту. Контроллеры передают «контекст решения» (риск, усилие, общение, новизна), а не читают черты напрямую.
- **Перевести:** `ExpeditionDecisions`, `DiscoveryDecisions`, `ChooseCrossing`, `TamagochiPerchChoice`, `TamagochiSwimOuting`, `TamagochiWanderPause`, `TamagochiObservationPolicy`, `TamagochiLeisure.ViewDuration`, `TamagochiSocialActivityChoice`, `BuildingBlocks`, `TamagochiShellPolicy`.
- **Этап:** U.3. Звуки, жесты и выражения — U.7 (презентация).
- **Критерии готовности:**
  - таблица «черта → смысл → знак» в документации;
  - решения вне `Scripts/TamagochiPersonality*` получают вклад черт через общий интерфейс;
  - проверка: у Тамагочи с одинаковыми чертами одинаковая склонность к риску в переправе и в вылазке.

### 2.3 Передвижение: ползание, ходьба, бег, ускорение — 🟡

- **Источник.**
  - `TamagochiWalkingPace` (`TamagochiWalkingPace.cs`): `Crawls`, `CrawlPace=.38+A·.003`, `Evaluate` — плавный переход между ползанием и ходьбой на 50–400 очках Run, бег `2.2+A·.0042`, `Sprints`.
  - Ускорение — `TamagochiMotion.cs:526`: `dt*(2.6+RunAbility*.004)`.
- **Потребители:**
  - ✅ `TamagochiMotion` (сад, экспедиция);
  - ✅ `TamagochiRace.Pace` (бег, ползание без Stamina);
  - ✅ `TamagochiKarate.cs:172`;
  - ✅ оценка переправы.
- **Подтверждённое расхождение:** `ExpeditionTeam.cs:156`

  `Pace(s)=s.Run<50 ? .38+RunAbility*.003 : .95+RunAbility*.0042`

  повторяет формулу без переходного участка. Для Тамагочи с Run 50–400 очков длительность совместной прогулки рассчитывается по скорости взрослого ходока. Тамагочи не успевает, прогулку держит таймаут.
- **Гонка:** ускорение `racer.Speed+=(pace-Speed)·(1-e^{-6dt})` — своя модель разгона. ⚪ Правило режима, но коэффициент стоит вынести в профиль.
- **Перевести:** `ExpeditionTeam.Decide` → `TamagochiWalkingPace.Evaluate(run,ability,false)`.
- **Этап:** U.2.
- **Критерий:** формула скорости есть только в `TamagochiWalkingPace`, проверка сравнивает скорость прогулки со скоростью `TamagochiMotion`.

### 2.4 Плавание — 🔴 (сад и экспедиция ✅, гонка 🔴)

| Режим | Формула скорости |
|---|---|
| Сад, экспедиция | `TamagochiMotion.SwimPace` = `Lerp(.30+A·.001, .65+A·.0019, SmoothStep(50,250,SwimPoints))` (`TamagochiMotion.cs:264`) |
| Гонка | `.36+A·.0042` (`TamagochiRace.cs:70`) |
| Навык выхода «поплавать» | `TamagochiSwimOuting.Skill` = `(Swim-100)/500` в очках |

- **Последствия.** При Ability 500 скорость в гонке 2,46 м/с, в саду ≈1,6 м/с. Такое различие допустимо как правило гонки, но сейчас оно ничем не объявлено.
- **Единый источник.** `TamagochiMotion.SwimPace` или `TamagochiAbilities.SwimSpeed`. Гонка применяет явный модификатор режима, например `RaceModifiers.SwimSpeedScale`.
- **Этап:** U.2.
- **Риск:** изменение темпа гонки меняет её баланс. Модификатор нужно подобрать так, чтобы времена прохождения не изменились (проверить `RaceStaminaChecks` и `SportsChecks`).

### 2.5 Прыжки, полёт, падения, восстановление — 🟡

- **Общее (✅):**
  - `TamagochiTraversalProfile.FlightSkill` (Fly/450) используется в саду, при переправе, на возвышенностях и в гонке (`RaceCourse.FlightLanding`).
  - `TamagochiRising` (подъём после лежания) — сад и экспедиция.
- **Полёт:**

| Режим | Модель | Скорость / дальность |
|---|---|---|
| Сад (`TamagochiMotion.GlideFromPerch` и ветка `flying`) | физика тела | `Lerp(1.9,4.6,skill)` м/с, снижение `Lerp(2.7,1.1,skill)` |
| Переправа | оценка дальности | `Lerp(1.75,3.6,skill)*(.85+skill*1.3)`, приближение к физике, не вывод из неё (`ExpeditionCompanion.Water.cs:182`) |
| Гонка | путь вдоль трассы | `.65+FlyAbility*.0045` м/с, доля пути до падения `.25+skill*.53` |

- **Пороги «умеет лететь»:**
  - 120 — `TamagochiMotion.cs:232,616,617,626`;
  - 100 — `ExpeditionCompanion.Water.cs:183`;
  - 450 для полного полёта — `RaceCourse`, `RaceTraversal`, `StadiumView`.
- **Прыжок:**
  - `TamagochiMotion.WaterJumpRise` и прыжок на маршруте — ступенька `PowerAbility>=100` (10,6 / 6,9 м/с);
  - гравитация 18 зашита в `TamagochiMotion.cs:605,683` и в оценке переправы (`ExpeditionCompanion.Water.cs:178`, `/18`).
- **Падения:**
  - сад — `TamagochiMotion.Tumble/Recover`, жёсткое приземление при падении с 1,12 м и выше;
  - гонка — своё падение (`TamagochiRace.Trip`, `ImportedTamagochi.TripPose`) по случайности на беговом участке;
  - карате — свой нокдаун.
  - ⚪ Падения в гонке и карате — правила режима, но позы падения и подъёма уже общие (`StandUpPose`).
- **Единый источник.** Пороги и константы в `TamagochiTraversalProfile` (`FlyThreshold`, `Gravity`, `JumpRise`). Оценка переправы вызывает чистую функцию «дальность прыжка/полёта» из того же профиля, а не повторяет формулы.
- **Этап:** U.2.
- **Риск:** полётные пороги прямо влияют на поведение в саду. Изменения только с проверкой `--mountain-check`.

### 2.6 Взбирание — ✅ (после FIX.1/FIX.2)

- `TamagochiTraversalProfile.ClimbSpeed`, `MountSeconds` и `ClimbPhasePerMetre` используются:
  - садовым лазанием (`TamagochiMotion.BeginWallClimb`);
  - гонкой (`TamagochiRace.Pace` Power, `RaceTraversal` Mount);
  - позой (`ImportedTamagochi.WallClimbPose`/`RaceClimb`).
- Остаток для U.2: `TamagochiMotion.GripSeconds/ClimbReach` — правило только для сада. Его стоит перенести в профиль, чтобы будущие стены в экспедициях его переиспользовали.

### 2.7 Навигация и доступность маршрутов — 🔴

| Режим | Планировщик | Обход препятствий |
|---|---|---|
| Сад (Mori, жители) | `TamagochiWander` + `TamagochiGroundNavigation` — локальные проверки отрезка и объезды; глобального графа нет | `TamagochiWander.Steer` |
| Сад, особые маршруты | жёстко заданные точки: `TamagochiMotion.CliffTarget/BalconyTarget`, `TamagochiLeisure.Routes`, перегоны и концы полосы плит в `TamagochiPillarVisit` | — |
| Экспедиция | `ExpeditionNavigation` — граф A* по сетке 1,1–1,6 м с проверкой безопасности | `TamagochiWander.Steer` (общий) |
| Гонка, карате | нет (движение по пути трассы или рингу) | ⚪ |

- **Последствия** (подтверждено при работе над вылазками):
  - в саду дальние цели требуют ручных обходных точек (полоса плит у южных столбов);
  - вылазка медленного Тамагочи к далёкому столбу может сорваться по таймауту;
  - экспедиционный A* такую задачу решает.
- **Единый источник.** Интерфейс «навигационный контекст локации»: путь, безопасность точки, ближайшая безопасная точка, вода. Сад получает реализацию на графе (как `ExpeditionNavigation`), особые маршруты становятся связями графа (скалы, рампа).
- **Этап:** U.4 (предложение).
- **Риск:** самая затратная по объёму задача. Сад уже проходит `--garden-navigation-check`, переход нужно делать под этой проверкой.

### 2.8 Восприятие: внимание, зрение, слух — 🔴

- **Реализации:**
  - `TamagochiIntroductions.CanSee`: 1,95 м, перепад высоты 0,16 м, луч на высоте 0,21 м (`TamagochiIntroductions.cs:165`);
  - `TamagochiCasualSocial`: луч на 0,24 м (`TamagochiCasualSocial.cs:26`);
  - `TamagochiGardenObservation`: свой луч и угол обзора `Dot<-.3` (`TamagochiGardenObservation.cs:53,104`);
  - `GardenSocialReactions`: своё;
  - `DiscoveryPerception` + `DiscoverySystem`: радиус обнаружения по любопытству, инициативе и энергии, поле зрения, перекрытие и бюджет лучей.
- **Слух:** отклик на зов (`PetState.RespondsToCall`, порог Bond); отдельного слуха нет.
- **Единый источник.** `TamagochiPerception`: `CanSee(a,b|point)` с высотой глаз из модели (`TamagochiBodyGeometry`), углом и дальностью из состояния (энергия, любопытство), бюджетом лучей. `DiscoveryPerception` остаётся индексом объектов локации.
- **Этап:** U.5 (предложение).
- **Критерий:** все проверки видимости вызывают одну функцию; проверка: один и тот же Тамагочи «видит» одинаково в саду и в экспедиции.

### 2.9 Размышление, оценка ситуации, риск — 🔴 (подробно в разделе 5)

| Место | Длительность | Факторы |
|---|---|---|
| `ExpeditionCompanion.SetIntent` (`ExpeditionCompanion.cs:63`) | 6,5 с, константа | — |
| `DiscoveryDecisions.Choose` (`DiscoveryDecisions.cs:36`) | `4+(1-c)(1-i)·3+(1-e)·1,5−знакомство·0,5+max(0,−опыт)·4` | любопытство, инициатива, энергия, опыт |
| `WildAnimal.Prepare` / `AnimalEncounterRules.Thought` | `4+(1-IntA/990)·2`, `−1,5·…` | **Intelligence удлиняет** |
| `PuzzleReasoning.ThoughtSeconds` (`CompactMissionState.cs:67`) | `4+(1-IntA/990)·3+(1-Init/990)` | **Intelligence удлиняет** |
| `TamagochiThought.WithIntelligence` (`TamagochiSettling.cs:11`, лейка) | `4+clamp((240-IntA)/55,0,3)` | **Intelligence удлиняет** |
| Переправа (`ExpeditionCompanion.Water.cs:205`) | `clamp(1,45−Init·0,7−Energetic·0,004−Carefree·0,003+ширина·0,075−опыт·0,65; 0,48..3,2)` | Intelligence только в оценке ✅ |
| Сад, предложение предмета | `TamagochiThought.Minimum`=4 с или 2 с | — |
| Скорлупа | 2,4 с, константа | — |

Риск оценивается только при переправе (`risk`, `guess`) и в выборе находки (через опыт). У вылазок есть объективная проверка досягаемости (`ClimbReach`), но нет субъективного риска.

### 2.10 Управление действиями: приоритеты, прерывания, завершение — 🔴

- **Каркасы:**
  - `TamagochiActivityCoordinator`: занятия Eat, Sleep, Play, Socialize, Leisure, Wander; прерываемость Atomic / ShortSafe / LongOptional; `Suspend`/`Fail`/`Complete`; отложенный повтор после неудачи.
  - `GardenActivityAdapter` — сад.
  - Для остальных режимов каркаса нет.
- **Собственные машины состояний действий:**
  - `TamagochiInterests` (Idle, Approach, Idea, Play, Meal, Shake);
  - `TamagochiIntroductions` (9 фаз);
  - `TamagochiBallGame` (9);
  - `TamagochiCasualSocialRuntime` (6);
  - `FruitReaction` (7);
  - `WateringCan` (10);
  - `BuildingBlocks` (7);
  - `TamagochiPillarVisit` (10);
  - `DiscoverySession` (10);
  - переправа `WaterStage` (6);
  - `RaceTraversal` (11, ⚪);
  - а также `TamagochiLeisure`, `IslandNap`, `TamagochiRest`, `TamagochiSwimOuting`, `TamagochiCompanionWalk`, `TamagochiSharedRest`, `TamagochiMusicGroup`, `TamagochiToyAutonomy`, `GreenhouseMission`, `TamagochiMotion` (маршрут по скалам).
- **Подъём игроком: три разных пути отмены.**
  - Mori: `GardenGame.PlayerActions.Interact`, около 18 отдельных вызовов `Cancel`/`Suspend`.
  - Жители: `GardenEgg.cs:110-120`, другой набор.
  - Спутники: `ExpeditionTeam.Hold` → `ExpeditionCompanion.BeginHeld` (добавлен в a913bdd).
  - Риск: новое действие, не включённое в список, продолжит выполняться на руках. Так уже было с маршрутом по скалам до FIX (исправлено точечно).
- **Флаги «занятости» Mori** перечисляются вручную в нескольких местах (`GardenGame.MoriMovement.cs:45-47`, `GardenGame.Residents.cs:216-223`, `SocialCandidates`). Подтверждённое дублирование условий.
- **Единый источник:** раздел 6.
- **Этап:** U.6 (предложение).

### 2.11 Резервирование объектов и мест — 🔴

| Механизм | Где | Что держит |
|---|---|---|
| `GardenActivityClaims` | `GardenActivityAdapter.cs:8`, `GardenGame.Activities.cs` | игрушки и еда для координатора сада |
| `DiscoveryReservations` | `DiscoveryReservations.cs` | точки осмотра находок |
| `TamagochiRest.Spaces` | `TamagochiRest.cs:13` | места на кровати |
| `IslandNap.Spaces` | `IslandNap.cs:17` | места на острове |
| `TamagochiPerchChoice.claims` | `TamagochiPillarVisit.cs` (статический словарь) | столбы и скалы |
| `ToyCar.player`, `WateringCan.owner`, `*.Uses(actor)` у социальных действий | по классам | игрушки, лейка, участники |

- **Последствия.**
  - Освобождение при подъёме, смене локации и отмене пишется вручную для каждого механизма.
  - Статический словарь `TamagochiPerchChoice` переживает смену сцены и чистится только проверкой валидности узла. Это риск, не ошибка.
- **Единый источник.** `TamagochiReservations` с ключом `(локация, ресурс)` и владельцем; освобождение по владельцу одним вызовом в общем жизненном цикле.
- **Этап:** U.6.

### 2.12 Анимация, выражение лица, символы, взгляд — 🟡

- **Общее (✅):**
  - `ImportedTamagochi.MovePose`, `Pose(kind)`;
  - слой выражений `TamagochiExpressionLayer` с арендой и приоритетами;
  - `HeldPose` + `HeldReaction`;
  - `ThinkPose` и `EndThink`;
  - `StandUpPose`;
  - `KeepLimbsAttached`.
- **Распределённое управление:**
  - `MovePose` вызывают 30 файлов;
  - голову (`HeadPivot`) пишут 12;
  - символы `EmotionOrb.SetIdea` ставят 13;
  - `Express` вызывают 8.
- **Подтверждено.** Последний вызов `MovePose` за кадр перетирает позу, и порядок вызовов кодируется вручную. Пример: `TamagochiMotion.PoseClimb` должен вызываться после `MovePose` в двух местах (Mori и жители).
- **Риск.** Два компонента в одном кадре пишут голову: социальный поворот и наблюдение.
- **Единый источник.** «Слой позы» по образцу слоя выражений: действие запрашивает позу и взгляд на кадр, слой применяет одну, с приоритетами.
- **Этап:** U.7 (предложение).

### 2.13 Поднятие, переноска, предметы — 🟡

- **Подъём.** Общие для всех Тамагочи механизм персонажа (`BeginPickup`, `CarryPoint`, `ReleaseObject`) и реакция на руках (`HeldReaction`). Отмена со стороны Тамагочи — три пути (2.10).
- **Опускание.** `ClearSetDown` (сад) и `SafeCompanionPoint` (экспедиция): разные проверки пригодности точки — `KeepInGarden` + луч против навигации экспедиции.
- **Передача предметов** (`GardenGame.Offering`, `ShellInteraction`) — только сад.
- **Этап:** U.6 (жизненный цикл); выносливость при переноске — U.9 и 1.10, как задано.

### 2.14 Сон, отдых, питание, энергия, потребность в общении — 🟡

- **Источник.** `PetState.Tick` (`PetState.cs:154`): во сне Energy +5/с, бодрствование расходует `0,045/(1+StaminaAbility·0,002)` в секунду; `TamagochiNeeds.Evaluate` даёт приоритеты.
- **Подтверждено:**
  - `ExpeditionCompanion.cs:98`: отдых лёжа +0,15/с — отдельное правило вне `PetState.Tick`;
  - решение «спать» в экспедиции — `Energy<40` (`ExpeditionRoster.cs:36`), а в саду — уровень `TamagochiNeed.Fatigue` из `TamagochiNeeds`;
  - `SportsProgress.cs:83`: −2/−8 Energy за поединок — ⚪ правило режима.
- **Прямые изменения потребностей в обход `PetState`:**
  - Fun: `ToyCar.cs:246,375`, `BuildingBlocks.cs:90,128`, `TamagochiBallGame.cs:147,150`;
  - Joy/Bond: `GardenEgg.cs:149,150,235,431`, `FruitReaction.cs:124,126`, `MoriMovement.cs:85,285`.
- **Единый источник.** `PetState`/`TamagochiNeeds`: методы `Rest(dt,kind)`, `Play(amount,source)`, `Upset(amount,source)`, которые записывают и событие настроения.
- **Этап:** U.8 (предложение).

### 2.15 Социальные действия и отношения — 🔴

- **Сад:** `TamagochiIntroductions`, `TamagochiCasualSocial`, `TamagochiCompanionWalk`, `TamagochiSharedRest`, `TamagochiBallGame`, `TamagochiMusicGroup`, `GardenSocialReactions`, `GardenCourtship`. Общие выбор партнёра (`TamagochiSocialPartnerScorer`) и ссылки (`PetState.SocialLink`).
- **Экспедиция:** свои «прогулка вдвоём», «отдых рядом» и «контакт» в `ExpeditionTeam.Step/Decide` (формулы длительности, `SocialContact≥3` с, `HoldSocial`), а также `SharedStudy` у находок.
- **Общая точка:** `TamagochiExperience.Together` вызывают `TamagochiIntroductions`, `ExpeditionTeam` и `DiscoverySystem` ✅.
- **Единый источник.** Социальные действия как реализации общего жизненного цикла с выбором партнёра через `TamagochiSocialPartnerScorer` во всех режимах.
- **Этап:** U.10 (предложение).

### 2.16 Память, опыт, страхи, обучение — 🟡

- **Общее (✅):** `TamagochiMemory` (`History.Record`, `ObjectBias`, `PlaceBias`, `Confidence`), `TamagochiExperience`, `TamagochiLearnedPreferences`, `TamagochiActivityHabits`.
- **Писатели:** `DiscoverySystem` (5), `SportsProgress` (4), переправа (2), `FruitMeal`, `Offering`, `WildAnimal`, `PetState`.
- **Пробелы:**
  - вылазки на возвышенности, маршрут по скалам и полёт опыта не оставляют;
  - падения в саду меняют только Joy;
  - страх — только как текущая эмоция `Afraid` и отрицательный `ObjectBias`.
- **Часы:**
  - память — `History.Seconds`;
  - находки — `Expedition.ExplorationSeconds`;
  - координатор сада — `GardenSeconds`;
  - локальные часы у `TamagochiWander` и `TamagochiPillarVisit`.
  - Подтверждено разнообразие, риск рассинхронизации при паузах и переходах.
- **Этап:** U.11 (предложение).

### 2.17 Сохранение состояния и переходы — ✅ / 🟡

- **Сохранение.** Один источник: `SaveStore` (pet.json с резервной копией) и `SaveIntegrity`; редактор работает через `TamagochiEditorBridge` (IPC-файлы); `display-settings.cfg` отдельно (настройки).
- **Переходы.** `GardenGame.SwitchZone` сбрасывает исполнителей вручную, около 40 строк отмен. Спутники и участники гонки ссылаются на тот же `PetState` ✅. Перенос спутника между зонами по Id ✅.
- **Риск.** Каждое новое действие нужно не забыть добавить в `SwitchZone`, как и в подъём (2.10). Решается общим жизненным циклом.

### 2.18 Гонки и карате — ⚪ / 🟡

- **Допустимые различия режима:** Stamina гонки и её расход (**не менять**), путь по трассе, случайные падения, подбадривание, правила карате.
- **Уже общее:** скорость бега и ползания, скорость лазания и время подтягивания, навык полёта, позы.
- **Не общее:** скорость плавания и полёта в гонке, разгон.
- **Этап:** U.2 — сделать модификаторами режима.

## 3. Перепроверка известных проблем

| Проблема | Состояние на a913bdd | Где |
|---|---|---|
| Отдельная формула скорости совместной прогулки в ExpeditionTeam | **Актуальна** | `ExpeditionTeam.cs:156` |
| Различия физики TamagochiMotion / RaceTraversal / спорт | **Частично исправлено:** лазание, бег и навык полёта общие; плавание, полёт и разгон в гонке свои | `TamagochiRace.cs:70`, `RaceCourse.cs` |
| Независимые длительности размышления (спутник, находки, переправа) | **Актуальна**, плюс ещё три формулы | раздел 2.9 |
| Разные алгоритмы оценки личности и выбора | **Актуальна**, пять алгоритмов | раздел 1 п. 2 |
| Отдельные жизненные циклы (сад, DiscoverySession, WaterTrip) | **Актуальна**, более 20 машин состояний | 2.10 |
| Разные механизмы резервирования | **Актуальна**, шесть механизмов | 2.11 |
| Различия управления общими анимациями | **Частично:** выражения общие (слой), позы и взгляд распределены | 2.12 |
| Независимые социальные взаимодействия | **Актуальна** (сад и экспедиция) | 2.15 |
| Разные правила восстановления Energy | **Актуальна** | `ExpeditionCompanion.cs:98` |
| `Intelligence/990f` вместо `IntelligenceAbility/990f` | **Актуальна** в 1 месте; остальные места используют Ability ✅ | `ExpeditionCompanion.Water.cs:144` |
| Подмена предпочтений физическими способностями | **Актуальна** | `ExpeditionCompanion.Water.cs:154`; частично `TamagochiPerchChoice`, `TamagochiSwimOuting` |
| Дублирования FIX.1/FIX.2 | FIX.1 (фон, Render Distance, вода) новой логики Тамагочи не добавил ✅. Вылазки, переправа и переноска добавили дубли, перечисленные ниже | см. ниже |

**Дубли, появившиеся в последних изменениях** (фиксируются честно, включая мои):

- оценка дальности полёта при переправе приближает `TamagochiMotion.GlideFromPerch`, а не вызывает общую функцию;
- гравитация 18 повторена;
- `TamagochiPerchChoice` завёл свой механизм резервирования и свои часы;
- обходные точки у полосы плит в `TamagochiPillarVisit` — локальная замена глобального графа сада;
- `ExpeditionCompanion.BeginHeld` — третий список отмен при подъёме;
- `SafeCompanionPoint` и `ClearSetDown` — две проверки места опускания.

## 4. Принципы будущей архитектуры

Пять слоёв. Каждая базовая механика получает один источник правил в слое 2.

1. **Данные и состояние Тамагочи** — `PetState` (+ `TamagochiStatistics`, `TamagochiPersonality`, `TamagochiMemory`, `TamagochiNeeds`, `TamagochiMood`). Меняются только через методы `PetState`/`TamagochiNeeds`, без прямой записи `Joy`/`Fun` в контроллерах.
2. **Общие формулы и правила** — статические чистые функции:
   - `TamagochiWalkingPace`;
   - `TamagochiTraversalProfile` (расширить: плавание, прыжок, пороги, гравитация, хват);
   - `TamagochiAbilities` — предикаты в Ability;
   - модель решения U.3 (раздел 5);
   - `TamagochiPersonalityActivityWeights` (обобщить на контексты).
3. **Общие действия и жизненный цикл** — раздел 6, с исполнителем `TamagochiMotion` для физики тела.
4. **Контекст локации:**
   - навигация (сад — граф, экспедиция — `ExpeditionNavigation`);
   - вода (`NaturalWaterBody`);
   - объекты и места взаимодействия;
   - границы.
   - Пример: локация говорит, где водоём и маршруты, а умеет ли Тамагочи плавать, с какой скоростью и как оценивает риск — общие правила.
5. **Правила режимов (⚪):** Stamina гонки, путь трассы, подбадривание, правила карате, сюжетные сцены — модификаторы поверх слоя 2, а не свои реализации способностей.

Не создавать монолитный контроллер. Существующие классы переводятся на общий слой по одному, каждый под своей проверкой.

## 5. Единая архитектура мышления (U.3)

Поток: восприятие → интерес → размышление → выбор → действие → оценка результата → воспоминание.

| Часть | Сейчас | Предлагаемый общий элемент |
|---|---|---|
| Варианты действий | у каждого контроллера свои (`ActivityAvailability`, `ExpeditionIntent`, `DiscoveryChoice`, `WaterChoice`, `PerchPlan`) | `TamagochiOption`: id, усилие, риск, общение, новизна, нужда, источник |
| Привлекательность | координатор: нужда + характер + привычка + ритм; остальные — свои формулы | одна функция `Appeal(option, state, context)`; характер через `TamagochiPersonalityActivityWeights`; предпочтения из `TamagochiLearnedPreferences`/`ObjectBias`, **не** из способностей |
| Объективная возможность | `ClimbReach`, пороги плавания и полёта, навигация | слой 2 (`TamagochiAbilities`) + контекст локации, без случайности |
| Субъективный риск и успех | только переправа (`risk`, `guess`) | `Assess(option)`: истинная вероятность успеха из слоя 2, искажённая шумом с амплитудой `f(1−IntelligenceAbility)`. **Intelligence = точность оценки** |
| Длительность и глубина размышления | шесть формул (2.9), в трёх Intelligence удлиняет мысль | `ThinkTime = f(Initiative, Energetic, Carefree, новизна, ставки)`; **Intelligence на длительность не влияет**. Привычное простое действие (высокий `ObjectBias`, низкий риск) — без паузы и без анимации размышления |
| Опыт | `ObjectBias`, `Confidence`, `PlaceBias` | тот же источник для всех вариантов |
| Контролируемая случайность | `Fickle` в координаторе, шум в переправе, `Random.Shared`/`GD.Randf` | один генератор Тамагочи (seed по Id), амплитуда от `Fickle` |
| Решение и пересмотр | координатор: отложенный повтор и штраф за повтор; переправа: таймауты | общее правило пересмотра: новая угроза, пропал ресурс, подъём на руки, провал |

- **Уже общее:** нормализация черт, привычки, ритм дня, память и опыт как данные.
- **Нужно унифицировать на U.3:** перечень вариантов, привлекательность, субъективная оценка, длительность размышления, генератор случайности.
- **Не объединять** в один показатель физические способности, предпочтения, интеллект и опыт. Это четыре разных входа функции оценки.

## 6. Единый жизненный цикл действия (U.6)

Последовательность: Планирование → Подготовка и резервирование → Подход → Выполнение → Результат → Завершение и освобождение.

Сравнение существующих циклов:

| Цикл | План | Резерв | Подход | Выполнение | Результат / память | Освобождение при подъёме |
|---|---|---|---|---|---|---|
| Координатор сада + исполнители | ✅ `Choose` | ✅ `GardenActivityClaims` | у исполнителя | у исполнителя | `Complete`/`Fail`, привычки ✅ | ✅ `Suspend` (через `controlled`) |
| `DiscoverySession` | `DiscoveryPlan` | ✅ `DiscoveryReservations` | Travel | Inspect/Observe | `TamagochiExperience.Study` ✅ | ✅ `Cancel` (a913bdd) |
| `WaterTrip` | `ChooseCrossing` | — | Approach | Cross | память переправы ✅ | ✅ `ResetWaterTravel` (без записи) |
| `TamagochiPillarVisit` | `TryChoose` | свой `claims` | Approach (перегоны) | Climb…Flight | опыта нет | ✅ `Cancel` |
| `RaceTraversal` | ворота | — | — | фазы | ⚪ | ⚪ |

**Общие правила для U.6:**

- **Приоритеты:** физиология (критичный голод и сон) > реакция на игрока > социальное приглашение > досуг > прогулка.
- **Прерываемость:** Atomic / ShortSafe / LongOptional, как в координаторе.
- **Прерывание и отмена:** один метод `Cancel(reason)` с освобождением резервов по владельцу и без записи результата.
- **Подъём игроком:** один обработчик `OnPickedUp` в ядре, а не три списка.
- **Смена цели:** пересмотр по правилу U.3.
- **Неудача:** запись `FailedAttempt` и отложенный повтор (как в координаторе).
- **Безопасное восстановление:** `TamagochiRising` или `StandUpPose`.
- **Регистрация опыта:** через `TamagochiExperience`.

Новые взаимодействия задают только условия, подход и исполнение, а цикл, резервы и отмену берут из ядра.

## 7. Покрытие общих систем по режимам

Обозначения: ✅ общая реализация, 🟡 своя рядом с общей, 🔴 своя реализация, — нет в режиме, ⚪ правило режима.

| Система | Mori | Жители | Спутники | Гонка | Карате |
|---|---|---|---|---|---|
| Характеристики (Ability) | 🟡 (`Swim` в очках) | 🟡 | 🟡 (`Intelligence/990` в очках) | ✅ | ✅ |
| Ходьба / ползание (`TamagochiWalkingPace`) | ✅ | ✅ | ✅ (движение) / 🔴 (прогулка вдвоём) | ✅ | ✅ |
| Плавание | ✅ `TamagochiMotion` | ✅ | ✅ | 🔴 | — |
| Полёт | ✅ | ✅ | 🟡 (оценка) | 🔴 + ⚪ | — |
| Лазание (`TamagochiTraversalProfile`) | ✅ | ✅ | — | ✅ | — |
| Навигация | 🔴 локальная | 🔴 локальная | ✅ A* | ⚪ | ⚪ |
| Восприятие | 🔴 по системам | 🔴 | 🟡 `DiscoveryPerception` | — | ⚪ |
| Выбор действия | ✅ координатор | ✅ координатор | 🔴 `ExpeditionDecisions` | ⚪ | ⚪ |
| Размышление | 🔴 константы | 🔴 | 🔴 6,5 с / переправа / находки | — | — |
| Жизненный цикл | 🟡 | 🟡 | 🔴 | ⚪ | ⚪ |
| Резервирование | 🟡 несколько | 🟡 | 🔴 своё | — | — |
| Выражения (слой) | ✅ | ✅ | ✅ | ✅ | ✅ |
| Позы и взгляд | 🟡 | 🟡 | 🟡 | 🟡 | 🟡 |
| Подъём на руки | 🟡 свой список | 🟡 свой список | 🟡 `BeginHeld` | — (запрещён) | — (запрещён) |
| Энергия и отдых | ✅ `PetState.Tick` | ✅ | 🔴 +0,15/с, сон по Energy<40 | ⚪ Stamina | ⚪ |
| Социальное | ✅ (садовые системы) | ✅ | 🔴 своё | — | — |
| Память и опыт | ✅ | ✅ | ✅ | ✅ (`SportsProgress`) | ✅ |
| Сохранение | ✅ | ✅ | ✅ (ссылки на `PetState`) | ✅ | ✅ |

## 8. Автоматические проверки

- **Закрепляют правильное общее поведение:**
  - `StatDevelopmentChecks` — шкалы и развитие;
  - `ClimbingChecks`, `SportsChecks`, `StadiumMotionChecks`, `RaceStaminaChecks` — общий профиль лазания и полёта, правила Stamina (**не менять**);
  - `TamagochiGroundNavigationChecks`;
  - `ActivitySelectionChecks`, `PersonalityDecisionChecks`, `PersonalityModelChecks` — координатор сада;
  - `MemoryChecks`, `LearnedPreferenceChecks`;
  - `TamagochiExpressionIntegrationChecks` — слой выражений;
  - сценарные: `--mountain-check`, `--carry-check`, `--garden-navigation-check`, `--race-audit`.
- **Требуют дополнения:**
  - проверка предикатов способностей во всех режимах (2.1);
  - скорость прогулки спутников против `TamagochiWalkingPace` (2.3);
  - единая видимость (2.8);
  - единый обработчик подъёма — что все действия отменяются (2.10);
  - согласованность Energy-отдыха (2.14);
  - направление черт характера (2.2).
- **Могут закреплять устаревшие различия:**
  - `GreenhouseChecks.cs:52` — «Intelligent Tamagochi understand mechanics faster» требует, чтобы `PuzzleReasoning.ThoughtSeconds` уменьшалось с Intelligence. Противоречит принципу U.3 (Intelligence = качество оценки). Пересмотреть на U.3;
  - `DiscoveryChecks.cs:34` — длительность размышления по формуле находок; при U.3 перевести на общую формулу;
  - `KarateChecks.cs:19` — «Run primarily controls attack frequency» — ⚪ правило режима, оставить;
  - смоук-проверки, закрепляющие числовые константы ползания (`Run<50`), сохраняют смысл, но должны вызывать `TamagochiWalkingPace.Crawls`.
- **Падают и на исходном a913bdd** (не связаны с аудитом): смоук «Swimming Tamagochi got stuck against the ledge», `--wildlife-check` «Garden inventory did not reserve animal ownership», `--karate-audit` 45/48, раздел результатов `--race-audit` (`KeyNotFoundException`). Рекомендуется отдельная задача стабилизации (раздел 9).

## 9. Дорожная карта унификации Тамагочи

| Реализованный этап | Авторитетный результат |
|---|---|
| U.1–U.2 | Изолированные сценарии, единые базовые правила физических возможностей и движения. [Стабилизация](tamagochi-core-stabilization.md) |
| U.3 | Статистика, общая оценка кандидатов, размышление и интеграция исполнителей. [Приёмка](tamagochi-core-final-acceptance-u3-6.md) |
| U.4 | Один слот действия, резервирование, отмена, передача и совместные действия. [Итог U.4.5](tamagochi-core-lifecycle-final-u4-5.md) |
| U.5 | Восприятие, визуальные каналы, реакции и перепривязка. [Итог U.5](tamagochi-perception-presentation-u5-final.md) |
| U.6 | Физиология, потребности, состояния сна и переноски, обновление один раз на шаг. [Контракты](tamagochi-universal-physiology-u6.md) |
| U.7 | Социальные правила, память и опыт. [Контракты](tamagochi-social-memory-u7.md) |
| U.8 | Общие садовые исполнители и слой взаимодействия. [Итог U.8.5](tamagochi-interaction-layer-u8-5.md) |
| U.9.0–U.9.1 | Аудит и подключение экспедиции к взаимодействию, физическому профилю, физиологии и отдыху. [Итог U.9.1](tamagochi-expedition-core-u9-1.md) |
| U.9.2 | Один обычный кадр, допуск к решению и исполнение маршрута для Мори, жителей и спутников. [Итог U.9.2](tamagochi-unified-autonomy-u9-2.md) |
| U.9.3 | COMPLETE. Итоговая архитектура и полная приёмка на одной игровой сборке. [Финальный отчёт](tamagochi-core-final-architecture.md) |

**TAMAGOCHI CORE UNIFICATION COMPLETE — U.1–U.9.3 COMPLETE.**

### Историческое предложение U.2–U.12

Notion в этой сессии недоступен: коннектор не подключён. Ниже изменения, которые нужно внести в существующие задачи базы MoriGarden. Названия задач в Notion не проверены. Если тема уже стоит в другой задаче, требования переносятся туда; дубликаты не создаются.

| Этап | Содержание (уточнение) | Зависит от | Критерии готовности |
|---|---|---|---|
| **U.2** Физика и способности | `TamagochiAbilities`; пороги в Ability (плавание, полёт, прыжок); `Swim>=100` и `Run<50` только через предикаты; `Intelligence/990`→Ability; `ExpeditionTeam.Pace`→`TamagochiWalkingPace`; плавание и полёт гонки — модификаторы над общими формулами; гравитация и хват в профиле; оценка переправы вызывает функции профиля | — | grep: нет сравнений очков вне статистики; времена гонок и расход Stamina не изменились; проверки `--mountain-check`, `--race-audit`, `RaceStaminaChecks`, `SportsChecks` зелёные |
| **U.3** Мышление | общий `TamagochiOption`, `Appeal`, `Assess` (Intelligence = шум оценки), `ThinkTime` (Initiative/Energetic/Carefree/новизна), без паузы для привычного; перевод `ExpeditionDecisions`, `DiscoveryDecisions`, `ChooseCrossing`, `TamagochiPerchChoice`, `TamagochiSwimOuting`; таблица смыслов черт; предпочтения не из способностей | U.2 | шесть формул длительности заменены одной; `GreenhouseChecks:52` пересмотрен; проверка: одинаковый характер даёт одинаковую склонность к риску в разных режимах |
| **U.4** Навигация (предложение) | граф для сада, особые маршруты как связи графа; общий интерфейс контекста локации | U.2 | `--garden-navigation-check`, `--mountain-check` зелёные; ручные обходные точки `TamagochiPillarVisit` удалены |
| **U.5** Восприятие (предложение) | `TamagochiPerception.CanSee/Notice` с высотой глаз модели | U.3 | все проверки видимости через одну функцию |
| **U.6** Жизненный цикл и резервирование (предложение) | общий цикл действия; `TamagochiReservations`; единый `OnPickedUp`; `SwitchZone` отменяет через ядро | U.3 | один путь отмены при подъёме для Mori, жителей и спутников; проверка «все действия отменяются при подъёме и смене зоны» |
| **U.7** Позы и взгляд (предложение) | слой позы и взгляда по образцу слоя выражений | U.6 | один владелец позы за кадр; `--arm-check`, `--expression-integration-check` |
| **U.8** Потребности и отдых (предложение) | методы `PetState` для отдыха, игры, огорчения; сон в экспедиции по `TamagochiNeeds` | U.6 | нет прямой записи Joy/Fun/Energy в контроллерах |
| **U.9** Переноска и выносливость | как задано: выносливость при переноске (+ согласование с 1.10); единая проверка места опускания (`ClearSetDown` + `SafeCompanionPoint`) | U.6 | `--carry-check` зелёный |
| **U.10** Социальное (предложение) | социальные действия экспедиции на общем цикле и `TamagochiSocialPartnerScorer` | U.6 | экспедиционная прогулка и отдых используют те же правила, что сад |
| **U.11** Память и опыт (предложение) | опыт за вылазки и падения; страх как данные памяти; единые часы | U.3, U.6 | вылазки и падения оставляют записи; один источник времени для памяти |
| **U.12** Слияние Mori и жителей (предложение) | один цикл автономии для `MoveFriend` и `GardenEgg.AdvanceTamagochi`; Mori отличается только взаимодействием с игроком | U.2–U.8 | одна реализация; все сценарные проверки сада зелёные |
| **Новая задача** Стабилизация проверок | четыре проверки, падающие на a913bdd (раздел 8) | — | смоук, wildlife, karate-audit и результаты race-audit зелёные |

Порядок обоснован зависимостями: U.2 (правила) → U.3 (решения на правилах) → U.6 (цикл, на который переводятся действия) → остальное. U.12 последним: слияние двух копий цикла проще, когда все шаги уже общие.

Позднейшая реализация распределила исходные предложения между U.4–U.9.2. В частности, общий обычный кадр сада и экспедиции, допуск к выбору и владение наземным маршрутом вошли в U.9.2. Номера и формулировки исторической таблицы отражают первоначальный план.

## 10. Средства запуска (выполнено на U.1)

- **`Play.cmd`** — только игра; **`TamagochiEditor.cmd`** — только редактор. Оба уже были в корне и переносимы (пути от `%~dp0`). Переиспользованы.
- **Исправлено в `TamagochiEditor.cmd`:** раньше при отсутствии `pythonw` окно молча не появлялось. Теперь скрипт пробует `pythonw`, затем `pyw -3`, а при неудаче показывает понятное сообщение.
- **Иконки:** `Assets/Icons/moriGarden.ico`, `Assets/Icons/tamagochi-editor.ico`, генератор `Tools/make_launcher_icons.py`. Папка скрыта от импорта Godot (`.gdignore`).
- **Ярлыки рабочего стола** (`MoriGarden.lnk`, `Tamagochi Editor.lnk`) — локальные, в репозиторий не добавляются: содержат абсолютные пути и локальную папку сохранения. Они вызывают переносимые скрипты с той же папкой сохранения, что и существующий совместный ярлык «MoriGarden + Tamagochi Editor», поэтому редактор подключается к игре. Совместный ярлык сохранён.

## 11. U.1A — стабилизация проверок (выполнено)

| Проверка | Первопричина | Тип | Исправление |
|---|---|---|---|
| смоук «Swimming Tamagochi got stuck against the ledge» | c1ba9d6 дал валунам у подножия террас столкновение (`StoneCollision(skirt, climbable:true)`); скольжение вдоль берега в `TamagochiMotion` при упоре разворачивалось назад и запирало пловца между двумя валунами | логика игры | при упоре пловец обходит камень (касательная + нормаль), разворот только если обход тоже занят |
| смоук: подъём малыша и подъём Mori | рядом лежат половинки скорлупы, они ближе как цель для подъёма | устаревший тест | проверка встаёт со стороны, где нет скорлупы, и утверждает, что ближайшая цель — нужный Тамагочи |
| смоук: погремушка | выбор игрушки — взвешенная случайность (8e4313f, fe8fd6f), около 18 % выпадает машинка | нестабильный тест | статистическая проверка на 300 выборках (любимая ≥ 65 %), затем повтор выбора до погремушки |
| смоук: ноги при ползании | тест читал `foot.Rotation.X` (углы Эйлера), а IK ползания (49d7f12) пишет кватернионы | устаревший тест | проверка по реальным концам конечностей (`CrawlContactDiagnostics`) |
| смоук: бюджет лугового покрытия | 028de8b собрал траву в пакеты по ячейкам 24 м | устаревший тест | новые границы: 15–55 видов, ≤ 150 отдельных мешей, в среднем ≥ 8 экземпляров на пакет |
| смоук: прибрежная прогулка | проверка старше пауз Wander и прибрежного отдыха | устаревший тест | подпроверка идёт с `navigationWanderOnly=true` и потом восстанавливает его |
| `--wildlife-check` «did not reserve animal ownership» | список сумки заполняется, только когда сумка открыта; `Selected` был −1 | тестовое окружение | проверка открывает сумку перед выбором; логика владения верна |
| `--karate-audit` 45/48 | 301d376: `ClampSportLimbs` (FootLift 0.055) срезал подъём стоп клипа сидения (0.099), голова сидящего поднялась 0.178 → 0.194 | логика игры (поза) | стопы сидения и медитации наклонены в суставе (−112° / −100°), лимиты не ослаблены; 48/48, `--arm-check` по строкам карате в пределах |
| `--race-audit` `KeyNotFoundException` | ползущий Тамагочи без Stamina финиширует за ~637 с, а аудит ждал 600 с и читал ещё не готовые результаты; гонка закрывается по своему `TimeLimit` | тестовое окружение | аудит ждёт собственный лимит гонки; `MORI_RACE_ONLY=results` запускает только часть результатов |

Правила Stamina, гонок и `GreenhouseChecks.cs:52` не менялись. Ни одна проверка не удалена и не ослаблена.

**Найдено и оставлено на потом:**
- `--arm-check`, строка «getting up from a crawl»: смещение PaddleR 1.6–1.7 см при лимите 1.2 см у всех 5 тестовых Тамагочи. Падает уже на HEAD до U.1A, к карате не относится. Предлагается в U.7 (позы и ползание, 49d7f12).
- Луг: 414 из 731 пакетов содержат меньше 3 экземпляров. Это вопрос производительности, а не ошибка; кандидат на укрупнение ячеек.
- `Tests/test_tamagochi_editor_stats.py::test_unrelated_patch_does_not_replace_personality` падает на HEAD: устаревшее приспособление без `selected` (проверка в `apply()` добавлена позже).

## 12. U.1A — звёзды игрока в Tamagochi Editor (выполнено)

- **Где хранятся:** только `PetState.Stars` корневого состояния профиля, вторая система хранения не создавалась. Верхняя граница `PetState.MaxStars = 999 999 999` оставляет запас до `int.MaxValue`, чтобы награды не переполняли баланс.
- **Мост:** отдельный запрос `{"session","id","player":{"stars":N}}`. Он не передаёт и не перезаписывает `PetState`. Игра принимает только целое число JSON в пределах 0…`MaxStars`; дробные, отрицательные, строковые значения, лишние поля и запросы с чужой сессией отклоняются. Повторный `id` не применяется. Из обычных правок Тамагочи поле `Stars` исключено, поэтому устаревший снимок его не перезапишет. Снимок публикует `player.stars` и `player.maxStars`.
- **Игра:** после принятия выполняется обычный `Save()` и `UpdateUi()`; магазин сразу видит новый баланс. Покупки и награды попадают в редактор со следующей публикацией.
- **Редактор:** блок «Player» под списком Тамагочи, не зависит от выбранного Тамагочи. Кнопка «Set Stars» активна только при «Connected» и без ожидающего запроса. Ввод проверяется до отправки. Набранное значение не перетирается обновлениями и никогда не отправляется само; при отключении баланс скрывается.
- **Проверки:** `--player-stars-check` (`MORI_STARS_INPUT`, 21 проверка на копии сохранения) и `Tests/test_tamagochi_editor_player.py` (6 тестов).
- Notion недоступен из этой среды (нет коннектора), поэтому итоги U.1A записаны здесь, в разделах 11–12.
