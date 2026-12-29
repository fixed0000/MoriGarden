U.7 COMPLETE — U.8 READY

# U.7 — Социальное поведение, память и опыт (Tamagochi Core)

Этап U.7 сводит социальное поведение и память Мори, жителей сада (`GardenEgg`) и спутников
экспедиции (`ExpeditionCompanion`) к одному контракту `TamagochiSocial`. Остальное не менялось:
коэффициенты физиологии U.6, формулы развития характеристик, врождённая личность, физика
движения, полёта, прыжка и мяча, навигация, спортивная Stamina, правила соревнований, музыка,
геометрия и формат сохранения. Мори, жители и спутники не объединены — это задача U.8.
Каждый из трёх адаптеров вызывает одни и те же социальные контракты и контракты памяти.

Основа — `main` на `f2b657d`: U.6 (`b9b550f`), серия U.6 FIX Codex (`b131137`…`705d724`),
отчёт `52cf137` и «Плавание и барахтанье» `f2b657d`. Логи лежат в `artifacts/u7`.

## 1. Приёмка U.6

Чистая сборка `b9b550f` (отдельная рабочая копия, detached):

| Проверка | Результат |
|---|---|
| `dotnet build` | 0 ошибок |
| C# | 1264 проверки, все PASS |
| `--decision-engine-check` | 12 000 решений, `DECISION_ENGINE_OK 319`, хеш `93A0FB88…072A` совпал |
| Python | 114 тестов, OK |
| `--physiology-check` | `PHYSIOLOGY_OK` |

Те же сцены на `9f06f35` (база U.5) и на `b9b550f` (`artifacts/u7/accept.txt`):

| Режим | `9f06f35` | `b9b550f` |
|---|---|---|
| TamagochiArmReview `--arm-check` | 5 FAIL «a limb's attachment point moved away from the body surface» | те же 5 FAIL |
| `learned-editor-check`, 3 запуска | FAIL, FAIL, OK | FAIL, OK, OK |
| `needs-check` без `--needs-debug` | FAIL «Developer view lost a pet or emotional state» | тот же FAIL |

**Почему `learned-editor` падал в U.5, а в таблице U.6 он зелёный.** Это лотерея, а не
исправление. После правки из редактора (rebind) `TamagochiToyAutonomy.For(tamagochi).Random` создаётся
заново как `new Random()` без сида. Погремушка выигрывает с весом ×2.15, но не всегда, и
проверка «выбор цели не разворачивается после правки через IPC» иногда падает. Codex уже
описал это в разделе U.6 FIX: 3 из 4 запусков упали на `9f06f35`, 3 из 5 прошли на финальной
сборке. Наши три запуска повторяют картину на обеих базах. В таблице U.6 стоял удачный запуск.

**`needs-check` без флага** падает одинаково на `9f06f35` и на `b9b550f`. Исправление пришло
позже, в `9b14f68` (U.6 FIX: сцена сама строит панель). На текущем `main` режим зелёный
(раздел 10).

**Вывод.** U.6 ничего не сломал: все расхождения одинаковы на базе U.5 и на U.6. U.7 начат.

## 2. Карта дублирования (до U.7, код `f2b657d`)

