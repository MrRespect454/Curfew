# CURFEW — инструкция по настройке в Unity

> Файл описывает, что уже изменено в проекте и что нужно проверить руками в инспекторе.
> Правки сцен выполнены на уровне YAML, поэтому после открытия проекта Unity должна
> импортировать сцены и скрипты заново.

## 1. Перед первым запуском

1. Открой проект в Unity `6000.5.2f1` и дождись окончания импорта.
2. Открой `Window → General → Console` и убедись, что нет ошибок:
   - `Tag: Player is not defined`;
   - `Missing Script` на объекте `Watchman`;
   - `Scene ... has not been added to the build settings`.
3. Не сохраняй сцены поверх текущих, пока не проверишь их. Резервная копия:
   `Backups/2026-12-06_before_phase1_2`.

## 2. Build Settings

`File → Build Profiles → Scene List` — должны быть все 7 сцен в таком порядке:

| Индекс | Сцена |
|---:|---|
| 0 | `Assets/Scenes/Scene0F1.unity` |
| 1 | `Assets/Scenes/Scene1F2.unity` |
| 2 | `Assets/Scenes/Scene2F3.unity` |
| 3 | `Assets/Scenes/Scene3F4.unity` |
| 4 | `Assets/Scenes/Scene4F5.unity` |
| 5 | `Assets/Scenes/Scene01WomanShower.unity` |
| 6 | `Assets/Scenes/Scene02ManShower.unity` |

Если Unity пересортировала список — оставь `Scene0F1` первым, это стартовая сцена.

## 3. Grid и тайлмапы

Для каждого объекта `Grid`:

1. `Cell Layout` = `Rectangle`.
2. `Cell Swizzle` = `XYZ`.
3. `Cell Size` = `1, 1, 0` (квадратный тайл `Square.png`).

Сетка намеренно прямоугольная: изометрический layout смещал тайлы относительно
`DoorMarkers`, точек спавна и патруля. Объём сцены создаётся Y-sorting, а не
геометрией сетки.

Для каждого `TilemapRenderer`:

| Объект | Sorting Layer | Order in Layer |
|---|---|---:|
| `Floor` | `Floor` | `-10` |
| `Walls` | `Walls & Obstacles` | `0` |
| `Door`, `Doors_staircase` | `Interactive Objects` | `0` |
| `Player`, `Watchman` | `Walls & Obstacles` | `0` |

`Player` и `Watchman` специально оставлены на одном sorting layer со стенами:
только так Y-sorting корректно перекрывает персонажа стеной. Если позже
понадобится отдельный слой `Characters`, используй `Sorting Group` на корне
персонажа, иначе стены перестанут его перекрывать.

`Trigger Overlay` пока зарезервирован под будущие визуальные триггеры.

### 3.1. Таблички этажей

В каждой сцене создан объект `FloorSign` с мировым `TextMeshPro` (не UI):

| Сцена | Подпись |
|---|---|
| `Scene0F1` | `1 ЭТАЖ (Вахта)` |
| `Scene1F2` | `2 ЭТАЖ` (две таблички: левая и правая лестница) |
| `Scene2F3` | `3 ЭТАЖ` |
| `Scene3F4` | `4 ЭТАЖ` |
| `Scene4F5` | `5 ЭТАЖ` |
| `Scene01WomanShower` | `ЖЕНСКИЙ ДУШ` |
| `Scene02ManShower` | `МУЖСКОЙ ДУШ` |

У `MeshRenderer` таблички:

- `Sorting Layer` = `Walls & Obstacles`;
- `Order in Layer` = `50`.

Таблички висят над лестничной площадкой и нужны только для тестов. Перед
релизом их надо удалить или скрыть.

## 4. Y-sorting и пивоты

Уже выставлено в проекте:

- `Project Settings → Graphics → Transparency Sort Mode` = `Custom Axis`;
- ось `(0, 1, 0)`;
- то же самое в `Assets/Settings/Renderer2D.asset`;
- у `Player` и `Watchman` `Sprite Sort Point = Pivot`.

Что нужно сделать руками:

1. Открой спрайт игрока и вахтёрши в `Sprite Editor`.
2. Поставь pivot в точку «у ног»: обычно `Custom Pivot`, `(0.5, 0)`.
3. Если спрайт импортирован как единый лист — pivot задаётся в импортных настройках
   или через `Sprite Editor → Pivot → Custom`.
4. Без пивота «у ног» Y-sorting будет сортировать по центру спрайта и персонаж
   будет «проваливаться» за стену.

Для персонажей и мебели важнее пивот «у ног»: Y-sorting сортирует по опорной
точке, а не по центру спрайта. Если пивот останется в центре, персонаж будет
«проваливаться» за стену. Сама сетка при этом остаётся прямоугольной.

## 5. Игрок

На объекте `Player` в каждой сцене:

1. `Tag` = `Player`.
2. `Layer` = `Player` (слой 7).
3. Если коллайдер находится на дочернем объекте — поставь слой `Player` и ему.
4. `Rigidbody2D`:
   - `Interpolate` = `Interpolate`;
   - `Collision Detection` = `Continuous`;
   - `Gravity Scale` = `0`;
   - `Constraints` = `Freeze Rotation Z`.

