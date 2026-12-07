# CURFEW — архитектурная спецификация

> **Версия:** 1.0  
> **Движок:** Unity 6000.5.2f1, URP 2D (Renderer2D)  
> **Жанр:** 2D top-down стелс-комедия (псевдо-изометрия за счёт Y-sorting)  
> **Соглашение:** 1 Unity Unit = 1 метр. Все радиусы и дистанции в документе — в метрах.

---

## 0. Базовые принципы

1. **Один источник истины для состояния игры** — `LevelStateManager` и `GameManager`; сцены не хранят глобальный прогресс в статических полях.
2. **Никаких аллокаций в `Update`/`FixedUpdate`** — буферы, списки и `WaitForSeconds` создаются один раз.
3. **Данные отдельно от логики** — параметры шума, FOV, скоростей и переходов задаются в `ScriptableObject`/сериализуемых полях, а не хардкодятся.
4. **Имена MonoBehaviour-классов совпадают с именами файлов** — иначе Unity не сможет связать компонент со сценой.
5. **Физические слои и sorting layers — разные сущности.** `Obstacle` — слой физики; `Floor`, `Walls & Obstacles`, `Interactive Objects`, `Trigger Overlay` — sorting layers для отрисовки.
6. **Все идентификаторы точек спавна — строчные, без пробелов**, например `point_left1`.

---

## 1. Мир и рендеринг

### 1.1. Прямоугольная сетка (псевдо-top-down)

- На сцену — один `Grid`.
- `Grid > Cell Layout = Rectangle`.
- `Cell Size` = `1 × 1`: сетка совпадает с тайлами `Square.png`, `DoorMarkers`, точками спавна и патруля.
- `Cell Swizzle = XYZ`.
- Изометрический layout не используется: он смещает якоря тайлов относительно дверей и точек, из-за чего персонажи и маркеры «съезжают».
- Все тайлмапы — дочерние объекты `Grid`.
- Камера — ортографическая; `CinemachineCamera` следует за игроком.
- Объём создаётся не геометрией, а Y-sorting: положение `z` для порядка отрисовки не используется.

### 1.2. Y-sorting

Обязательные настройки:

| Место | Параметр | Значение |
|---|---|---|
| `Project Settings > Graphics` | `Transparency Sort Mode` | `Custom Axis` |
| `Project Settings > Graphics` | `Transparency Sort Axis` | `X: 0, Y: 1, Z: 0` |
| `URP 2D Renderer` (`Renderer2D.asset`) | `Transparency Sort Mode` | `Custom Axis` |
| `URP 2D Renderer` | `Transparency Sort Axis` | `X: 0, Y: 1, Z: 0` |
| `SpriteRenderer` | `Sprite Sort Point` | `Pivot` |

- Пивот спрайтов персонажей и интерактивных объектов — **у ног**, а не по центру.
- Для тайлмапов Y-sorting работает через custom axis; отдельный `Sort Point` у `TilemapRenderer` не используется.
- Внутри одного sorting layer порядок задаётся Y-координатой; `Order in Layer` — только для служебных эффектов (тени, оверлеи).

### 1.3. Четыре sorting layers

| Sorting Layer | Назначение | Примеры |
|---|---|---|
| `Floor` | Пол, ковры, кафель, лужи | тайлмап пола, decals |
| `Walls & Obstacles` | Стены, мебель-препятствия, двери | тайлмап стен, шкафы |
| `Interactive Objects` | Объекты взаимодействия | двери, decoy, электрощиток |
| `Trigger Overlay` | Невидимые/полупрозрачные триггеры и подсветка | зоны переходов, HideSpot-подсветка |

Порядок слоёв сверху вниз: `Trigger Overlay` > `Interactive Objects` > `Walls & Obstacles` > `Floor`.

Исключение: `Player` и `Watchman` намеренно находятся на `Walls & Obstacles`, чтобы Y-sorting корректно перекрывал их стенами. Если для персонажей нужен отдельный layer, обязателен `Sorting Group` на корне персонажа.

### 1.4. Четыре тайлмапа

| Tilemap | Collider | Назначение |
|---|---|---|
| `Floor` | нет (или `TilemapCollider2D` без физики) | визуальный пол, surface-маркеры |
| `Walls & Obstacles` | `TilemapCollider2D` + `CompositeCollider2D`, слой `Obstacle` | стены, режут звук и зрение |
| `Interactive Objects` | точечные коллайдеры на объектах | шкафы, кровати, щитки |
| `Trigger Overlay` | `BoxCollider2D` с `Is Trigger` | переходы, комнаты, HideSpot |