| Что | Сад | Экспедиция | Стадион | Находки (изучение в экспедиции) |
|---|---|---|---|---|
| Выбор партнёра | `SocialPartnerSelection.Select` → `TamagochiSocialPartnerScorer` (отношение 0.20, память 0.25, близость, повтор ×0.85), сидированный RNG каждого Tamagochi. Фильтр у каждого исполнителя свой: `introductions.CanStart`, `InvitationAvailable` + `CanStart` прогулки/отдыха/приветствия, мяч (`<7 м`, `CanInvite`, маршрут), музыка (`Compatible`, `Clear`) | **свой путь**: `ExpeditionTeam.Decide` фильтрует `<9 м`, `Met`, `ScoreFrom≥0` в обе стороны, затем `m.Random.NextDouble()·(1+PartnerBias)`. Скорер не вызывался, видимость не проверялась | нет партнёров (забег и карате — соревнование, не социальное действие) | пригласить можно, если пара знакома, оба направления ≥0, напарник рядом и свободен |
| Условия начала | `CasualReady`, `SocialLeaseable`, `socialReactions.Invite` (согласие получателя), `CanStart` исполнителя | `ExpeditionDecisions.Choose(friends>0)`, безопасная точка встречи, маршрут обоих | — | `ReadyForDiscovery`, приглашение напарника |
| Длительность и удержание | у исполнителя: знакомство 2.6 с рукопожатия, приветствие Approach≤3 с → Exchange 2 с → React 1 с, прогулка 15…35 с, отдых до подъёма | `25 + время пути`; прогулка: `SocialApproach<55` удерживает, `SocialContact≥3 с` у цели, затем маршрут пары и `HoldSocial(travel+8)`, `WalkedTogether` | — | период изучения |
| Отказ и прерывание | `TamagochiSocialReactions.Invite` (отказ получателя), `TamagochiSharedAction` U.4 (подъём игроком, смена зоны, сон, отказ занятого партнёра) | `TamagochiSharedAction` U.4, `SetIntent` закрывает прошлое действие `PeriodElapsed`/`Interrupted`, `Hold`, `End(reason)` | — | `Discoveries` отменяет сессию изучения |
| Запись памяти и опыта | знакомство: `TamagochiExperience.Together(Introduction)`; мяч и музыка: `CompleteShared` (Pleasant 0.65/0.55); **отдых рядом — ничего**; прогулка и приветствие — ничего | **отдых рядом — `Together(SharedRest)` каждый кадр, пока оба лежат ближе 2 м** (повтор отсекал только 120-секундный ключ `Record`); прогулка — ничего | `Visit("stadium")`, `SportsProgress` (участие, победа, кубок, неудача) | `HelpReceived`/`HelpGiven`, `Together(SharedStudy)`, `Study` |
| Отношения (SocialLink, Bond) | знакомство: `Met=Introduced`, `Score += 4+(Soc_a+Soc_b)/38` прямо в исполнителе; примирение: `SetScoreFrom+1` для отрицательных направлений в `TamagochiSocialReactions`; ухаживание: `Partner=true`, `Score=max(Score,55)` в `PairTamagochi`; Bond — только от игрока | дружба +1 за каждые 5 приятных записей с партнёром (`Together`, relationship=true) | — | `SetScoreFrom + ShareSuccess` прямо в `DiscoverySystem` |
| Источник времени | `History.Seconds` (память); `GardenSeconds` (кулдауны пар и приглашений); локальные часы `TamagochiPillarVisit` и маршрутов `TamagochiWander` | `History.Seconds`; `Expedition.ExplorationSeconds` (кулдауны находок 120/600 с) | `History.Seconds` | `ExplorationSeconds` |

Подтверждённые пробелы памяти до U.7:

- насест, высота, скальный маршрут и полёт не оставляли следа;
- падения и жёсткие приземления меняли только Joy (U.6 `TamagochiImpact`);
- подъём игроком следа не оставлял. Бросок уже оставлял одну запись через
  `ChangeRelationship(-1.25)` → `"player-care"` Unpleasant с игроком в участниках, но без места;
- страх существовал только как эмоция Afraid и как отрицательный `ObjectBias` неудачного изучения.

**Часы.** Проверено по коду (поведение в скобках):

- `History.Seconds` растёт только в `TamagochiPhysiology.Apply` (через `Step`). На паузе, при
  выборе команды, на стадионе и во время перехода `_Process` и `_PhysicsProcess` выходят рано,
  и часы стоят. Переход между зонами их не сбрасывает. Rebind (`KeepCurrentRuntimeFrom`)
  передаёт физиологию и выводит старое состояние из обращения, поэтому удвоения нет.
- `Expedition.ExplorationSeconds` растёт в `DiscoverySystem.Step` только во время похода.
  На паузе стоит, между походами сохраняется, на rebind не реагирует: он лежит в корне
  сохранения, а не в Tamagochi.
- `GardenSeconds` растёт в `GardenGame.LifeCycle`. На паузе стоит, общий для сада.
- Часы `TamagochiPillarVisit` и таймеры маршрутов `TamagochiWander` принадлежат адаптеру, а не
  `PetState`. Rebind их не трогает, пауза их останавливает.

## 3. Архитектура

```
 исполнитель (сад / экспедиция / изучение / ухаживание)
        │ «совместное действие закончилось так-то»            ┌───────────────────────────┐
        ▼                                                      │ TamagochiSocial (Godot-free)   │
 TamagochiSharedAction (U.4) ── Concluded(session) ──────────────► │  • Eligibility / Choose   │
        │                                                      │  • семантические события  │
 физические события (TamagochiImpact U.6, TamagochiPillarVisit)         │  • журнал, отказы         │
        │ TamagochiExperienceSite(area, place, source)              │  • реестр событий (дедуп) │
        ▼                                                      └────────────┬──────────────┘
 TamagochiExperience (Excursion / HardLanding / Bumped)                          │
        │                                                                   ▼
        └──────────────────────────► TamagochiMemory.Record ◄──── TamagochiExperience.Together
                                      (History.Seconds — единые часы)
```

