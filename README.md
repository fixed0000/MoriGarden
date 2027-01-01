# MoriGarden

[English](#english) · [日本語](#japanese) · [Русский](#russian)

<a id="english"></a>

A single-player 3D game for Windows about a garden where Tamagochi live. They hatch, grow, learn, make friends, quarrel and decide for themselves what to do. It is inspired by the pet gardens of Sonic Adventure DX and Sonic Adventure 2; the models, music and places are made for this game.

The game is in development. The interface is in English and Japanese.

![The plaza](docs/images/plaza/plaza.jpg)

## Getting started

1. Install the [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Double-click [Play.cmd](Play.cmd). The first start downloads Godot 4.5.1, so you need an internet connection.

| File | What it opens |
| --- | --- |
| [Play.cmd](Play.cmd) | The game |
| [TamagochiEditor.cmd](TamagochiEditor.cmd) | The pet editor; needs Python 3 with Tkinter |
| [TinyGarden.cmd](TinyGarden.cmd) | A separate 2D prototype of the garden ([description](docs/tiny-garden-prototype.md)) |
| [TamagochiAnimationReview.cmd](TamagochiAnimationReview.cmd) | A viewer for the pets' movements |

Most of the linked documents are in Russian.

## Controls

**Everywhere**

| Keys | Action |
| --- | --- |
| WASD or arrows | Walk |
| Shift, Space, Ctrl | Run, jump, dash |
| Right mouse button or IJKL | Turn the camera |
| Mouse wheel, C | Zoom the camera, return it behind your back |
| E | Pick up, put down, use; shake a tree |
| E while moving with something in your hands | Throw |
| F | Stroke a pet; you can hold it down |
| Q | Call the pets |
| B | Bag |
| N | Journal of walks |
| M, Esc | Music, pause |

**In the garden**

| Keys | Action |
| --- | --- |
| X with an egg in your hands | Rock the egg; put it down after five seconds and the pet hatches |
| G, H, V | Put a fruit in the bag, take out an ordinary fruit, take out a Heart Fruit |
| T, Y | Take the top or bottom of the shell off the nearest pet |

**On a walk**

| Keys | Action |
| --- | --- |
| Q, T, Y | Call the team, ask it to wait, go on together |
| F | Ask a pet for help |
| U | Accept a pet's invitation |
| P | Photo of the whole team |
| O | Hide-and-seek |

## Pets

- **Character.** Pets walk, swim, rest, play and choose friends on their own. Their character, memories and favourite things influence every decision.
- **Company.** Acquaintances greet each other in twelve ways, play tag and gather in circles of 3–6 for a round dance, a train or a whispering game. Sometimes they [quarrel](docs/pet-social-conflicts-g8.md) and make up. A pet alone is not bored either: it blows on a dandelion, tumbles or does its exercises. Each one answers your call in its own way. More: [meetings and games together](docs/pets-together.md).
- **Hero and heroine.** To a pet these are two different people: affection, trust and memories are separate for each.
- **Care.** Feed and stroke pets, give them toys and animals. Animals develop Swim, Fly, Run and Power; food develops Stamina. A [doctor](docs/tamagochi-health-center-g3b.md) treats a sick pet for free.
- **Growing up.** A cocoon opens into an adult of one of five types: Normal, Swim, Fly, Run or Power, depending on what the pet trained most. How you treat it decides its Alignment: Light, Neutral or Dark. More: [evolution](docs/tamagochi-evolution-g9a.md).
- **Chaos form.** Its look is ready, but for now it opens only in the editor. How to earn it in the game is not decided yet.
- **Genes.** Children inherit colour, tone, shine and ability ranks from both parents, and hidden traits can appear a generation later. More: [genetics](docs/tamagochi-genetics-g10.md).
- **Clothes.** The shop on the plaza sells hats and shoes. After hatching, a pet can wear its shell too.

![Games in a circle](docs/images/together/circle.jpg)

## Places

Neither the hero nor the pets [can walk through](docs/solid-things-and-class.md) bushes, desks and signs.

**Garden Plaza** connects the garden with the rest of the world. It has a shop for eggs, fruit, seeds, shoes and hats, a gallery of the pets' drawings, and a screen with the [weather report](docs/weather-news-and-comfort.md) for today and tomorrow.

| Place | What is there |
| --- | --- |
| Mori Garden | The home garden with a pond, a waterfall, trees and toys; [fireflies](docs/plaza-and-garden-night.md) come out at night |
| Marble Isle | A second garden on a marble island; only kind pets are let in |
| Coastal Cove | A [beach](docs/coastal-cove-walks.md): waves, footprints in the sand, castles and finds |
| Windfall Meadow | Forest, river and hills: [finds and crossings](docs/expedition-finds-and-crossings.md), campfires, berries, rain and a rainbow |
| Forgotten Greenhouse | An abandoned greenhouse where the water has to run again |
| Whisper Birches | A birch wood where someone shy is hiding |
| First Snow Pass | A snowy pass with three stone cairns |
| Hidden Shrine | An [old shrine](docs/hidden-shrine.md) in a bamboo forest with wild pets; first you have to open the way in |
| Tamagochi Academy | The [school](docs/tamagochi-academy-g3a.md) and the doctor's office |
| Tamagochi Stadium | Races and karate |
| Tamagochi Village | A [village](docs/tamagochi-village-2-5.md) among ancient ruins: the pets' first shelters and houses that people mended later |

You can take up to three pets on a walk. One that falls behind catches up or calls you, and by a campfire you can [make camp](docs/camp-and-following.md). Pets notice interesting things, invite you to look, help with puzzles and bring presents. Finds, map, photos and presents are kept in the journal (**N**).

Wild animals live in Windfall Meadow. Come up calmly, say hello (**E**) and let the animal get used to you; then it will come along. The bag holds twelve.

![The hidden shrine](docs/images/shrine/sheet.jpg)

## School

Take a pet to a lesson and bring it home with a new skill. The school teaches [singing](docs/tamagochi-singing-g4.md), [drawing](docs/tamagochi-drawing-g5.md), [dancing](docs/tamagochi-dancing-g6.md) and the flute. At home the pet sings and dances by itself, and draws in chalk what it has seen and felt.

## Stadium

Go to the **Race · Karate** counter, press **E**, then choose a pet and a competition. Eggs, cocoons and pets that are too tired cannot take part.

**Races.** Eight racers run. The pet runs by itself and you cheer it on: **Q** or **Space** speeds it up for a moment but costs energy. **← →** switch the camera between racers.

| Category | Courses | Levels | How to open |
| --- | --- | --- | --- |
| Beginner | Crab Pool, Stump Valley, Mushroom Forest, Block Canyon | 3 | Open from the start |
| Jewel | Aquamarine, Topaz, Peridot, Garnet, Onyx, Diamond | 5 | Win level three of every Beginner course |

Victories count for the whole garden; medals and records belong to the winner. A pet can wear its Jewel medal. More: [Jewel Races](docs/stadium-jewel-g15a.md).

![Jewel courses](docs/images/g15a/courses.jpg)

**Karate.** The Beginner, Standard, Expert and Super tournaments have five fights each. Super opens after the first three. The pet fights by itself, and your support (**Q** or **Space**) restores its fighting spirit, Zeal. You win by a knockout, by the opponent leaving the ring, or with more health left after 90 seconds. Opponents fight in six different styles; your pet's style depends on its character and abilities. More: [karate](docs/tamagochi-karate-4.2.md).

**Championships.** Six racing championships of 3–5 races with a shared table and cups, and for Expert winners the Karate Championship with a tournament bracket. You can leave between starts and go on later. More: [championships and karate styles](docs/championships-karate-characters-g15d.md).

## Saves and settings

- The game saves by itself, and the menu has 20 slots. **New Garden** first puts the old garden into a free slot.
- In the settings you can choose the hero or the [heroine](docs/heroine.md), volume, view distance and full screen. More: [menu](docs/game-menu.md).
- **Language.** Settings → Language: English or 日本語. The words are in `Assets/Words`, line by line; anything missing there stays in English. The font is M PLUS Rounded 1c, [OFL licence](Assets/Fonts/OFL.txt).
- An opening film plays at every start; **Esc** skips it. It is not the final version yet.
- [Short scenes](docs/cutscenes.md) show important events; any key skips them.
- If a save is damaged: [recovery](docs/SAVE_RECOVERY.md).

## Pet editor

Changes name, character, abilities, looks, genes, health and skills. Choose a pet on the left, change the values and press **Apply changes**. The **DNA** tab shows its genes, a picture of the pet and the chances for its children.

## For developers

Godot 4.5.1 .NET and C#.

| Folder | What is inside |
| --- | --- |
| [Scripts](Scripts) | Game code |
| [Assets](Assets), [Audio](Audio) | Models, pictures, music and sounds |
| [Tests](Tests) | Rule checks without the engine: `dotnet run --project Tests` |
| [Tools](Tools) | The editor and the generators of models and [music](docs/world-music.md) |
| [TinyGarden](TinyGarden) | The 2D prototype |
| [docs](docs) | Descriptions of the systems and reports on the stages |

---

<a id="japanese"></a>

# MoriGarden（日本語）

タマゴチたちが暮らす庭の、ひとり用3Dゲームです（Windows）。タマゴチは卵からかえり、育ち、学び、友だちを作り、けんかもして、何をするかを自分で決めます。『ソニックアドベンチャー DX』と『ソニックアドベンチャー 2』のペットの庭から着想を得ました。モデル、音楽、場所はこのゲームのために作ったものです。

現在開発中です。画面の言語は英語と日本語です。

![ガーデン広場](docs/images/plaza/plaza.jpg)

## はじめかた

1. [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) をインストールします。
2. [Play.cmd](Play.cmd) をダブルクリックします。初回は Godot 4.5.1 をダウンロードするので、インターネット接続が必要です。

| ファイル | 開くもの |
| --- | --- |
| [Play.cmd](Play.cmd) | ゲーム本体 |
| [TamagochiEditor.cmd](TamagochiEditor.cmd) | ペットエディター（Tkinter 付きの Python 3 が必要） |
| [TinyGarden.cmd](TinyGarden.cmd) | 庭の2D試作版（[説明](docs/tiny-garden-prototype.md)） |
| [TamagochiAnimationReview.cmd](TamagochiAnimationReview.cmd) | ペットの動きのビューアー |

リンク先の資料は、ほとんどがロシア語です。

## 操作

**どこでも**

| キー | 動作 |
| --- | --- |
| WASD / 矢印キー | 歩く |
| Shift、Space、Ctrl | 走る、ジャンプ、ダッシュ |
| 右マウスボタン / IJKL | カメラを回す |
| マウスホイール、C | カメラを近づける・遠ざける、背中側に戻す |
| E | 持つ、置く、使う、木をゆらす |
| 物を持って動きながら E | 投げる |
| F | ペットをなでる（長押し可） |
| Q | ペットを呼ぶ |
| B | かばん |
| N | さんぽの記録 |
| M、Esc | 音楽、ポーズ |

**庭で**

| キー | 動作 |
| --- | --- |
| 卵を持って X | 卵をゆらす。5秒たったら置くと、ペットがかえる |
| G、H、V | 実をかばんに入れる、ふつうの実を出す、ハートの実を出す |
| T、Y | 近くのペットから、からの上・下をはずす |

**さんぽ中**

| キー | 動作 |
| --- | --- |
| Q、T、Y | みんなを呼ぶ、待ってもらう、また一緒に進む |
| F | ペットに手伝いをたのむ |
| U | ペットのさそいにこたえる |
| P | みんなで記念写真 |
| O | かくれんぼ |

## ペット

- **性格：** ペットは自分で散歩し、泳ぎ、休み、遊び、友だちを選びます。性格、思い出、好きなものが、ひとつひとつの行動に影響します。
- **ふれあい：** 知り合いどうしは12通りのあいさつをし、おにごっこをし、3～6匹で輪になって踊ったり、電車ごっこや伝言ゲームをしたりします。ときには[けんか](docs/pet-social-conflicts-g8.md)をして、仲直りします。ひとりでも退屈しません。タンポポを吹いたり、でんぐり返しや体操をしたりします。呼ばれたときの反応もそれぞれです。くわしくは[出会いと遊び](docs/pets-together.md)。
- **男の子と女の子の主人公：** ペットにとっては別々の人です。なつき度、信頼、思い出は、それぞれ別に育ちます。
- **お世話：** 食べさせ、なで、おもちゃや動物をあげましょう。動物は「およぎ」「ひこう」「はしる」「パワー」を、食べ物は「スタミナ」を伸ばします。病気のペットは[お医者さん](docs/tamagochi-health-center-g3b.md)が無料で治します。
- **成長：** まゆから、ノーマル、およぎ、ひこう、はしる、パワーのどれかのタイプのおとなが出てきます。いちばんきたえた能力で決まります。接し方によって、性質は「ひかり」「ニュートラル」「やみ」に変わります。くわしくは[進化](docs/tamagochi-evolution-g9a.md)。
- **カオスの姿：** 見た目はできていますが、今はエディターでしか使えません。ゲーム内での条件はまだ決まっていません。
- **遺伝子：** 子どもは色、色合い、つや、能力ランクを両親から受けつぎます。隠れた特徴が次の世代で現れることもあります。くわしくは[遺伝](docs/tamagochi-genetics-g10.md)。
- **服：** 帽子と靴は広場のお店で買えます。かえったあとの、からをかぶることもできます。

![輪になって遊ぶ](docs/images/together/circle.jpg)

## 場所

しげみ、机、看板は、主人公もペットも[通り抜けられません](docs/solid-things-and-class.md)。

**ガーデン広場**は、庭とほかの場所をつなぎます。卵、実、種、靴、帽子のお店、ペットの絵のギャラリー、今日と明日の[天気予報](docs/weather-news-and-comfort.md)のスクリーンがあります。

| 場所 | あるもの |
| --- | --- |
| モリの庭 | 池、滝、木、おもちゃのある家の庭。夜は[ホタル](docs/plaza-and-garden-night.md)が飛ぶ |
| 大理石の島 | 大理石の島にある二つ目の庭。やさしいペットだけが入れる |
| 入り江の浜 | [浜辺](docs/coastal-cove-walks.md)。波、砂の足あと、砂のお城、拾いもの |
| 風の草原 | 森、川、丘。[拾いものと川わたり](docs/expedition-finds-and-crossings.md)、たき火、木の実、雨と虹 |
| わすれられた温室 | もう一度水を流す必要がある、うち捨てられた温室 |
| ささやきの白樺林 | こわがりのだれかが隠れている白樺の林 |
| 初雪の峠 | 三つの石積みがある雪の峠 |
| かくれ神社 | 竹林の中の[古い神社](docs/hidden-shrine.md)。野生のペットがいる。まず入口を開ける必要がある |
| タマゴチ学園 | [学校](docs/tamagochi-academy-g3a.md)と診察室 |
| タマゴチスタジアム | レースとからて |
| タマゴチの村 | 古代の遺跡の中の[村](docs/tamagochi-village-2-5.md)。ペットたちの最初のすみかと、あとから人が直した家 |

さんぽには3匹まで連れて行けます。遅れたペットは追いつくか、あなたを呼びます。たき火のそばでは[キャンプ](docs/camp-and-following.md)ができます。ペットは面白いものを見つけて知らせ、なぞときを手伝い、贈り物を持ってきます。拾いもの、地図、写真、贈り物は記録（**N**）に残ります。

風の草原には野生の動物がいます。静かに近づき、あいさつ（**E**）をして、慣れるのを待つと、ついてきます。かばんには12匹まで入ります。

![かくれ神社](docs/images/shrine/sheet.jpg)

## 学校

ペットを授業に連れて行くと、新しい特技を覚えて帰ります。[歌](docs/tamagochi-singing-g4.md)、[お絵かき](docs/tamagochi-drawing-g5.md)、[ダンス](docs/tamagochi-dancing-g6.md)、笛を習えます。家では自分から歌い、踊り、見たことや感じたことをチョークで描きます。

## スタジアム

**レース・からて**の受付で **E** を押し、ペットと競技を選びます。卵、まゆ、疲れすぎたペットは出場できません。

**レース：** 8匹で走ります。ペットは自分で走り、あなたは応援します。**Q** か **Space** で少しのあいだ速くなりますが、体力を使います。**← →** でカメラを切りかえます。

| 種類 | コース | レベル | 開く条件 |
| --- | --- | --- | --- |
| ビギナー | カニのプール、切り株の谷、きのこの森、ブロックの峡谷 | 3 | はじめから |
| ジュエル | アクアマリン、トパーズ、ペリドット、ガーネット、オニキス、ダイヤモンド | 5 | ビギナー全コースのレベル3で優勝 |

勝利は庭全体で共有され、メダルと記録は勝ったペットのものです。ジュエルのメダルは身につけられます。くわしくは[ジュエルレース](docs/stadium-jewel-g15a.md)。

![ジュエルのコース](docs/images/g15a/courses.jpg)

**からて：** ビギナー、スタンダード、エキスパート、スーパーの大会があり、それぞれ5試合です。スーパーは、ほかの三つのあとに開きます。ペットは自分で戦い、応援（**Q** か **Space**）で「気合い」が回復します。KO、相手の場外、または90秒後に残りの体力が多ければ勝ちです。相手の戦い方は6種類あり、自分のペットの戦い方は性格と能力で決まります。くわしくは[からて](docs/tamagochi-karate-4.2.md)。

**チャンピオンシップ：** 3～5レースの総合成績で競うレース大会が六つあり、カップがもらえます。エキスパートの優勝者には、トーナメント式のからて大会もあります。途中で離れて、あとで続けられます。くわしくは[大会とからてのスタイル](docs/championships-karate-characters-g15d.md)。

## セーブと設定

- ゲームは自動でセーブされ、メニューには20のスロットがあります。**あたらしい庭**を始めると、前の庭はまず空いたスロットに保存されます。
- 設定では、男の子か[女の子](docs/heroine.md)の主人公、音量、描画距離、全画面表示を選べます。くわしくは[メニュー](docs/game-menu.md)。
- **ことば：** 設定 → ことば で、English か 日本語 を選びます。文は `Assets/Words` に1行ずつ入っていて、ないものは英語のまま表示されます。フォントは M PLUS Rounded 1c（[OFL ライセンス](Assets/Fonts/OFL.txt)）です。
- 起動するたびにオープニング映像が流れ、**Esc** で飛ばせます。まだ完成版ではありません。
- 大事なできごとは[短い場面](docs/cutscenes.md)で見られます。どのキーでも飛ばせます。
- セーブがこわれたとき：[復旧方法](docs/SAVE_RECOVERY.md)。

## ペットエディター

名前、性格、能力、見た目、遺伝子、健康、特技を変えられます。左でペットを選び、値を変えて **Apply changes** を押します。**DNA** タブには、遺伝子、ペットの絵、子どもに出る確率が表示されます。

## 開発者向け

Godot 4.5.1 .NET と C#。

| フォルダー | 中身 |
| --- | --- |
| [Scripts](Scripts) | ゲームのコード |
| [Assets](Assets)、[Audio](Audio) | モデル、画像、音楽、効果音 |
| [Tests](Tests) | エンジンなしのルール検査：`dotnet run --project Tests` |
| [Tools](Tools) | エディター、モデルと[音楽](docs/world-music.md)の生成ツール |
| [TinyGarden](TinyGarden) | 2D試作版 |
| [docs](docs) | 各システムの説明と、段階ごとの報告 |

---

<a id="russian"></a>

# MoriGarden (русский)

Одиночная 3D-игра для Windows про сад, в котором живут тамагочи. Они вылупляются, растут, учатся, дружат, ссорятся и сами решают, чем заняться. Вдохновлена садами питомцев из Sonic Adventure DX и Sonic Adventure 2; модели, музыка и места сделаны для этой игры.

Игра в разработке. Интерфейс на английском и японском.

![Площадь](docs/images/plaza/plaza.jpg)

## Запуск

1. Установи [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Дважды нажми [Play.cmd](Play.cmd). При первом запуске он скачает Godot 4.5.1, нужен интернет.

| Файл | Что открывает |
| --- | --- |
| [Play.cmd](Play.cmd) | Саму игру |
| [TamagochiEditor.cmd](TamagochiEditor.cmd) | Редактор питомцев, нужен Python 3 с Tkinter |
| [TinyGarden.cmd](TinyGarden.cmd) | Отдельный 2D-прототип сада ([описание](docs/tiny-garden-prototype.md)) |
| [TamagochiAnimationReview.cmd](TamagochiAnimationReview.cmd) | Просмотр движений питомцев |

## Управление

**Везде**

| Клавиши | Действие |
| --- | --- |
| WASD или стрелки | Ходить |
| Shift, Space, Ctrl | Бежать, прыгать, делать рывок |
| Правая кнопка мыши или IJKL | Повернуть камеру |
| Колесо мыши, C | Приблизить или отдалить камеру, вернуть её за спину |
| E | Взять, поставить, использовать; потрясти дерево |
| E на ходу с ношей в руках | Бросить |
| F | Погладить питомца, можно удерживать |
| Q | Позвать питомцев |
| B | Сумка |
| N | Журнал прогулок |
| M, Esc | Музыка, пауза |

**В саду**

| Клавиши | Действие |
| --- | --- |
| X с яйцом в руках | Качать яйцо; через пять секунд поставь его, и питомец вылупится |
| G, H, V | Убрать фрукт в сумку, достать обычный фрукт, достать Heart Fruit |
| T, Y | Снять с ближайшего питомца верх или низ скорлупы |

**На прогулке**

| Клавиши | Действие |
| --- | --- |
| Q, T, Y | Позвать команду, попросить подождать, снова идти вместе |
| F | Попросить питомца помочь |
| U | Откликнуться на приглашение питомца |
| P | Снимок всей команды |
| O | Прятки |

## Питомцы

- **Характер.** Питомцы сами гуляют, плавают, отдыхают, играют и выбирают друзей. Характер, память о прошлом и любимые вещи влияют на каждое решение.
- **Общение.** Знакомые здороваются двенадцатью способами, играют в догонялки и собираются в круг по 3–6: хоровод, паровозик, испорченный телефон. Иногда [ссорятся](docs/pet-social-conflicts-g8.md) и мирятся. Одному тоже не скучно: он дует на одуванчик, кувыркается, делает зарядку. На зов каждый отвечает по-своему. Подробнее: [встречи и общие игры](docs/pets-together.md).
- **Герой и героиня.** Для питомца это два разных человека: привязанность, доверие и воспоминания у каждого свои.
- **Уход.** Корми, гладь, дари игрушки и животных. Животные развивают Swim, Fly, Run и Power, еда развивает Stamina. Заболевшего питомца бесплатно вылечит [врач](docs/tamagochi-health-center-g3b.md).
- **Рост.** Из кокона выходит взрослый одного из пяти типов: Normal, Swim, Fly, Run или Power, смотря что он больше тренировал. От обращения с ним зависит Alignment: Light, Neutral или Dark. Подробнее: [эволюция](docs/tamagochi-evolution-g9a.md).
- **Форма Chaos.** Облик уже готов, но пока открывается только через редактор. Как получать её в игре, ещё не решено.
- **Гены.** Дети наследуют окрас, тон, блеск и ранги способностей от обоих родителей, а скрытые признаки могут проявиться через поколение. Подробнее: [генетика](docs/tamagochi-genetics-g10.md).
- **Одежда.** Шапки и обувь продаются в магазине на площади. Скорлупу после вылупления питомец тоже может надеть.

![Игры в кругу](docs/images/together/circle.jpg)

## Места

Сквозь кусты, парты и вывески [больше не пройти](docs/solid-things-and-class.md) ни герою, ни питомцам.

Площадь **Garden Plaza** соединяет сад с остальным миром. Здесь же магазин яиц, фруктов, семян, обуви и шапок, галерея рисунков питомцев и экран с [выпуском погоды](docs/weather-news-and-comfort.md) на сегодня и завтра.

| Место | Что там |
| --- | --- |
| Mori Garden | Домашний сад с прудом, водопадом, деревьями и игрушками; ночью летают [светлячки](docs/plaza-and-garden-night.md) |
| Marble Isle | Второй сад на мраморном острове; туда пускают только добрых питомцев |
| Coastal Cove | [Пляж](docs/coastal-cove-walks.md): волны, следы на песке, замки и находки |
| Windfall Meadow | Лес, река и холмы: [находки и переправы](docs/expedition-finds-and-crossings.md), костры, ягоды, дождь и радуга |
| Forgotten Greenhouse | Заброшенная оранжерея, где надо снова пустить воду |
| Whisper Birches | Берёзовый лес, в котором прячется кто-то пугливый |
| First Snow Pass | Снежный перевал с тремя каменными пирамидами |
| Hidden Shrine | [Старый храм](docs/hidden-shrine.md) в бамбуковом лесу с дикими питомцами; вход сначала надо открыть |
| Tamagochi Academy | [Школа](docs/tamagochi-academy-g3a.md) и кабинет врача |
| Tamagochi Stadium | Гонки и карате |
| Tamagochi Village | [Деревня](docs/tamagochi-village-2-5.md) среди древних руин: первые укрытия питомцев и дома, которые позже починили люди |

На прогулку можно взять до трёх питомцев. Отставший догоняет или зовёт, а у костра можно [разбить лагерь](docs/camp-and-following.md). Они замечают интересное, зовут посмотреть, помогают с загадками и приносят подарки. Находки, карта, снимки и подарки хранятся в журнале (**N**).

В Windfall Meadow живут дикие животные. Подходи спокойно, поздоровайся (**E**) и дай привыкнуть, тогда животное пойдёт с тобой. В сумке помещается двенадцать.

![Скрытый храм](docs/images/shrine/sheet.jpg)

## Школа

Питомца можно отнести на урок и забрать домой с новым умением. Сейчас учат [пению](docs/tamagochi-singing-g4.md), [рисованию](docs/tamagochi-drawing-g5.md), [танцам](docs/tamagochi-dancing-g6.md) и игре на флейте. Дома питомец сам поёт, танцует и рисует мелом то, что видел и чувствовал.

## Стадион

Подойди к стойке **Race · Karate**, нажми **E**, выбери питомца и соревнование. Яйца, коконы и слишком уставшие питомцы не участвуют.

**Гонки.** Бегут восемь участников. Питомец бежит сам, а ты подбадриваешь его: **Q** или **Space** ненадолго ускоряет, но тратит силы. **← →** переключают камеру между участниками.

| Категория | Трассы | Уровней | Как открыть |
| --- | --- | --- | --- |
| Beginner | Crab Pool, Stump Valley, Mushroom Forest, Block Canyon | 3 | Доступна сразу |
| Jewel | Aquamarine, Topaz, Peridot, Garnet, Onyx, Diamond | 5 | Победить на третьем уровне всех трасс Beginner |

Победы общие для всего сада, а медали и рекорды остаются у победителя. Медаль Jewel питомец может носить. Подробнее: [Jewel Races](docs/stadium-jewel-g15a.md).

![Трассы Jewel](docs/images/g15a/courses.jpg)

**Карате.** Турниры Beginner, Standard, Expert и Super, по пять боёв. Super открывается после первых трёх. Питомец дерётся сам, а поддержка (**Q** или **Space**) восстанавливает боевой дух Zeal. Побеждает нокаут, выход соперника за границу или больший запас здоровья через 90 секунд. Подробнее: [карате](docs/tamagochi-karate-4.2.md). Соперники дерутся в шести разных стилях, а стиль питомца зависит от его характера и способностей.

**Чемпионаты.** Шесть гоночных чемпионатов по 3–5 заездов с общей таблицей и кубками, а для победителей Expert — Karate Championship с турнирной сеткой. Между стартами можно уйти и продолжить позже. Подробнее: [чемпионаты и стили карате](docs/championships-karate-characters-g15d.md).

## Сохранения и настройки

- Игра сохраняется сама, а в меню есть 20 слотов. **New Garden** сначала кладёт прежний сад в свободный слот.
- В настройках можно выбрать героя или [героиню](docs/heroine.md), громкость, дальность прорисовки и полный экран. Подробнее: [меню](docs/game-menu.md).
- **Язык.** Settings → Language: English или 日本語. Слова лежат в `Assets/Words`, строка за строкой; чего в книге нет, остаётся на английском. Шрифт M PLUS Rounded 1c, [лицензия OFL](Assets/Fonts/OFL.txt).
- При каждом запуске идёт вступительный ролик, его можно пропустить клавишей **Esc**. Это пока не окончательная версия.
- Важные события показывают [короткие сцены](docs/cutscenes.md); любая клавиша их пропускает.
- Если сохранение повредилось: [восстановление](docs/SAVE_RECOVERY.md).

## Редактор питомцев

Меняет имя, характер, способности, внешность, гены, здоровье и умения. Выбери питомца слева, измени значения и нажми **Apply changes**. На вкладке **DNA** видны гены, картинка питомца и шансы для его детей.

## Для разработки

Godot 4.5.1 .NET и C#.

| Папка | Что внутри |
| --- | --- |
| [Scripts](Scripts) | Код игры |
| [Assets](Assets), [Audio](Audio) | Модели, картинки, музыка и звуки |
| [Tests](Tests) | Проверки правил без движка: `dotnet run --project Tests` |
| [Tools](Tools) | Редактор и генераторы моделей и [музыки](docs/world-music.md) |
| [TinyGarden](TinyGarden) | 2D-прототип |
| [docs](docs) | Описания систем и отчёты об этапах |