> Слой физики `Obstacle` должен быть создан в `TagManager` и назначен стенам. Слой `Walls` из текущего прототипа можно переименовать в `Obstacle` без потери ссылок.

### 1.5. Отладочные указатели этажей

Для тестовой прогулки в каждой сцене создан мировой объект `FloorSign` с компонентом `TextMeshPro` (не UI).

| Сцена | Текст |
|---|---|
| `Scene0F1` | `1 ЭТАЖ (Вахта)` |
| `Scene1F2` | `2 ЭТАЖ` (две таблички: левая и правая лестница) |
| `Scene2F3` | `3 ЭТАЖ` |
| `Scene3F4` | `4 ЭТАЖ` |
| `Scene4F5` | `5 ЭТАЖ` |
| `Scene01WomanShower` | `ЖЕНСКИЙ ДУШ` |
| `Scene02ManShower` | `МУЖСКОЙ ДУШ` |

- `Sorting Layer = Walls & Obstacles`, `Order in Layer = 50` — текст рисуется поверх пола и стен.
- Позиция — над лестничной площадкой рядом с `Trigger_Up`/`Trigger_Down`.
- Шрифт — `LiberationSans SDF` из `Assets/TextMesh Pro/Resources/Fonts & Materials`.
- Это временный отладочный элемент: перед релизом его нужно удалить или скрыть.

---

## 2. Акустическая система (Noise Matrix)

### 2.1. Типы поверхностей

```csharp
public enum SurfaceType
{
    Carpet,
    Linoleum,
    Parquet,
    WetTile,
    DryTile
}
```

### 2.2. Матрица шума

Значения — радиус слышимости шага. `Quiet` — ходьба/крадущийся шаг, `Loud` — бег.

| Surface | Quiet radius | Loud radius | Особенность |
|---|---:|---:|---|
| `Carpet` / `Linoleum` | 1.5 | 4.0 | мягкое покрытие, глушит шаги |
| `Parquet` (советский) | 3.5 | 8.0 | 15% шанс «Скрип!», агр в радиусе 10 м |
| `WetTile` (мокрый кафель) | 2.0 | 6.0 | инерция скольжения |
| `DryTile` (сухой кафель) | 2.5 | 5.5 | — |

> В ТЗ ковёр и линолеум указаны одной строкой `1.5 / 4.0`; трактуем их как одинаковые параметры. Если нужны разные значения — разделить на две строки без изменения архитектуры.

### 2.3. Генерация импульса

Пайплайн:

1. `PlayerNoiseEmitter` на игроке раз в `stepInterval` (зависит от скорости) создаёт `NoiseEvent`.
2. `NoiseSystem` публикует событие:
   - `position` — точка шага;
   - `baseRadius` — из `NoiseMatrix` по `SurfaceType` и режиму движения;
   - `source` — `Player`, `Decoy`, `Creak`, `Door`, `FuseBox`;
   - `isCreak` — флаг скрипа.
3. `NoiseSystem` находит слушателей:
   - в рантайме — `Physics2D.OverlapCircleNonAlloc` с заранее выделенным буфером;
   - `OverlapCircleAll` допустим только в Editor-инструментах/гизмо, не в `Update`.
4. Для каждого слушателя (`INoiseListener`) выполняется `Physics2D.Raycast` до источника по слою `Obstacle`.
5. Каждое пересечение препятствия уменьшает эффективный радиус на 60%:
   `effectiveRadius *= 0.4f` (для двух стен — `0.16` и т.д.).
6. Если `distance <= effectiveRadius` — вызывается `OnNoiseHeard(in NoiseEvent)`.

```csharp
public readonly struct NoiseEvent
{
    public readonly Vector2 Position;
    public readonly float BaseRadius;
    public readonly NoiseSource Source;
    public readonly bool IsCreak;
}

public interface INoiseListener
{
    void OnNoiseHeard(in NoiseEvent noise);
}
```

### 2.4. Скрип паркета

- Проверка выполняется на каждом шаге по паркету.
- Шанс: **15%**.
- При срабатывании создаётся отдельный импульс с радиусом **10 м**, независимо от `Quiet`/`Loud`.
- Скрип имеет cooldown (например, 2 с), чтобы не спамить агр каждый кадр.
- Визуально/аудиально: звук скрипа + иконка шума над игроком.

### 2.5. Мокрый кафель: инерция

`SurfaceMovementModifier` меняет параметры `Rigidbody2D`/контроллера:

- `accelerationMultiplier < 1`;
- `decelerationMultiplier < 1`;
- `slideTime > 0` — после отпускания ввода скорость затухает не мгновенно;
- при резком развороте персонаж «заносит».