- **Выбор партнёра** — один путь для всех режимов: `TamagochiSocial.ChoosePartner`. Сначала
  фильтр допуска `Eligibility`: каждый исключённый кандидат получает причину. Потом общий
  `TamagochiSocialPartnerScorer` через сидированный `SocialPartnerSelection` того Tamagochi, который
  выбирает. Контекст передаёт только значения правил (`SocialContextRules`) и факты о
  кандидатах (`SocialCandidateFacts`: расстояние, свобода, видимость через `TamagochiPerception`,
  достижимость, безопасность, запрет исполнителя).
- **Совместные действия** остаются на цикле U.4: `TamagochiSharedAction` и `TamagochiActionLifecycle`.
  У реестра `TamagochiSharedSessions` появился крючок `Concluded`: он вызывается один раз, когда
  сессия покидает индекс. Свойство `CompletedTogether` означает, что все участники дошли до
  естественного конца (`Success`/`PeriodElapsed`).
- **Отношения и память** меняются только семантическими методами `TamagochiSocial`. Каждый вызов
  несёт идентификатор события. Повтор с тем же идентификатором игнорируется и считается в
  `SocialDuplicates`. Разные законные события одного действия учитываются все.
- **Физический опыт** проходит через `TamagochiExperience` с местом и объектом
  (`TamagochiExperienceSite`). Страх — это отрицательные записи с местом или объектом. Они гаснут
  по общему правилу `Influence` и влияют на выбор через существующий фактор Experience
  движка решений U.3.

## 4. Контракты

### `TamagochiSocial` (`Scripts/TamagochiSocial.cs`)

| Метод | Что пишет | Значения |
|---|---|---|
| `Eligibility`, `Eligible` | ничего (только причины) | причины: Self or invalid, запрет исполнителя, Busy or already paired, Out of range, Not visible, Not reachable, Unsafe ground, Not acquainted, Negative relationship |
| `ChoosePartner` | `SocialSelection.LastEligibility/LastContext/LastCandidates/LastChosenPartner` | скорер U.2 без изменений |
| `Introduce` | `Met=Introduced=true`, `Score += 4+(Soc_a+Soc_b)/38`, `Together(Introduction)` обоим, недавний партнёр | как в U.2 |
| `SpentTimeTogether(SharedRest)` — отдых лёжа рядом в экспедиции | `Together(SharedRest)` обоим + дружеский кредит (+1 за каждые 5 приятных записей) | как в экспедиции U.2 |
| `SpentTimeTogether(RestBreak)` — короткий отдых рядом в саду | только недавний партнёр | правило U.4: «совместный отдых не меняет память, отношения, личность, предпочтения и привычки» |
| `SpentTimeTogether(Ball/Music)` | `CompleteShared`: Pleasant 0.65/0.55 каждому, привычка Socialize | как в U.4 |
| `SpentTimeTogether(CompanionWalk/Greeting)` | только недавний партнёр | как раньше: ни памяти, ни отношения |
| `Helped` | `HelpReceived`/`HelpGiven` 0.7/0.65, рост Kindness запрошен (Kindness врождённая — `Grow` его не меняет) | как раньше |
| `SharedStudy` | `Together(SharedStudy)` без кредита, `SetScoreFrom + ShareSuccess` | как раньше |
| `Reconciled` | `+1` каждому отрицательному направлению | как раньше |
| `BecamePartners` | `Partner=true`, `Score=max(Score,55)` | как раньше |
| `Refused` | `LastRefusal` + одинаковая запись журнала у обоих | значения отказа остаются в `TamagochiSocialReactions` |
| `Interrupted` | одинаковая запись журнала у всех участников; памяти нет | — |

`SocialContextRules`: `Garden` — без своих порогов (их передают исполнители как `Blocked`);
`Expedition` — 9 м, знакомство, ни одно направление не отрицательно.

### Физический опыт (`TamagochiExperience`)

| Событие | Запись | Источник (объект) | Место |
|---|---|---|---|
| Завершённая вылазка на насест (столб или скальный маршрут, с полётом вниз или без) | Pleasant 0.40 / 0.45 | `perch-<pillarN|rocks>` | вершина или старт маршрута |
| Жёсткое приземление (в том числе падение с уступа) | Unpleasant −0.45 / 0.50 | `perch-<…>` во время вылазки и 3 с после, иначе `hard-landing` | точка приземления |
| Удар о камень в полёте | Unpleasant −0.35 / 0.45 | `perch-<…>` или `rock-bump` | точка удара |
| Бросок игроком | существующая запись `ChangeRelationship` → `player-care` (Unpleasant −0.6 / 0.45, участник — игрок) | — | — (вторую запись U.7 не добавляет) |

Вызовы идут из общего `TamagochiImpact` (U.6) с необязательным `TamagochiExperienceSite` и из
`TamagochiPillarVisit.FinishAction(Success)`. Без места реакция U.6 прежняя (проверено).

### Страх как данные памяти

