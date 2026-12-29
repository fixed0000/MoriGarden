# U.8.2 — Mori на общем исполнителе цикла автономии

Только рефакторинг: поведение Mori и жителей побитно прежнее. Решения 1–9 из §9а U.8.0 не применялись, четыре источника недетерминированности не трогались, проверки и проба `AutonomyTwinProbe` не менялись.

## 0. База

- HEAD до: `cfb9dea` (U.8.1, отчёт). Рабочее дерево чистое, кроме неотслеживаемых `.uid`/`.import` (не трогались).
- HEAD после: `40caca6` (код), затем коммит этого отчёта.
- База пересъёмки `pre82` на `cfb9dea` (`suite.ps1 -Tag pre82`, жители и Mori) — побитно равна базе U.8.0:
  - трассы сада: 1450 `374EC16285AEC55D`, 31 `2113452264FBDD6B`, 172 `30EB3073F0ABD309`;
  - JSON сада: `fd01a771…`, `9b0d431c…`, `ecf59cb4…`; похода (без `wallSeconds`): `f53a8547…`, `bc1fb506…`, `7682c808…`;
  - близнецы жителя (`twin`, `twin-b`) и близнец Mori (`free-mori`), 3 сида: SAME;
  - сценарии жителя и Mori (зов 8/15/17 м, зов с поглаживанием, зов во время еды, заплыв с поглаживанием и с подбором): SAME.
- Live (настоящий цикл 20 с) не бывает побитным: число кадров зависит от нагрузки машины. В общем прогоне 26 параллельных экземпляров Godot настоящих секунд стало 15.6–17.6 вместо 20, и расход Mori разошёлся в 4-м знаке даже на неизменённом коде. Поэтому live снимается отдельным одиночным прогоном (`pre82solo` на `cfb9dea`: расход в секунду до 4 знаков SAME у обоих). Итоговые числа совпадают до последнего знака, когда совпадает число шагов: у жителя в коконе — 19.967 с, `79.10428/79.30536/63.601578`, ровно как в U.8.0.
- Базы Mori-вариантов уже были в `artifacts/u8-baseline` (U.8.0): `twin/free-mori-*`, `scenarios-bond/*-mori-*`, `scenarios/swim-*-mori-*`. `suite.ps1` получил параметр `-Variants resident,mori`, `compare81.py` сравнивает и Mori (близнец, сценарии, live).

## 1. Полная таблица: шаг `MoveFriend` ↔ шаг исполнителя ↔ отличие ↔ как закодировано

Номер строки — из таблицы §2 U.8.0; «новое» — отличие, которого в той таблице не было. «Слой» — остаётся в `GardenGame.MoriMovement` перед исполнителем.

### 1.1 Слой Mori перед исполнителем

| # | `MoveFriend` (до) | Житель / исполнитель | Отличие | Как |
|---|---|---|---|---|
| С1 | голос `moriVoice.Step`, `ApplyDevelopment` | так же в `AdvanceTamagochi` до `Step` | нет | слой (у обоих) |
| С2 | `MainActivity.Begin`, `ProtectTransition` | `PrepareActivityFrame` до `Advance` | нет (стр. 22) | слой (у обоих) |
| С3 | окна `testMode` (кадры 15–44 …) | — | только фикстура Mori | слой |
| С4 | `!Visible`, `racing`, `IsPaired`, `GardenSocialUses` → выход | `Reserved/IsPaired` в `StepFrame` (с физиологией), социальная занятость в `StepChoice` | у Mori выход до часов насеста | слой; проверка пары в `StepFrame` для Mori — пустая (пара уже отсечена) |
| С5 | `moriPillar.Tick` **до** броска и полёта | `Perch.Tick` после «может действовать» | новое (стр. 14, 27) | слой + `HoldFirst=false` |
| С6 | `moriImpact.Advance`, `moriDistress.Tick`, шар настроения | так же в `Advance` | нет | слой (у обоих) |
| С7 | `wake.Hide()`, `petSplashes.Emitting=false` | — | эффекты Mori | слой |
| С8 | автомат (`machineOpen`), бросок и полёт (`ThrowStep` → `wanderTarget`, `wanderTime=3`), опускание, угощение (`offerTime/eatTime/thinkTime`) | бросок и полёт в `Advance`; угощение — `Reserved` | стр. 19, 20 | слой |

### 1.2 Исполнитель

