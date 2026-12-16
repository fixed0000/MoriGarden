# Этап U.8.5 — общий слой взаимодействия с игроком для всех Чао

Статус: в работе. Ниже — таблица группы а. Она составлена до правок кода на HEAD `bd46f7a`.

## 1. Таблица слоя взаимодействия (группа а)

Слева — код главного Чао (Mori, узел `friend`), в середине — жителя (`GardenEgg`). Столбец «как объединяется» — план. Итог по строкам допишется в §7 после переноса.

Общий слой — класс `ChaoInteractionLayer`, по одному экземпляру на каждого Чао. Владелец (`GardenEgg` или `GardenGame` для главного Чао) передаёт ему данные: тело-узел, презентацию (art), `PetState`, id, цвет, «вылупился ли».

### 1.1 Кадр Чао (порядок и занятость)

| # | Mori (`GardenGame.MoriMovement.cs`, `MoveFriend`) | Житель (`GardenEgg`) | Отличие | Как объединяется |
|---|---|---|---|---|
| 1 | Вызов: `_PhysicsProcess` → `MoveFriend` после `UpdateEggs` и `UpdateOffering` | `UpdateEggs` → `egg.Advance` (или `Hold`, или социальное занятие) | Отдельная функция кадра | Один шаг слоя `ChaoInteractionLayer.Step`. Главное Чао идёт через ту же функцию сада, что жители, на прежнем месте кадра |
| 2 | Голос `moriVoice.Step(friendArt,pet,sleeping‖nap,dt,GardenSocialUses(friend))` — первым, при `friend.Visible` | `voice.Step(visual,state,Asleep‖nap,dt,reserved‖IsPaired)` — внутри `AdvanceChao`, только когда не в полёте | Разные «занят»: соц. занятие ↔ резерв/пара; место в кадре | `ChaoVocal` в слое. «Занят» = соц. занятие ∨ резерв ∨ пара (объединение). Место — как у жителя |
| 3 | Развитие `ApplyDevelopment(friendArt,pet)` каждый кадр | То же внутри `AdvanceChao`; имя `nameLabel.Text` | Табличка имени у Mori — `mainName` | Развитие — в слое. Табличка имени — узел владельца (данные) |
| 4 | `MainActivity.Begin(dt,pet,…, busy=carrying‖moriInFlight‖callTime>0‖moriTouch.Active‖(offer/think/eat && offeredResident==null), GardenSocialUses(friend), extra=nap‖perch‖cliff‖swimmingTrip‖CanInGarden.IsUsing)` при `GardenActivitiesEnabled && Visible && CanAct` | `PrepareActivityFrame`: `Begin(dt,state,ctx,Asleep, busy=held‖reserved‖Called‖touch.Active‖InFlight, GardenSocialUses, extra=…‖swimOuting‖GardenWateringUses)` | Условие (CanAct, флаг сада); сон передаёт только житель; «угощение» у Mori ↔ `reserved` у жителя; у Mori нет `Asleep` | Один `PrepareFrame` в слое. Занятость = держат ∨ в полёте ∨ резерв угощения ∨ зов ∨ касание. Сон — как у жителя. Условие «действует и сад включён» — общее |
| 5 | `ProtectTransition` при подъёме/дистрессе/восстановлении/полёте/лазании/паузе | То же | Нет | Общий |
| 6 | Окна `testMode` (кадры 15–44, 95–114, 132–145, 166–209, 240–289) — выход | Нет | Тестовая оснастка главного Чао | Оставить у главного Чао одной строкой: «тестовая оснастка, не правило Чао» |
| 7 | Выход при `!Visible`, гонке, паре, соц. занятии | Пара — внутри исполнителя (`StepFrame`); соц. занятие — `UpdateEggs` до `Advance` | Порядок | Одна проверка «Чао занят внешним владельцем» в функции сада для всех |
| 8 | `moriImpact.Advance`, `moriDistress.Tick` после выхода | `impact.Advance`, `distress.Tick` в начале `Advance` | Порядок | В слое, порядок жителя |
| 9 | Шар настроения: `SetUpset(upsetTime>0)`, `SetDistressed` | То же | Нет | В слое |
| 10 | `wake.Hide(); petSplashes.Emitting=false` каждый кадр; кольцо и брызги — узлы `friend` | Нет кольца и брызг | Только у Mori | Компонент «эффекты воды» в слое, на каждом Чао (группа д) |
| 11 | Автомат: `if (machineOpen && machinePet==pet) return` | `UpdateEggs`: `egg==machineResident` → пропуск всего шага | Mori: физиология шагает в конце кадра; житель: шаг пропущен целиком | Состояние слоя «заморожен внешним владельцем», одно для всех. Поведение — как у главного Чао |