`TamagochiPerchChoice.Pick` добавляет к каждому варианту фактор Experience:
`вес·0.5·ObjectBias("perch-<ключ>", зона)`. Это существующий `TamagochiObjectBiasScorer`:
успехи ×0.10, неудачи ×0.24/(1+успехи), ограничение ±0.25. Затухание общее —
`Importance·0.5^(Δt/(1800+Importance·18000))`. Без воспоминаний о насесте фактор равен 0,
и вес не меняется. Отрицательные записи с местом уменьшают `PlaceBias` экспедиции (U.3).
Параллельного механизма нет. Врождённая личность не меняется, рост черт ограничен +8, и
Curiosity с Kindness не растут — это проверено.

### Единые часы памяти

Часы памяти одни — `History.Seconds` (раздел 2). Метка каждой записи (`FirstAt`/`LastAt`)
и каждой строки журнала — это `History.Seconds`. `ExplorationSeconds`, `GardenSeconds`, часы
`TamagochiPillarVisit` и таймеры `TamagochiWander` — локальные таймеры исполнения конкретного
контекста. Они не используются для памяти Tamagochi.

### Редактор (только чтение)

- Вкладка памяти (`TamagochiMemoryDiagnostics`, U.5) уже показывает последние записи с
  источником, зоной и метками `firstAt`/`lastAt` по часам памяти.
- Вкладка социальных предпочтений (`tools/tamagochi_editor.py`) теперь показывает:
  - последний фильтр допуска с контекстом и причиной для каждого кандидата;
  - последний отказ;
  - журнал социальных событий: часы памяти, событие, вид действия, партнёр, деталь.

  Разбор оценки по каждому партнёру (отношение, память, вес, финальный вес) был там и раньше.

### Сохранение

Формат не менялся. Новых `TamagochiMemoryKind` нет. Реестр событий и журнал помечены
`[JsonIgnore]`. Проверено:

- загрузка → сохранение → загрузка сохраняет записи и отношения;
- сохранение без данных U.7 читается как раньше;
- в JSON нет `SocialLedger` и `Journal`.

## 5. Мигрированные потребители

| Потребитель | Было | Стало |
|---|---|---|
| `TamagochiIntroductions` | `Met/Introduced/Score` + `Together` в исполнителе | `TamagochiSocial.Introduce(… "introduction-"+session)` |
| `TamagochiCasualSocial` | только `PositiveContact` и недавний партнёр в runtime | плюс `SpentTimeTogether(Greeting, "greeting-"+session)` |
| `TamagochiCompanionWalk` / `TamagochiCompanionWalkPolicy.End` | `PositiveContact(4)` + недавний партнёр | `PositiveContact(4)` (физиология) + `SpentTimeTogether(CompanionWalk, "walk-"+session)` |
| `TamagochiSharedRest` | `PositiveContact(4)` + недавний партнёр, без памяти | `PositiveContact(4)` + `SpentTimeTogether(RestBreak, "rest-"+session)` — по-прежнему без памяти |
| `TamagochiBallGame` | `CompleteShared` | `SpentTimeTogether(Ball, "ball-"+contactSession)` |
| `ToyCar` (ансамбль) | `CompleteShared` | `SpentTimeTogether(Music, "music-"+habitSession)` |
| `TamagochiSocialReactions` | `SetScoreFrom+1` в `Complete`, отказы без следа | `Reconciled(… "reconcile-<gen>-<n>")`, `Refused` при отказе получателя |
| `GardenCourtship` / `PairTamagochi` | `Partner=true; Score=max(…,55)` | `BecamePartners` (исключение, см. раздел 8) |
| `DiscoverySystem` | `HelpReceived/HelpGiven` и `SetScoreFrom` прямо | `Helped` + `SharedStudy` с одним идентификатором события изучения |
| `ExpeditionTeam.Decide` | свой фильтр + `m.Random·(1+PartnerBias)` | `Eligible`/`ChoosePartner` с `SocialContextRules.Expedition` и видимостью `TamagochiPerception.SeesPeer` |
| `ExpeditionTeam.Step` (отдых) | `Together(SharedRest)` каждый кадр контакта | контакт отмечается, запись — один раз в `Concluded`, если оба закончили естественно |
| `ExpeditionTeam.Step` (прогулка) | `WalkedTogether` → только событие PositiveSocial | то же + отметка контакта; завершение → `SpentTimeTogether(CompanionWalk)` |
| `GardenGame.SharedSessions` | — | `Concluded` → `Interrupted` всем участникам для всего, что не закончилось `Success` |
| `TamagochiImpact` / `GardenEgg` / `MoriMovement` / `ExpeditionCompanion` | реакция U.6 | та же реакция + `TamagochiExperienceSite` → `HardLanding`/`Bumped` |
| `TamagochiPillarVisit` / `TamagochiPerchChoice` | без следа; вес без опыта | `Excursion` при `Success`; фактор Experience из `ObjectBias` |