| # | `MoveFriend` (до) | Исполнитель (порядок жителя) | Отличие | Как |
|---|---|---|---|---|
| 1 | физиология в `_Process` (`StepMoriPhysiology`) | `c.StepPhysiology` в `StepFrame` | стр. 1 | `StepPhysiology` Mori — пустой делегат (`MoriPhysiologyInProcess`) |
| 2 | подъём, если `!carrying` | подъём | новое (стр. 18) | `Carried` в контексте |
| 3 | конец касания сбрасывает `petSession/pettingTime` | касание | стр. 17 | `TouchEnded` (`EndMoriPetting`) |
| 4 | перенос игроком — после касания | — | стр. 18 | `Hold` (`CarryStep`, код слоя) |
| 5 | `!CanAct` / поза обиды — после переноса | до подъёма вместе с часами насеста | стр. 14 | `HoldFirst` |
| 6 | `Recover` при `!IsSwimmingAt` (живое чтение) | `!inWater` (прочитано раз за кадр) | новое | `LiveWater` (+ `Wet()`) |
| 7 | игрушки, `StepDisplaced` | то же | нет (стр. 27) | — |
| 8 | сон: потеря опоры и пробуждение → `wanderTime=0` | без этого | стр. 10, новое | `SleepRestartsWander` |
| 9 | пауза действия | то же | нет | — |
| 10 | ухаживание только в Garden, цвет `"White"` | везде, `Data.Color` | стр. 25 | `HomeGarden`; `Color="White"` в контексте |
| 11 | `Select`/социальная занятость/`Allows` только при `GardenActivitiesEnabled` | всегда | стр. 22 | `Coordinated` |
| 12 | `Select(... !IsSwimmingAt)` | `!inWater` | новое | `LiveWater` |
| 13 | `startCliff` с `!swimmingTrip` | без | стр. 6, 7 | `SwimmingTrip` — состояние исполнителя, у жителя всегда `false` |
| 14 | `cliff` только в Garden и при `!swimmingTrip` | везде | стр. 7 | `HomeGarden` + `SwimmingTrip` |
| 15 | старт скалы отменяет досуг (`moriLeisure.Cancel`) | не отменяет | новое | `CliffDropsLeisure` |
| 16 | лейка с `!swimmingTrip` | без | стр. 26 | `SwimmingTrip` (у жителя `false`) |
| 17 | — (заплыв Mori идёт в прогулке) | `StepSwimOuting` владеет кадром | стр. 6 | `TripSwim` выключает шаг |
| 18 | колонна | то же | нет (стр. 26) | — |
| 19 | интересы только в Garden; съел → `Save()` сразу | везде; «съел» — результат шага | стр. 12 | `HomeGarden`; `MealFinished` (`Save`) |
| 20 | `FruitReaction` только в Garden | везде | стр. 13 | `HomeGarden` |
| 21 | `canChoose` — локальная, не читается | — | мёртвый код | удалена в «е» (§5) |
| 22 | счётчик зова **после** досуга; до него «зов» = `callTime>0` | счётчик до островка; «зов» = таймер и даль > 1.2 м | стр. 16 | `CallAfterLeisure` (фаза), `CallBeforePlaces` |
| 23 | островок только в Garden | везде | стр. 11 | `HomeGarden` |
| 24 | выбор насеста только в Garden; занятость заплывом — `swimmingTrip` | везде; `SwimOuting.Active` | стр. 7, 6 | `HomeGarden`; `TripSwim` |
| 25 | отдых не смотрит на зов | `!called` | новое | `RestHeedsCall` |
| 26 | походка отдыха dt·6 и только при `!HandlesPose` | dt·12 всегда при ходьбе | стр. 9 | `RestGait`, `RestGaitWithPose` |
| 27 | досуг в Garden и CoastalCove; без условия «не в воде»; `!swimmingTrip` | везде; `!inWater` | стр. 8 | `LeisurePlaces`, `LeisureNeedsDryLand`; `SwimmingTrip` |
| 28 | скала → `wanderTime=3` каждый кадр | часы прогулки идут | стр. 7 | `CliffRoam` |
| 29 | `inWater` прогулки = Garden && плывёт; кольцо волны (`wake`) | `IsSwimmingAt` | новое | `WaterCounts`; `Wake` (`ShowWake`) |
| 30 | зов: живой игрок, плоская даль 1.25 м, конец по приходу (`following`) | точка зова, 3D 1.2 м, до конца таймера | стр. 15 | `LiveCall` + `Leader` (позиция игрока), состояние `Following` |
| 31 | заплыв прерван снаружи → `moriSwim.End("interrupted")` | — | стр. 6 | `TripSwim` |
| 32 | часы прогулки идут только в ветке «гуляю» | каждый кадр после досуга | стр. 2, 6 | `WanderClockAlways` |
| 33 | выход из пруда → `GardenArt.SwimExit` | к цели прогулки | стр. 5 | `PondExit` |
| 34 | ветка заплыва (план, выход, конец → `wanderTime=4`) | — | стр. 6 | `TripSwim` (`SteerSwimTrip`) |
| 35 | старт заплыва — при решении о прогулке, до выбора цели, тот же кадр | свой шаг `TryStartSwim`, кадр кончается | стр. 6 | `TripSwim` (в `DecideWander`; `TryStartSwim` выключен) |
| 36 | `activity++` | — | мёртвое значение | удалено в «е» (§5) |
| 37 | выбор цели 5.4 м через `KeepInGarden`, 4.5+2r, без `ClearBlocked` | 4.7 м без фильтра, `ClearBlocked`, 4.6+2r | стр. 2 | `WanderRadius`, `Keep`, `WanderHold`, `ClearBlockedOnPick` |
| 38 | пауза прогулки при `GardenActivitiesEnabled`; `moriWanderPause.Step(pet,"main",…,pet.GardenSeconds)` | `c.Id`, `CurrentGardenSeconds` (= `pet.GardenSeconds` Mori) | стр. 3, 22 | `Coordinated`; `Id="main"` |
| 39 | порядок «решение → пауза → социальная цель» | тот же | нет | — |
| 40 | социальная цель + `KeepInGarden` | без фильтра | стр. 4 | `Keep` |
| 41 | в CoastalCove цель на суше (`LandPoint`) | — | новое | `CoveLand` |
| 42 | сход с верхней площадки только в Garden | всегда | новое | `HomeGarden` |
| 43 | `moriWander.GardenLandmarks=zone==Garden` каждый кадр | не трогает | новое | `GardenLandmarks` |
| 44 | `retryAfterCooldown:following`, радиус `.55/.05`, `allowIslandDrift:!following` | то же с `called` | нет | — |
| 45 | ближе .17 м — стоит; цель шага через `KeepInGarden(allowWater: заплыв ∥ в воде ∥ скала ∥ зов)` | без | новое | `ArriveRadius`, `Keep` |
| 46 | `tamagochiMotion.Step(..., zone==Garden)` | `true` | новое | `HomeGarden` |
| 47 | упёрся в заплыве → `leavingWater` | — | стр. 6 | `SwimmingTrip` (у жителя `false`) |
| 48 | посадка (`Landing`) **до** позы | после позы | новое | `LandingFirst` |
| 49 | брызги `SetSplashes(petSplashes, …)` | — | эффект Mori | `Splash` (`PetSplash`) |
| 50 | место посадки `MoriSite()` (`IsEgg ? null`) | `ExperienceSite` | нет: яйцо не проходит `CanAct` | — |
| 51 | порядок создания: досуг (1 `Randf`), потом насест (2 `Randf`) | насест, потом досуг | новое (порядок RNG) | конструктор `leisureDrawsFirst:true` |