Параметры вынести в `SurfaceProfile` (ScriptableObject), чтобы не хардкодить.

### 2.6. Производительность

- Буфер `Collider2D[]` — статический, размер 32/64, создаётся один раз.
- `Physics2D.OverlapCircleNonAlloc` и `RaycastNonAlloc` — в рантайме.
- Никаких `new List`, `LINQ`, `string.Format` в горячем пути.
- События шума — `struct`, передача через `in`.

---

## 3. Стелс, зрение и свет

### 3.1. FOV врагов

| Зона | Угол | Дистанция | Реакция |
|---|---:|---:|---|
| Ближняя | 180° (полусфера) | ≤ 2 м | мгновенное обнаружение |
| Дальняя | 60° (конус) | 7–10 м (по этажу) | заполнение Detection Meter |

- Направление взгляда — `facingDirection`, обновляется по скорости/повороту.
- Стены (`Obstacle`) блокируют зрение через `Raycast2D`.
- Ближняя зона имеет приоритет над дальней.
- Вне конуса враг не видит, даже если игрок рядом.

### 3.2. Detection Meter

```
fillRate = baseFillRate
         * distanceFactor      // 1.0 вблизи, 0.3 на границе дальности
         * lightFactor         // 1.0 при свете, 0.4 в темноте
         * motionFactor        // 1.0 бег, 0.7 ходьба, 0.4 крадущийся шаг
```

- Meter: `0..1`.
- При `1.0` — переход в `Chase`.
- Вне поля зрения — decay до 0 за `memoryTime` (например, 3–5 с).
- При decay враг идёт в `Investigate` к последней известной точке.
- UI: шкала над врагом или в HUD; цвет — от жёлтого к красному.

### 3.3. HideSpot

Типы: шкаф, кровать, занавеска.

```csharp
public enum HideSpotType { Wardrobe, Bed, Curtain }
```

Правила:

- Вход/выход — по взаимодействию (`E`).
- Внутри: игрок не двигается, шум шагов = 0, спрайт скрыт/затемнён.
- Если враг **не** в состоянии `Chase` — игрок в HideSpot не обнаруживается.
- Если враг в `Chase` и видел, как игрок вошёл, — HideSpot «скомпрометирован»: враг подходит и проверяет.
- Если враг в `Chase`, но не видел вход — он теряет игрока и переходит в `Search`.
- Проверка состояния обязательна: `if (enemy.State == Chase && enemy.SawPlayerEnter) ...`.

### 3.4. Свет

- В сцене один `Global Light 2D`.
- `Light2D`/`Global Light 2D` влияет на `lightFactor` в Detection Meter.
- Электрощиток отключает глобальный свет (см. 4.2).
- В темноте враг видит хуже, но не слепнет полностью.

---

## 4. Спец-механики

### 4.1. Картонный Райан Гослинг (`RyanGoslingDecoy`)

- Устанавливается игроком из инвентаря.
- При установке создаёт шум радиусом **6 м**.
- Враги в радиусе 6 м и с линией видимости входят в состояние `Distracted`:
  - заморозка AI на **5–10 секунд** (случайно);
  - скорость = 0, текущее состояние запоминается и восстанавливается после таймера.
- Сам decoy имеет таймер жизни (например, 10 с), после чего **ломается**:
  - проигрывает анимацию/звук поломки;
  - создаёт короткий шум;
  - уничтожается/возвращается в пул.
- Одноразовый предмет; количество — в `LevelStateManager`/инвентаре.

### 4.2. Электрощитки (`FuseBox`)

- Интерактивный объект (`IInteractable`).
- При взаимодействии переключает питание этажа:
  - `Global Light 2D.enabled = false`;
  - радиус обзора врагов **× 0.5**;
  - скорость ходьбы врагов **× 0.5** (коэффициент вынести в конфиг);
  - Detection Meter заполняется медленнее.
- Повторное взаимодействие/ремонт возвращает питание.
- Состояние питания хранится в `LevelStateManager` и переживает переход между этажами.
- На этаже — один щиток; при нескольких щитках правило: свет включается, только если включены все.

---

## 5. Переходы между этажами и состояние уровня

### 5.1. Компоненты

| Компонент | Ответственность |
|---|---|
| `FloorTransition` | Триггер/взаимодействие; вызывает `SceneManagerEx.LoadFloor(sceneId, spawnId)` |
| `SceneManagerEx` | Валидация сцены, асинхронная загрузка, fade, pending spawn id, обработка ошибок |
| `PlayerSpawner` | Находит `PlayerSpawnPoint` по pending id, перемещает игрока, сбрасывает velocity |
| `PlayerSpawnPoint` | Точка с уникальным `pointId` и флагом `isDefaultStart` |
| `LevelStateManager` | Глобальное состояние: режим, затопление, баррикады, питание, предметы |