**SocialContact, HoldSocial, WalkedTogether** остаются параметрами маршрута экспедиции.
`SocialContact` (3 с у цели) и `HoldSocial(travel+8)` задают место, длительность и маршрут
прогулки в открытом поле. В саду ту же роль играют фазы `TamagochiCompanionWalk`. Это физика
исполнения, а не правило социального контракта. `WalkedTogether` сбрасывается в `SetIntent`,
поэтому факт «пара действительно пошла вместе» теперь хранится по идентификатору сессии
(`walkContact`), а не в флаге.

## 6. Проверки

**C# (`Tests/TamagochiSocialMemoryChecks.cs`, 27 проверок; всего 1323, все PASS; хеш 12 000 решений — `DECISION_ENGINE_OK 319`).**

- Сад и экспедиция выбирают одних и тех же партнёров на одинаковых входах: 60 выборов
  совпали, выбор не вырожден.
- Допуск отделён от оценки:
  - у каждого исключённого кандидата своя причина;
  - исключённые не доходят до скорера;
  - оценка кандидата не зависит от фильтра;
  - без допущенных кандидатов партнёра нет.
- Каждое событие отношений учитывается один раз:
  - знакомство (+4 при общительности 0);
  - примирение: повтор не считается, второе отдельное — считается;
  - мяч: повтор колбэка — дубликат;
  - ухаживание (55);
  - прогулка и садовый `RestBreak` — только недавний партнёр, без памяти.
- У трёх ролей одинаковые записи жёсткого приземления, броска и вылазки. Совместный отдых
  записан по одному разу каждому, одинаково при любой паре ролей. Прерывание одинаково
  отражается у обоих и не пишет памяти.
- Единые часы:
  - растут только через шаг физиологии;
  - пауза и повторный шаг их не двигают;
  - при переходе зоны нет ни сброса, ни двойного хода;
  - после rebind часы идут только у преемника.
- Затухание страха: отрицательные `ObjectBias` и `PlaceBias` гаснут по `Influence`, страх
  привязан к своему объекту и снижает вес варианта через фактор Experience. Без памяти вес
  прежний. Личность от падений не меняется.
- Предел роста черт: Sociability ≤ +8 за 40 партнёров; Kindness и Curiosity не растут.
- Миграция: загрузка → сохранение → загрузка без потерь; старое сохранение читается; данных
  времени выполнения в JSON нет.

**Сцена `--social-memory-check`.** Мори, настоящий житель `GardenEgg` и два спутника через
настоящие адаптеры и исполнители (`artifacts/u7/final2-reg-a/social-memory-check`). Все проверки PASS:

| Сценарий | Роли | Результат по ролям |
|---|---|---|
| знакомство | Мори + житель | одна `Introduction` у каждого, записи равны; +8 в обе стороны; повторный колбэк ничего не меняет |
| прогулка в саду | Мори + житель | Success/Success; записей нет у обоих; недавний партнёр и строка журнала одинаковы |
| отдых рядом в саду (`RestBreak`) | житель приглашает Мори | записей нет у обоих (правило U.4), одинаковые недавний партнёр и строка журнала; повторный колбэк — дубликат |
| отказ партнёра | Мори → житель (Energy 40) | одна строка «Refused: Needs food or rest» у обоих; без памяти и изменения отношения |
| подъём партнёра посреди прогулки | Мори поднят | «Cancelled: Picked up by player» у обоих; памяти нет |
| уход из зоны | отдых, смена зоны | «Cancelled: Zone changed» у обоих; памяти нет |
| падение с уступа | Мори, житель, спутник | одна `Unpleasant\|hard-landing` −0.45/0.5 с местом у каждого, записи равны |
| полёт с балкона | Мори, житель | одна `Pleasant\|perch-rocks` 0.4/0.45 у обоих; `ObjectBias("perch-rocks")>0` |
| отдых лёжа рядом в экспедиции | спутник + спутник | по одной `SharedRest\|rest-<зона>` 0.6/0.65, равны, записана один раз в конце сессии |
| прогулка в экспедиции | спутник + спутник | недавний партнёр, записей нет — как в саду |
| подъём посреди отдыха (экспедиция) | спутник поднят | «Interrupted: picked up» у обоих; `SharedRest` нет |
| конец похода | прогулка, `team.End` | «Cancelled: Trip ended» у обоих; памяти нет |
| повторный колбэк | знакомство, отдых | второй вызов ничего не меняет, `SocialDuplicates+1`; повторный `Ended` сессии ничего не делает |

## 7. Расширяемость