## 2. Переключатели

Все заданы в одном месте — `GardenGame.MoriRules()` (+ поля контекста в `MoriFrame()`); по умолчанию — поведение жителя. Ни одного «IsMori», проверки типа владельца или второго цикла. Порядок шагов — порядок жителя; два различия порядка выражены фазой: `CallAfterLeisure` (счётчик зова) и `TripSwim` (старт заплыва вместе с решением о прогулке), `LandingFirst` (посадка до позы).

| Переключатель | Mori | Кодирует (§1) | Строка U.8.0 | Решение | Уйдёт в U.8.3 |
|---|---|---|---|---|---|
| `HoldFirst` | `false` | 5, С5 | 14, 27 | 8 | общий порядок кадра |
| `LiveWater` | `true` | 6, 12 | новое | 8 | общий порядок кадра |
| `SleepRestartsWander` | `true` | 8 | 10 | 8 | общий сон |
| `HomeGarden` | `zone==Garden` | 10, 14, 19, 20, 23, 24, 42, 46 | 7, 11, 12, 13, 25 | 8 (кроме ухаживания: 10) | возможности Mori у всех |
| `Coordinated` | `GardenActivitiesEnabled` | 11, 38 | 22 | 6, 8 | общий выбор координатора |
| `CliffDropsLeisure` | `true` | 15 | новое | 8 | общий старт скалы |
| `TripSwim` | `true` | 13, 16, 17, 24, 31, 34, 35, 47 | 6 | 3, 6 | общий заплыв |
| `CallAfterLeisure` | `true` | 22 | 16 | 2 | общий зов |
| `LiveCall` (+ `Leader`) | `true` | 30 | 15 | 2 | общий зов |
| `RestHeedsCall` | `false` | 25 | новое | 2 | общий зов |
| `RestGait`, `RestGaitWithPose` | `6`, `true` | 26 | 9 | 5 | медленная походка у всех |
| `LeisurePlaces`, `LeisureNeedsDryLand` | Garden ∨ Cove, `false` | 27 | 8 | 8 | общий досуг |
| `CliffRoam` | `3` | 28 | 7 | 8 | общая прогулка |
| `WaterCounts` | `zone==Garden` | 29 | новое | 8 | общая прогулка |
| `WanderClockAlways` | `false` | 32 | 2, 6 | 8 | общая прогулка |
| `PondExit` | `GardenArt.SwimExit` | 33 | 5 | 1 | выход к берегу у всех |
| `WanderRadius`, `WanderHold`, `ClearBlockedOnPick` | `5.4`, `4.5`, `false` | 37 | 2 | 1 | фильтр сада у всех |
| `CoveLand` | `zone==CoastalCove` | 41 | новое | 8 | Coastal Cove у всех |
| `GardenLandmarks` | `zone==Garden` | 43 | новое | 8 | общая прогулка |
| `ArriveRadius` | `.17` | 45 | новое | 8 | общая прогулка |
| `LandingFirst` | `true` | 48 | новое | 8 | общий порядок кадра |
| контекст `Keep` | `KeepInGarden` | 37, 40, 45 | 2, 4 | 1 | фильтр сада у всех |
| контекст `Carried`, `Hold` | перенос Mori | 2, 4 | 18 | 3 | общий подбор |
| контекст `TouchEnded` | `EndMoriPetting` | 3 | 17 | 3 | общее поглаживание |
| контекст `StepPhysiology` | пустой | 1 | 1 | 7 | фаза физиологии и кокон |
| конструктор `leisureDrawsFirst` | `true` | 51 | новое (RNG) | — | новая база U.8.3 |