### 5.2. Реестр точек спавна

Обязательные идентификаторы:

| ID | Где используется |
|---|---|
| `point_left1` … `point_left5` | лестничные клетки этажей 0F1–4F5 |
| `point_attic` | чердак |
| `point_woman_shower` | женский душ |
| `point_man_shower` | мужской душ |

Правила:

- `pointId` — уникален в пределах сцены.
- Ровно одна точка со `isDefaultStart = true` на сцену.
- Имена — строго lowercase, без пробелов и лишних символов.
- `PlayerSpawnPoint` хранит `pointId`, `isDefaultStart`, направление взгляда.
- `PlayerSpawner` после использования очищает `pendingSpawnId`, чтобы рестарт не телепортировал игрока на старую точку.

### 5.3. Поток перехода

```
Player входит в FloorTransition
  -> нажимает E
  -> FloorTransition проверяет GameManager.CurrentState == Gameplay
  -> SceneManagerEx.LoadFloor(sceneId, spawnId)
      -> проверяет, что сцена есть в Build Settings
      -> сохраняет pendingSpawnId
      -> запускает async load + fade
  -> новая сцена: PlayerSpawner.Start()
      -> ищет PlayerSpawnPoint с pendingSpawnId
      -> если не найдена — warning + default point
      -> перемещает игрока, сбрасывает velocity, очищает pendingSpawnId
  -> LevelStateManager применяет состояние (затопление, баррикады, свет)
```

### 5.4. LevelStateManager

```csharp
public enum LevelMode
{
    Normal,
    BasementFlooded,
    FinalBarricades
}
```

Хранит:

- `LevelMode Mode`;
- `bool BasementFlooded`;
- `bool BarricadesBuilt`;
- `bool PowerOff`;
- счётчики/флаги предметов (decoy, ключи);
- событие `StateChanged`.

Правила:

- Живёт между сценами (`DontDestroyOnLoad`).
- Сбрасывается при новой игре.
- Не зависит от `static`-полей сцены и от domain reload.
- Влияет на сцену через явные обработчики/префабы, а не через прямые ссылки на объекты другой сцены.

### 5.5. Набор сцен

| Сцена | Назначение |
|---|---|
| `Scene0F1` | первый этаж, старт |
| `Scene1F2` | второй этаж |
| `Scene2F3` | третий этаж |
| `Scene3F4` | четвёртый этаж |
| `Scene4F5` | пятый этаж |
| `SceneAttic` | чердак (пока не создан) |
| `Scene01WomanShower` | женский душ |
| `Scene02ManShower` | мужской душ |

Все сцены обязаны быть в `File > Build Settings`. Имена файлов — без пробелов и суффиксов вида ` 1`.

---

## 6. Рантайм-архитектура и правила

### 6.1. Сервисы

- `GameManager` — состояние игры (`Gameplay`, `Pause`, `GameOver`), время.
- `LevelStateManager` — прогресс и режим уровня.
- `SceneManagerEx` — единственная точка загрузки сцен.
- `NoiseSystem` — обработка шума.
- `PlayerSpawner` — точка входа после загрузки сцены.

Порядок обновления:

1. Ввод.
2. Движение игрока.
3. Генерация шума.
4. Восприятие AI (слух → зрение → Detection Meter).
5. Поведение AI.
6. Переходы/интеракции.
7. UI.

### 6.2. Производительность

- Кэшировать `Rigidbody2D`, `PlayerController`, `Animator` в `Awake`.
- Не вызывать `GameObject.Find*`, `FindObjectsByType`, `GetComponent` в `Update`.
- Списки дверей/точек/врагов — реестры, обновляемые при загрузке сцены.
- Буферизованные `Physics2D.OverlapCircle(..., ContactFilter2D, Collider2D[])` и `RaycastNonAlloc` с фиксированными массивами.
- Пул для decoy, шумовых маркеров, всплывающих текстов.
- `WaitForSeconds` кэшировать.
- Профилировать `Profiler > GC Alloc` в погоне и при шуме.

### 6.3. Сохранение

- `LevelStateManager` сериализуется в JSON/PlayerPrefs.
- Сохранять: режим, затопление, баррикады, питание, использованные decoy, текущий этаж.
- Загрузка — через `SceneManagerEx`, а не прямым `SceneManager.LoadScene`.

### 6.4. Структура папок (целевая)