- **Новый контекст** (например, будущий пляж в U.8). Нужно:
  - задать `SocialContextRules("beach", радиус, знакомство, неотрицательность)`;
  - собрать `SocialCandidateFacts` (расстояние, видимость, достижимость, безопасность);
  - вызвать `ChoosePartner`;
  - установить `TamagochiSharedSessions.Concluded`, который вызывает
    `SpentTimeTogether`/`Interrupted`.

  Правила записи и значения писать заново не нужно.
- **Новое совместное действие.** Нужно:
  - добавить значение в `TamagochiSocialActivity` и ветку в `SpentTimeTogether`, только если у
    действия особая запись;
  - сопоставить тип сессии в `ActivityOf`.
- **Новое физическое событие** — метод в `TamagochiExperience`, принимающий `TamagochiExperienceSite`.
  Страх и симпатия появятся сами через `ObjectBias`/`PlaceBias`.
- Единый адаптер U.8 будет вызывать те же методы. Сейчас их вызывают три адаптера и
  исполнители.

## 8. Исключения

- **Ухаживание (`GardenCourtship`) остаётся вне цикла U.4.** Пару устраивает игрок: он
  ставит распустившегося Tamagochi рядом с другим. Это анимация на 7.68 с без слота действия и без
  выбора партнёра. Чтобы перевести её на `TamagochiSharedAction`, нужно правило отказа, прерывания
  и согласия партнёра, а сейчас ухаживание не прерывается и не отказывается. Это изменение
  правил, поэтому в U.7 его нет. Запись отношения уже идёт через семантический
  `BecamePartners` с прежними значениями и защитой от повтора. Позиция в цикле — U.8.
- **Отдых рядом в саду и в экспедиции — два разных вида действия.**
  - Садовый `TamagochiSharedRest` — короткая пауза бодрствуя (10–25 с, подъём, облегчение
    `PositiveContact(4)`). Для него в U.4 опубликовано и проверяется `shared-rest-shells-check`
    правило: «совместный отдых не меняет память, отношения, личность, предпочтения и
    привычки».
  - Экспедиционный — отдых лёжа рядом. С U.2 он пишет `SharedRest` и дружеский кредит.

  В первой попытке U.7 саду дали память, и `shared-rest-shells-check` упал: облегчение
  потребностей стало двойным, и сломалось правило U.4. Поэтому это разные виды
  (`RestBreak` и `SharedRest`) в одном контракте, и значения обоих прежние. Слить их — смена
  правил; решение за U.8 или U.9.
- **Бросок игроком** не получил отдельной записи. Он уже записывается один раз через
  отношение к игроку (`player-care`, участник — игрок). Вторая запись с местом посчитала бы
  одно событие дважды. Место броска останется пробелом, пока `ChangeRelationship` не научится
  принимать место (вне рамок U.7: это поле физиологии U.6).
- **Подъём игроком без броска** памяти не пишет, как и раньше. Это не «неприятное событие», а
  уход за Tamagochi. Прерванное подъёмом совместное действие видно в журнале у обоих участников.
- **Достижимость в экспедиции** проверяется для точки встречи уже выбранной пары: точка
  зависит от обоих. Фильтр допуска получает `Reachable=true`, а неудачный маршрут, как
  раньше, переводит Tamagochi в Observe с причиной «Social route no longer reachable».
- **Стадион** социальных действий не содержит. Его записи (`Visit`, `SportsProgress`) идут по
  тем же часам памяти и не менялись.

## 9. Симуляции

Сиды 1450, 31 и 172. База — `f2b657d`, после — `0bbf982`. На обе сборки наложен один и тот
же патч проб `GardenGame.SocialSimProbe`/`ExpeditionSimulationLifecycle` (только чтение):
партнёры каждой совместной сессии, виды памяти и итоговые отношения. Данные:
`artifacts/u7/sims-expedition.txt` и `artifacts/u7/sims-garden.txt`, исходные JSON — в
`artifacts/u7/sim` и в базовой копии.

Садовые прогоны «после» выполнены на сборке до исправления `RestBreak`. Ни в одном садовом
прогоне не было совместного отдыха (`SharedRest Completed 0, Cancelled 0` в обеих сборках),
поэтому исправление на них не влияет.

**Экспедиция, 3 × 600 с.**