Поля контекста без решения дизайнера (эффекты и сохранение Mori, остаются как данные владельца): `Wake`, `Splash`, `MealFinished`, `Color`, `Id`.

## 3. Виды-свойства Mori (старое имя → исполнитель)

Все в `GardenGame` с теми же именами; проба читает их через `GetProperty` (она ищет поле, потом свойство).

| Старое поле | Исполнитель |
|---|---|
| `callTime` | `CallRemaining` |
| `following` | `Following` |
| `swimmingTrip`, `leavingWater`, `swimTime` | `SwimmingTrip`, `LeavingWater`, `SwimTime` |
| `wanderTarget`, `wanderTime` | `WanderTarget`, `Roam` |
| `tamagochiGait` | `Gait` |
| `napRemaining`, `leapAfterRising` | `NapRemaining`, `LeapAfterRising` |
| `mainSwimBeat` | `SwimBeat` (`ref`-свойство) |
| `activity` | `Decisions` |
| `moriWander`, `moriWanderPause`, `moriSwim` | `Wander`, `WanderPause`, `SwimOuting` |
| `moriLeisure`, `moriRest`, `moriInterests`, `moriPillar` | `Leisure`, `Rest` (`TamagochiId="main"`), `Interests`, `Perch` |
| `moriIslandNap`, `moriFruitReaction`, `moriRising`, `moriTouch` | `IslandNap`, `FruitReaction`, `Rising`, `Touch` |

`MainActivity` (адаптер) строится над теми же объектами, как и раньше (`moriInterests`, `moriRest`, `moriLeisure` — теперь виды).

## 4. Что осталось в слое Mori и почему