Слой `Player` важен для слуха вахтёрши: `WatchmanAI` ищет игрока через
`Physics2D.OverlapCircle` с маской `Player`.

## 6. Вахтёрша

На объекте `Watchman` в каждой сцене проверь:

- `Player` — ссылка на `Transform` игрока;
- `Point A`, `Point B` — точки патруля;
- `Obstacle Layer` — только слой `Walls` (бит 6), не добавляй туда `Player`;
- `Sight Distance` = `8` (временное значение до внедрения FOV);
- `Hearing Radius` = `6`;
- `Wall Sound Attenuation` = `0.4` (стена режет звук на 60%);
- `Catch Radius` = `0.5`;
- `Max Doors To Check` = `3`;
- `Time To Knock` = `2.5`.

Поле `Wall Sound Attenuation` новое. Если после импорта оно показывает `0`,
поставь `0.4` вручную.

Не удаляй `Assets/Scripts/WatchmanAI.cs.meta`: его GUID
`989577c8e4e265141a56e9e4a5fab514` привязан к компоненту `Watchman` во всех
сценах. Если мета-файл потеряется, Unity покажет `Missing Script`.

## 7. Спавн и переходы

Используется реестр точек:

| Суффикс | Где находится |
|---|---|
| `point_leftN` | левая лестница, верхняя площадка |
| `point_leftN_down` | левая лестница, нижняя площадка |
| `point_rightN` | правая лестница, верхняя площадка |
| `point_rightN_down` | правая лестница, нижняя площадка |
| `point_man_shower` | мужской душ |
| `point_woman_shower` | женский душ |

`N` — номер этажа: `Scene0F1` = 1, `Scene1F2` = 2, `Scene2F3` = 3,
`Scene3F4` = 4, `Scene4F5` = 5.

Проверь у каждого `FloorTransition`:

- `Scene To Load` — имя сцены без пробелов;
- `Spawn Point On Next Scene` — ID из таблицы выше;
- `Trigger_Down` в `Scene0F1` и `Trigger_Up` в `Scene4F5` специально пустые:
  подвала и шестого этажа пока нет.

`PlayerSpawner` больше не нужно добавлять в каждую сцену вручную:
`GameManager` вызывает его после загрузки любой сцены. Компонент на `Player`
в `Scene1F2` оставлен как страховка для точечного Play Mode.

## 8. GameManager и Game Over

- В каждой сцене есть объект `GameManager` с одноимённым скриптом. После старта
  он становится `DontDestroyOnLoad`; дубликаты в следующих сценах уничтожаются.
- Объект с `GameOverManager` переименован в `GameOverManager`: раньше он тоже
  назывался `GameManager`, из-за чего иерархия выглядела как дубль. Удалять его
  нельзя — это UI поражения.
- `GameOverManager.Level Select Scene Name` теперь `LevelSelect`. Такой сцены
  пока нет: кнопка «В меню» напишет предупреждение и перезапустит уровень.
  Создай `LevelSelect` и добавь её в Build Settings либо укажи существующую сцену.
- `GameOverManager.Game Over Panel` должен быть назначен.

## 9. Что осталось сделать руками

1. **Восстановить `Scene0F1`.** `Scene0F1`, `Scene01WomanShower` и
   `Scene02ManShower` до сих пор байт-в-байт одинаковые. Это не исправляется
   кодом: нужен оригинальный контент первого этажа или ручная пересборка.
2. **Создать чердак и подвал.** Переходы в них пока отключены.
3. **Доделать FOV, Noise Matrix, HideSpot, Detection Meter, decoy, fuse box.**
   Это следующие фазы, в этой итерации они не реализованы.
4. **Проверить AI-навигацию.** Вахтёрша по-прежнему ходит по прямой и обходит
   стены через ближайшую дверь. Для нормального поведения нужен pathfinding.

## 10. Быстрый smoke-test

1. Открой `Scene0F1`, нажми Play.
2. В консоли не должно быть `Tag is not defined` и `Missing Script`.
3. Над лестничной площадкой должна быть видна табличка `1 ЭТАЖ (Вахта)`.
4. Игрок должен появиться в `point_left1`.
5. Подойди к `Trigger_Up`, нажми `E` → должна загрузиться `Scene1F2`,
   игрок — в `point_left2_down`; над площадкой видна табличка `2 ЭТАЖ`.
6. Из `Scene1F2` по левой лестнице вверх → `Scene2F3`; вниз → `Scene0F1`.
7. С правой лестницы вниз → `Scene02ManShower`; обратно вверх → `Scene1F2`.
8. Дай вахтёрше догнать игрока: должен появиться экран поражения,
   `Time.timeScale = 0`.
9. Нажми `Restart`: сцена перезагружается, `Time.timeScale = 1`.
10. Проверь `Profiler → GC Alloc` в момент погони: в `Update` не должно быть
    постоянных аллокаций от поиска дверей и слуха.

## 11. Git

Репозитория в проекте пока нет. Перед дальнейшими правками рекомендую:

```bash
git init
git add .
git commit -m "feat(level): restore rectangle grid and add floor signs"
```

Перед `git add` создай `.gitignore` для Unity (`Library/`, `Temp/`, `Logs/`,
`obj/`, `Build/`, `*.csproj`, `*.sln`).