| Сид | Сборка | Social / Rest (намерения) | Пары (сессии) | Память | Отношения | repeatedThinking / orphanLeases / doubleLease |
|---|---|---|---|---|---|---|
| 1450 | база | 20 / 18 | main+1 ×3, 1+2 ×7, изучение 1+2 ×1 | AnimalSeen 3, FirstVisit 3, IndependentStudy 4 | 61 / −6 / 39 | 0 / 0 / 0 |
| 1450 | после | 26 / 13 | main+1 ×5, 1+2 ×8 | AnimalSeen 3, FirstVisit 3, IndependentStudy 6, SharedStudy 2 | 61 / −6 / 39 | 0 / 0 / 0 |
| 31 | база | 24 / 15 | main+1 ×3, main+2 ×4, 1+2 ×5 | AnimalSeen 2, FirstVisit 3, IndependentStudy 2 | 54 / 26 / 39 | 0 / 0 / 0 |
| 31 | после | 26 / 14 | main+1 ×6, main+2 ×6, 1+2 ×1, изучение ×1 | AnimalSeen 4, FirstVisit 3, IndependentStudy 5 | 54 / 26 / 39 | 0 / 0 / 0 |
| 172 | база | 12 / 15 | main+1 ×2, 1+2 ×4 | AnimalSeen 3, FirstVisit 3, IndependentStudy 2 | 36 / −5 / 62 | 0 / 0 / 0 |
| 172 | после | 14 / 16 | 1+2 ×7 | AnimalSeen 3, FirstVisit 3, IndependentStudy 2 | 36 / −5 / 62 | 0 / 0 / 0 |

Отказов (`Shared.Refused`) нет ни в одном прогоне. Отдыха лёжа парой не было ни в одной
сборке (стартовая энергия высокая), поэтому записей `SharedRest` нет нигде.

Объяснение различий:

- **Распределение партнёров (объявленное изменение).** Раньше экспедиция выбирала
  `m.Random·(1+PartnerBias)`, теперь — общий скорер с генератором выбирающего Tamagochi. Скорер
  учитывает отношение (0.20) и близость.
  - В сиде 172 пара 1+2 (62) вытеснила main+1 (36); main+2 (−5) недопустима в обеих сборках.
  - Выбор больше не тянет `m.Random`, поэтому дальнейшие решения экспедиции идут по другой
    последовательности случайных чисел. Отсюда сдвиги намерений, изучений и
    AnimalSeen/IndependentStudy. Это следствие объявленной смены генератора, а не ошибка:
    правила изучения не менялись, а `StaleCompletions=0`.
- **Отношения равны в каждом сиде.** Ни одна прогулка не пишет значений, отдыха парой не было.
- **Блокировки и повторы:** `repeatedThinking=0`, `orphanLeases=0`, `doubleLeaseTicks=0` везде.

**Сад, 3 × 1800 с.**

| Сид | Сборка | Входы в действия | Пары | Pleasant | Остальная память | Отношения | Ball RepeatedThinking / LegacySocialCancels |
|---|---|---|---|---|---|---|---|
| 1450 | база | Ball 6 | — | 25 | FirstVisit 3 | — | 0 / 0 |
| 1450 | после | Ball 6 | — | 34 | FirstVisit 3 | — | 0 / 0 |
| 31 | база | Ball 3, Introduction 2 | Introduction ×1 | 27 | FirstVisit 3, Introduction 2 | 6 / 6 | 0 / 0 |
| 31 | после | Ball 4, Introduction 2, Walk 2 | Introduction ×1, CompanionWalk ×1 (`PeriodElapsed`: Maximum duration) | 36 | FirstVisit 3, Introduction 2 | 6 / 6 | 0 / 0 |
| 172 | база | Ball 3, Introduction 2 | Introduction ×1 | 26 | FirstVisit 3, Introduction 2 | 6 / 6 | 0 / 0 |
| 172 | после | Ball 3, Introduction 2 | Introduction ×1 | 35 | FirstVisit 3, Introduction 2 | 6 / 6 | 0 / 0 |

Объяснение различий:

- **+9 записей Pleasant в каждом сиде (объявленное изменение).** Это новые записи вылазок
  на насест: `perch-pillar0/3/6/9`, `perch-rocks`. Остальные источники совпадают с базой по
  ключам (проверено по `pet.json`); в сиде 1450 одна лишняя `sky-2`.
- **Одна лишняя прогулка в сиде 31 и `sky-2` в сиде 1450** — это следствие фактора
  Experience. После первой вылазки вес насестов меняется, и последовательность выборов
  досуга расходится. Codex отмечал, что садовые прогоны шумят и сами по себе (2–3 разных
  результата на сид у базы). Лишняя прогулка закончилась по максимальной длительности и
  осталась без памяти, как и положено.
- **Знакомства и отношения** совпадают: +6 в обе стороны, по одной `Introduction` у каждого.
- Падений и жёстких приземлений в садовых прогонах не было, поэтому записей
  `hard-landing` нет.


## 10. Регрессия

Окончательная сборка — `0bbf982`. Все сцены запущены на изолированных копиях профиля
(`MORI_TEST_DIRECTORY` и входные копии `tiny-input-main`, recovery — `MORI_SAVE_DIRECTORY`).
Логи: `artifacts/u7/final2-reg-a`, `final2-reg-b`, `final2-arm`; сводка —
`artifacts/u7/final2-regression.txt`.