`MoveFriend` = слой (§1.1) + `moriAutonomy.Step(MoriFrame(), dt, ref usingGroundRoute)`. В слое — то, что есть только у Mori как у «главного» Тамагочи сцены или принадлежит игроку, а у жителя тоже живёт вне `AdvanceTamagochi`: голос и развитие, кадр координатора (`Begin`), окна `testMode`, выход при гонке/паре/социальной занятости, часы насеста (стоят до броска, U.8.3 сведёт с жителем), удар и обида, шар настроения, эффекты (`wake`, брызги), автомат, бросок и полёт, опускание, угощение. Перенос игроком — тоже код слоя (`CarryStep`), но исполнитель вызывает его в своём месте порядка (после касания), через `Hold`. Сборка контекста и `MoriRules` — единственное место значений Mori. Файл `GardenGame.MoriMovement.cs` не переименован и не удалён.

## 5. Группы коммитов и побитные сравнения

После каждого коммита: сборка без ошибок и сад 1450 (`compare81.py`, JSON `fd01a771…` и трасса `374EC16285AEC55D`). С «г» к каждой проверке добавлены близнец Mori 1450 и 7 сценариев Mori. Бисекция не понадобилась: расхождений не было.

| Коммит | Группа | Сад 1450 | Mori 1450 (близнец, 7 сценариев) |
|---|---|---|---|
| `2ddb0d5` | а — поля Mori → виды на исполнитель, порядок создания | SAME | — |
| `a4ddc2f` | б — контекст, `TamagochiAutonomyVariant`, `StepFrame`, `StepSleep` | SAME | — |
| `bf292a5` | в — `StepChoice`, `StepSwimOuting`, `StepCareAndInterests` | SAME | — |
| `f299e3c` | г — `CountCall`/`CallBeforePlaces`, островок, насест, отдых, досуг, `PrepareWalk` | SAME | SAME |
| `3922b44` | д1 — `TryStartSwim`, `StepWalk` (подшаги по отдельности) | SAME | SAME |
| `8ab2ba7` | е — мёртвый код | SAME | — |
| `40caca6` | д2 — `MoveFriend` зовёт один `Step` | полный набор, §7 | полный набор, §7 |

Порядок «д1 → е → д2» вместо «д → е»: неиспользуемая `canChoose` стояла между подшагами (`StepCareAndInterests` и островком), поэтому `MoveFriend` мог свернуться в один `Step` только после её удаления. «д2» — чистая перегруппировка: последовательность подшагов уже совпадала с `Step`.

Порядок создания (п. 4 промпта) проверен трассой уже в «а»: исполнитель Mori создаётся на месте прежнего `moriLeisure` (`GardenGame.cs`), досуг раньше насеста; между ними (IslandNap, TamagochiDistress, TamagochiVocal, FruitReaction, TamagochiInterests) никто `GD.Randf` при создании не берёт, статических счётчиков экземпляров у компонентов нет.

## 6. Мёртвый код (`8ab2ba7`)