```
Assets/
  Scripts/
    Core/          GameManager, LevelStateManager, SceneManagerEx
    Player/        PlayerController, PlayerSpawner, PlayerNoiseEmitter
    AI/            WatchmanAI, EnemyVision, EnemyHearing, DetectionMeter
    Environment/   NoiseMatrix, SurfaceProfile, HideSpot, FuseBox
    Interactions/  FloorTransition, RyanGoslingDecoy, IInteractable
    UI/            DetectionMeterUI, GameOverUI
  Scenes/
  Settings/
```

Допустима постепенная миграция: сначала исправить блокеры, потом раскладывать по папкам.

---

## 7. Критерии приёмки

- [ ] `Grid` в режиме Rectangle; 4 тайлмапа созданы и назначачены на sorting layers.
- [ ] Y-sorting: `Custom Axis (0,1,0)` в Graphics и Renderer2D; `Sprite Sort Point = Pivot`.
- [ ] Созданы sorting layers: `Floor`, `Walls & Obstacles`, `Interactive Objects`, `Trigger Overlay`.
- [ ] В каждой сцене есть `FloorSign` с корректной подписью этажа на `Walls & Obstacles / 50`.
- [ ] `NoiseMatrix` содержит все 5 поверхностей; стены режут звук на 60%; паркет даёт 15% скрип на 10 м.
- [ ] Мокрый кафель имеет инерцию; параметры вынесены в `SurfaceProfile`.
- [ ] FOV: ближняя 180°/2 м — мгновенно; дальняя 60°/7–10 м — через Detection Meter.
- [ ] HideSpot работает и учитывает состояние `Chase`.
- [ ] `RyanGoslingDecoy`: 6 м, заморозка 5–10 с, поломка по таймеру.
- [ ] `FuseBox`: отключает `Global Light 2D`, режет обзор и скорость врагов.
- [ ] `SceneManagerEx` — единственный загрузчик сцен; все сцены в Build Settings.
- [ ] `PlayerSpawner` применяется после загрузки каждой сцены (централизованно или компонентом); все `point_*` из реестра находятся.
- [ ] `LevelStateManager` хранит `Normal` / `BasementFlooded` / `FinalBarricades` и переживает переходы.
- [ ] В профиле нет устойчивых GC-аллокаций в `Update` при погоне и шуме.
- [ ] Нет `Missing Script`, `Tag is not defined`, `Scene not in build settings` в консоли.

---

## Приложение A. Текущие расхождения прототипа

### Уже исправлено в текущей итерации

- `WatchmanAI` вынесен в `WatchmanAI.cs`; в сценах обновлён `m_EditorClassIdentifier`.
- Тег `Player` создан и назначен игроку; слой `Player` (7) добавлен; `CompareTag` больше не используется.
- Все 7 сцен добавлены в `EditorBuildSettings`; сцены душа переименованы без пробела и суффикса ` 1`.
- Точки спавна приведены к реестру `point_left1..5`, `point_right1..5`, `point_*_down`, `point_*_shower`.
- `PlayerSpawner` стал централизованным: `GameManager` вызывает его после загрузки любой сцены.
- `FloorTransition` и `GameManager` используют `SceneManagerEx`; отложенный spawn ID очищается после применения.
- `Grid` возвращён в `Rectangle`: изометрический layout смещал тайлы относительно дверей и точек. Y-sorting `Custom Axis (0,1,0)` и `Sprite Sort Point = Pivot` сохранены.
- Добавлены мировые `FloorSign` (`TextMeshPro`) с подписью этажа на `Walls & Obstacles / 50`.
- Объект с `GameOverManager` переименован в `GameOverManager`; в иерархии остался ровно один объект `GameManager`.
- Созданы sorting layers `Floor`, `Walls & Obstacles`, `Interactive Objects`, `Trigger Overlay`.
- `GameOverManager` связан с `GameManager`; переходы блокируются вне состояния `Gameplay`.

### Осталось привести к спецификации

- `Scene0F1`, `Scene01WomanShower` и `Scene02ManShower` всё ещё байт-в-байт одинаковые файлы: оригинальный контент первого этажа утрачен и должен быть восстановлен вручную.
- Нет сцен чердака и подвала; переходы в них пока отключены.
- `NoiseMatrix`, `HideSpot`, `DetectionMeter`, `RyanGoslingDecoy`, `FuseBox` ещё не реализованы.
- Сетка намеренно прямоугольная; художественный объём достигается сортировкой по Y и пивотами «у ног», а не изометрическими тайлами.
- AI всё ещё ходит по прямой и использует двери как обход стен; нужен полноценный pathfinding.
- `PlayerSpawner` больше не обязан быть в каждой сцене, но для отладки полезно оставить его на объекте `Player` во всех сценах.