### 1.2 Бросок, полёт, посадка, яйцо

| # | Mori | Житель | Отличие | Как объединяется |
|---|---|---|---|---|
| 12 | Бросок: `ReleaseMori(true)`: `Carry.Release`, `throwVelocity=ThrowImpulse()`, `ChaoPlayerThrow.Begin(pet,CanAct,!IsEgg,…)`, `Save()` при `CanAct`, «Mori was thrown.» | `heldEgg.Release(impulse,true)` → `ChaoPlayerThrow.Begin(Data.Chao,Hatched&&Chao!=null,Hatched,…)` | Сохранение сразу у Mori; текст | `layer.Release(impulse,thrown)` для всех; сохранение — результатом. Текст общий, с именем |
| 13 | Полёт брошенного: `moriDistress.ThrowStep(…, hasPond: zone==Garden, pet)` → `SetDown`, `Save()` | `distress.ThrowStep(…, hasPond:true, Chao)` → `Data.X/Y/Z`, `SetDown`, `return true` | **hasPond**; сохранение | hasPond — среда по зоне (`ChaoAutonomyEnvironment`); сохранение — результатом шага |
| 14 | Полёт (брошено яйцо или опущено): `ThrowMotion.Step`, `moriImpact.Contact(pet,!IsEgg,tossed,…,MoriSite())` | `ThrowMotion.Step`, `impact.Contact(Data.Chao,Hatched,tossed,…,ExperienceSite())` | Место опыта: `moriPillar` ↔ `pillar` | Один код; место — из своего исполнителя |
| 15 | Удар `Upset`: `Notify("Mori bumped into a rock and is upset.")`, `Save()` | `changed=true` (сохранит `UpdateEggs`) | Уведомление только у Mori | Событие слоя `Upset`. Уведомление общее с именем Чао, не чаще 1 раза в 10 с на Чао |
| 16 | Вылупление от удара: `HatchMori()` (`pet.Hatch`, скорлупа, `OnLifeChanged`) → `BeginFlight`, `HatchImpulse`, `Save` | `Hatch()` (`Data.Hatched`, скорлупа, новая модель) → то же | Перестройка модели у разных владельцев | Событие слоя `HatchImpact`; владелец перестраивает свою модель (узел — данные) |
| 17 | Покачивание полёта: `friendArt.Rotation=(.22,0,sin(time*13)*.30)` | `FlightWobble`: `(.25,0,sin(wobble*21)*.21)` | Разная качка | Качка жителя (`autonomy.FlightWobble`) |
| 18 | Конец полёта: `FlightEnded`, `SetDown`, `HatchMori` если треснуло | `FlightEnded`; если не брошен — `distress.PutDown`, `Courtship.PutDown`; `Data.X/Y/Z`; `Hatch` если треснуло; `SetDown` | Mori опускается анимацией руки (п. 20), не полётом | Один код жителя |
| 19 | Яйцо в руках: `mainEggShake+=dt` при X, качание `sin(shake*38)*.29`; трещина при `>5` с | `ShakeTime+=dt`, качание `sin(ShakeTime*38)*.25`; трещина при `>5` с | Амплитуда .29 ↔ .25 | Код жителя |

### 1.3 Перенос и опускание

| # | Mori | Житель | Отличие | Как объединяется |
|---|---|---|---|---|
| 20 | Подбор: `Interact` → `Carry.PickUp(…, отмена)`, `moriDistress.PickUp`, отмены, `carrying=true`, `pickupTime=0`, «You picked up Mori…» | `Interact` → `heldEgg=egg`, `BeginPickup`; на первом кадре `Hold` → `Carry.PickUp(…, отмена)`, `distress.PickUp` | Mori берётся сразу, житель — в первом кадре | Рука игрока держит «Чао» (`heldChao`); подбор — `layer.Hold` в первом кадре для всех |
| 21 | Перенос: `CarryStep` в `MoveFriend`: `PickupPoint(hands-.20/.15)`, поза `HeldPose(time)`, `Rotation=player` | `UpdateEggs`: `Hold(CarryPoint(hands-.14/.19),X,dt)`, `HeldPose(heldTime)`, `Rotation=player` | Смещения; время позы | Код жителя (`Hold`) для всех |
| 22 | Опускание: `ReleaseMori(false)` → `KeepInGarden(allowWater)`, луч к земле, `SafeChaoSetDown`; анимация `loweringMori` (повторный `SafeChaoSetDown` на 0.4, `PutDown` на 0.5, `courtship.PutDown` в конце, `HatchMori`) | `ReleaseObject` (луч, `SafeChaoSetDown`) → на 0.5 `heldEgg.Release(0,false)` → короткий полёт → `PutDown`, `Courtship.PutDown`, `SetDown` | Разные пути | Путь жителя для всех; `KeepInGarden` остаётся сервисом среды |
| 23 | Ожидание 1.2 с: `SetDown` в `ReleaseMori` | `SetDown` в конце полёта | Время вызова | Как у жителя |
| 24 | Главное яйцо не растёт в руках, в полёте и при опускании (`AdvanceMoriLife`) | `AdvanceGrowth`: не растёт в руках и в полёте | Данные | Условие слоя «держат ∨ в полёте» для обоих |
| 25 | Автомат: `UpdateMachineLoad` — `carrying && CanAct` ↔ `heldEgg is {Hatched}` | то же | Ветка «Mori или житель» | Одна ветка по «держит Чао» |