Поиск по всему репозиторию (C#, .py, .gd, .json, .tscn вне `artifacts` и `.godot`):

- `canChoose` (локальная в `MoveFriend`) — единственное вхождение — объявление. Считалась из чистых геттеров (`Airborne`, `LeavingPond`, `IsSwimmingAt`, `Requested`, `IsVisiting`, `Active`, `callTime`, `swimmingTrip`).
- `activity++` (теперь `Decisions++` в `DecideWander`) — `activity` в `GardenGame` только пишется: `++` в цикле и `activity=0` в `CourtyardChecks:111`, `NavigationChecks:203`, `SouthTerraceChecks:127`. Не читается нигде (совпадения `Decisions` в `AutonomyTwinProbe` и `TamagochiPillarVisit` — другие члены).
- `swimTime=0` при старте заплыва — `swimTime` только пишется (цикл, `SmokeChecks:566`).

Свойства `activity` и `swimTime` остались: их пишут проверки (проверки не правятся). Хранилище — `Decisions` и `SwimTime` исполнителя.

## 7. Проверки и сохранения

**Полный набор на итоговом коде (`40caca6`, `post82`)** — ALL BITWISE SAME:
- сад 1450/31/172: JSON `fd01a771…`/`9b0d431c…`/`ecf59cb4…`, трассы `374EC16285AEC55D`/`2113452264FBDD6B`/`30EB3073F0ABD309`;
- поход 1450/31/172 (без `wallSeconds`): `f53a8547…`/`bc1fb506…`/`7682c808…`;
- близнецы: житель `twin` и `twin-b`, Mori — 3 сида каждый;
- сценарии сида 1450, житель и Mori: зов 8/15/17 м, зов с поглаживанием, зов во время еды (база `scenarios-bond`), заплыв с поглаживанием и с подбором (база `scenarios`) — 14 SAME.

**Live, 20 с, одиночный прогон (`post82solo`):** расход в секунду до 4 знаков SAME у Mori и жителя, активные и в коконе.
- Житель активный: 19.95 с, `79.10503/79.30594/63.602745` — ровно как в базе U.8.0.
- Mori активный: 19.915 с против 19.913 с в базе, `79.10651/79.307045/63.61092` против `79.106514/79.30702/63.610813`. Разница только в числе реальных секунд: физиология Mori, как и раньше, идёт в `_Process` по настоящему dt. Неизменённый HEAD в одиночном прогоне дал такое же отклонение (19.895 с, §0).
- Mori в коконе: 0 с, `80/80/65` (физиология в коконе стоит, как раньше).

**Прочее:**
- сборка: 0 ошибок после каждого коммита;
- C# (`Tests/Mori.Tests.csproj`): 1332 passed;
- Python: 114 tests OK;
- регрессия сцен (`all.ps1 -tag u82`, `artifacts/u8-baseline/regression-u82.txt`): те же 60 строк режимов, что в U.8.1. Провалы:
  - известные: `toy-autonomy-check` (сид 172, приглашения), `learned-check` 159/0/151/49, `learned-editor-check` («target selection reverses after a real IPC edit»), `arm-check` (5 провалов крепления);
  - `smoke-test` под полной нагрузкой: «Mori did not complete a swim and return to shore». Это известный нестабильный шаг: в U.6 тот же отказ был в 2 прогонах из 10 и записан в «Остаток» (`docs/tamagochi-universal-physiology-u6.md:562`). Повторы на итоговом коде: 1 одиночный и 4 параллельных — 5 из 5 `exit 0`;
  - `pond-check` в общей регрессии прошёл (`POND_OK`).

**Сохранения** — SHA-256 до и после одинаковы:
- `pet.json` и `pet.json.bak`: `BA64ABA9…B6795A`;
- `artifacts/tiny-input-main/pet.json`: `0B64BFBB…A91373`.

Все запуски — на копиях сохранений в изолированных профилях (`MORI_TEST_DIRECTORY` внутри `artifacts`). Временных worktree не было, worktree Codex не трогались.

## 8. Что мешает U.8.3

- **Фаза физиологии.** Mori шагает физиологию в `_Process` (~118 Гц, dt ≤ 0.1, только при `friend.Visible && CanAct`), в его контексте `StepPhysiology` пустой. Перевод на `StepFrame` исполнителя меняет число шагов в секунду — побитной эквивалентности для Mori после этого не будет, только по распределению (решение 7). Делать отдельным коммитом и с новой базой.
- **Кокон.** Вместе со сменой фазы: при `!CanAct` исполнитель уже шагает физиологию (у жителя), у Mori она стоит. Решение 7 — таять у всех.
- **Порядок зова.** Сведение `CallAfterLeisure` и `LiveCall` (решение 2) сдвигает кадр конца зова и цель (живой игрок для всех, 12 с, предел 16 м) — сценарии зова жителя изменятся.
- **Порядок кадра.** `HoldFirst`, `LiveWater`, `LandingFirst` и часы насеста в слое Mori: при сведении к одному порядку меняется трасса Mori — нужна новая база.
- **Порядок RNG при создании** (`leisureDrawsFirst`) исчезает вместе с любой новой базой U.8.3.
- **Слой Mori → общий слой взаимодействия.** Перенос, бросок, угощение, автомат и эффекты (`wake`, брызги) пока в `GardenGame.MoriMovement.cs`; по §9а слой должен стать общим для всех Тамагочи, файл — исчезнуть (U.8.3–U.8.4).
- **Проба читает поля Mori по имени** (`callTime`, `wanderTime`, `swimmingTrip`, `moriRest` …). Сейчас это свойства-виды; когда Mori станет обычным `GardenEgg`-подобным владельцем, пробу придётся согласованно перевести.

## Статус

**U.8.2 COMPLETE — U.8.3 READY**