- `dotnet build` — 0 ошибок.
- C# — 1323 проверки, все PASS (было 1296).
- `--decision-engine-check` — `DECISION_ENGINE_OK 319`, эталон 12 000 решений сохранён.
- Python — 114 тестов, OK.
- 58 сценовых режимов: 56 режимов U.6, `needs-check` без флага и новый
  `--social-memory-check`, плюс `--arm-check`. Набор включает все режимы, которые задание
  требует отдельно: `physiology`, `social-memory`, companion-walk, casual-social,
  shared-actions, shared-rest-shells, social-reactions, partner-preferences,
  memory-diagnostics, learned, learned-editor, windfall-meadow (обычный,
  `--expedition-water`, `--expedition-routes`).
  - 54 зелёных с первого раза, включая `SOCIAL_MEMORY_OK`, `PHYSIOLOGY_OK`, `SMOKE`/`STADIUM_OK`,
    `SHARED_REST_SHELLS_OK`, `needs-check` без флага, `learned-editor` (в этом прогоне —
    удачный билет лотереи) и `pond-check`.
  - Провалы — только известные или от нагрузки:

| Режим | Окончательная сборка | База (`f2b657d`), повтор | Вывод |
|---|---|---|---|
| `--arm-check` | 5 FAIL «limb's attachment point…» | те же 5 на `9f06f35` и `b9b550f` | известная ошибка, вне U.7 |
| `learned-check` | 159/0/151/49 | 159/0/151/49 | известная ошибка базы, совпадает точно |
| `toy-autonomy-check` (сид 172) | FAIL «unforced long garden run visibly includes solo/shared ball play and invitations» | тот же FAIL, те же счётчики (5 сессий, 0 приглашений) | известная ошибка базы |
| `wildlife-check` | FAIL под нагрузкой 58 процессов («Assisted capture failed») | OK | отдельно на окончательной сборке — OK |
| `windfall-meadow-check` | FAIL под нагрузкой («Party failed to reach plateau») | OK | отдельно на окончательной сборке — 4 из 4 OK |

`pond-check` в первом полном прогоне (до `0bbf982`) упал под нагрузкой; на базе тот же
прогон дал OK, а отдельно на окончательной сборке — `POND_OK`. Это известная нестабильность
под нагрузкой (U.6).

**Первый полный прогон нашёл настоящую ошибку U.7.** На сборке `fb42f6f` упал
`shared-rest-shells-check`: садовый отдых получил память и второе облегчение потребностей.
Исправлено в `0bbf982` (`RestBreak`, раздел 8), после чего прогон повторён целиком.

Один прогон C#-тестов на промежуточной сборке упал на «Tiny world: a tired Tamagochi sleeps
until PetState.Tick restores Energy». Повтор дал все PASS. Модуль Tiny не использует
социальный код и память U.7.

**Сохранения.** SHA-256 после всех запусков совпали с исходными:

- пользовательский `pet.json` и `pet.json.bak` — `BA64ABA9…795A`;
- `artifacts/tiny-input-main/pet.json` — `0B64BFBB…1373`.


## 11. Готовность к U.8

- **Партнёр** выбирается одним путём: допуск `TamagochiSocial.Eligible` (с причинами), затем
  скорер `ChoosePartner`. Сад передаёт ограничения исполнителей как `Blocked`, экспедиция —
  `SocialContextRules.Expedition`. Единому циклу автономии U.8 нужен один вызов
  `ChoosePartner` с правилами контекста.
- **Отношения и память** меняются только семантическими событиями `TamagochiSocial`. Повторный
  колбэк защищён идентификатором события. Прерывание видно всем участникам одинаково.
- **Физический опыт** проходит через `TamagochiImpact` → `TamagochiExperience` с местом и объектом.
  Страх — это `ObjectBias`/`PlaceBias` с общим затуханием, а не отдельный механизм.
- **Одни часы памяти** — `History.Seconds`. Остальные часы — задокументированные локальные
  таймеры.
- **Сохранение** не менялось, миграция не нужна.
- **Мори, жители и спутники** по-прежнему разные адаптеры (`MoriMovement`, `GardenEgg`,
  `ExpeditionCompanion`) с одинаковыми вызовами. Их объединение — задача U.8.

Открытые пункты (не блокируют U.8, решаются там):

1. Перевести ухаживание на цикл U.4 — нужно правило отказа и прерывания.
2. Решить, сливать ли садовый `RestBreak` и экспедиционный `SharedRest`. Это смена правила
   U.4.
3. Место броска — потребуется параметр места в `ChangeRelationship`.
4. Известные ошибки базы, не связанные с U.7: `learned`, `toy-autonomy` 172, `arm-check`,
   лотерея `learned-editor`. Нестабильность под нагрузкой: `pond`, `wildlife`,
   `windfall-meadow`.