### 1.4 Угощение, поглаживание, зов, еда

| # | Mori | Житель | Отличие | Как объединяется |
|---|---|---|---|---|
| 26 | Угощение: `offeredResident==null` = цель Mori; блок `MoveFriend` при `offer/eat/think>0` | `offeredResident=egg`; `ReserveForOffer` → `reserved=true` (исполнитель стоит, физиология шагает) | Пара «Mori или житель» | Цель угощения — «Чао» (слой). `ReserveForOffer`/`FinishOffer` — у слоя для всех |
| 27 | Отказ от угощения: `moriFruitReaction.Confuse()`, `upsetTime=…` | `ConfuseOverOffer()`, `ShowUpset(…)` | Нет | Методы слоя |
| 28 | Конец угощения: `wanderTime=0` у Mori; `RestartWander` у жителя | то же | Разные сбросы | `RestartWander` для всех |
| 29 | Поглаживание: `PetFriend` — Mori: `InterruptMeal`, подъём, `Petted`, `Touch.Begin`, `petCooldown=12`, «Mori enjoyed being petted. Care +1.» | `egg.Pet(eatingGift)` — то же, `pettedResident=egg` | Пара `pettedResident==null`; сессия в `GardenGame` | `layer.Pet`; сессия поглаживания — у цели (слоя) |
| 30 | Конец касания: `TouchEnded → EndMoriPetting` (снимает сессию, если гладили Mori) | сессия кончается в `UpdatePetSession` по `BeingPetted` | Крючок контекста | Событие шага; сессия у цели |
| 31 | Может ли гладить: `CanPetMori` | `CanPet` | Условия почти равны (у Mori + вне руки игрока) | `layer.CanPet` |
| 32 | Зов: `CallChao` → проверки, отмены, `BeginCall`, «Mori heard your call.» | `GardenEgg.Call` → то же | Дублированный код | `layer.Call` для всех; уведомление — о главном Чао, как раньше (UI) |
| 33 | Забрать еду: `MoriMealNearby` / `moriInterests.TakeMeal`, `upsetTime=5` | `egg.TakeMeal()` → `ShowUpset()` | Пара | `layer.TakeMeal` |
| 34 | Еда закончена: `MealFinished → Save` (контекст) | результат `changed` | Крючок | Результат шага для всех |

### 1.5 Контекст исполнителя и прочее

| # | Mori | Житель | Отличие | Как объединяется |
|---|---|---|---|---|
| 35 | `Leader: player.Position` | `Leader: garden.PlayerPosition` | Поле контекста | Удалить: исполнитель читает позицию игрока из сада (`c.Garden`) |
| 36 | `Wake: ShowWake`, `Splash: PetSplash` | нет | Крючки | Удалить: исполнитель отдаёт состояние воды, презентация — компонент слоя |
| 37 | Цвет ухаживания — литерал `"White"`; скорлупа — `"White"` | `Data.Color` | Литерал | Настоящее значение главного Чао (`MainChaoColor`: его модель не красится, белая), данные |
| 38 | Физиология: шов `StepMoriFramePhysiology` / `EndMoriPhysiologyFrame` (ранние выходы слоя) | физиология в каждой ветке `Advance`/`Hold`/соц. | Шов | Шаг слоя делает физиологию один раз за физический кадр в любой ветке. `StepMoriPhysiology` остаётся прокладкой для проверок |
| 39 | Среда: `For(zone, navigationWanderOnly)` | `ResidentEnvironment` | Данные | Остаётся данными |
| 40 | Сон и прочие виды Mori (`sleeping`, `callTime`, `wanderTarget`…) в `GardenGame.cs` | свойства `GardenEgg` | Совместимость проверок | Один файл «совместимость проверок» (группа з) |
| 41 | Место опыта: `MoriSite` | `ExperienceSite` | Дубль | Одна функция слоя |
| 42 | `upsetTime` (вид `moriImpact.ShowSeconds`) | `upset` / `ShowUpset` / `ClearUpset` | Дубль | Слой |
