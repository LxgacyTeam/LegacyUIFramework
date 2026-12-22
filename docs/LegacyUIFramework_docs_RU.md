# LegacyUIFramework

`LegacyUIFramework.dll` — небольшая отдельная IMGUI-библиотека для Unity Mono/BepInEx-плагинов.
Она содержит собственный визуальный стиль, переиспользуемые helpers для перетаскиваемых окон и базовых UI-элементов, а также compatibility helpers для различий между версиями Unity.

Framework разрабатывается в рамках BigCityLegacy, но не зависит от feature-логики основного мода и может использоваться как отдельная DLL в других BepInEx-плагинах и играх с совместимым Unity Mono runtime.

## Проекты

```text
src/LegacyUIFramework/LegacyUIFramework.csproj
src/LegacyUIFramework.net35/LegacyUIFramework.net35.csproj

src/LegacyUIFramework.Example/LegacyUIFramework.Example.csproj
src/LegacyUIFramework.Example.net35/LegacyUIFramework.Example.csproj
```

Сборка framework:

```bash
dotnet build .\src\LegacyUIFramework\LegacyUIFramework.csproj -c Debug -p:GameDir="path\to\game\dir"
```

Сборка и копирование example-плагина в BepInEx:

```bash
dotnet build .\src\LegacyUIFramework.Example\LegacyUIFramework.Example.csproj -c Debug -p:GameDir="path\to\game\dir" -p:CopyToPlugins=true
```

Для своих плагинов скопируйте `LegacyUIFramework.dll` рядом с DLL плагина или в общую папку модулей BigCityLegacy, которую загружает BepInEx.

Для режима блокировки фонового ввода framework использует `0Harmony.dll` из `BepInEx/core` и `UnityEngine.UI.dll` + `UnityEngine.UIModule.dll` из `game_Data/Managed`. Дополнительные DLL копировать не нужно, если плагин работает внутри обычного BepInEx-окружения BigCityLegacy.

## Namespaces

```csharp
using BigCityLegacy.UI;
```

Основные публичные классы:

```text
LegacyUI                 static facade для controls и styles
LegacyUITheme            объект темы с palette, textures и styles
LegacyUIThemeScope       временное переключение темы для группы controls
LegacyUIPalette          редактируемая цветовая palette
LegacyUIWindow           перетаскиваемое стилизованное окно
LegacyUIWindowOptions    модификаторы окна
LegacyUIScrollView       scrollable area с ручным или автоматическим внутренним полотном
LegacyUIGuiScope         сохраняет/восстанавливает глобальное состояние Unity IMGUI
LegacyUILayout           маленький helper для ручной fixed-layout вёрстки
LegacyInput              compatibility wrapper для Unity Legacy Input API
```

## LegacyInput — совместимый Legacy Input API

`LegacyInput` предназначен для BepInEx-плагинов, одна сборка которых должна работать на разных поколениях Unity. В старых версиях движка класс `UnityEngine.Input` находился в монолитном `UnityEngine.dll`, а в более новых версиях Legacy Input вынесен в отдельный модуль `UnityEngine.InputLegacyModule.dll`. Если плагин напрямую компилируется с `Input.GetKeyDown(...)`, его assembly reference может оказаться привязан к конкретной структуре Unity assemblies reference-build-а.

`LegacyInput` не имеет compile-time ссылки на `UnityEngine.Input`. Во время `Init()` wrapper ищет тип `UnityEngine.Input` среди уже загруженных assemblies через reflection, создаёт delegates для поддерживаемых методов и затем использует их без повторного reflection lookup на каждом кадре.

Рекомендуется один раз явно инициализировать wrapper в `Awake()`:

```csharp
private void Awake()
{
    LegacyInput.Init();
}

private void Update()
{
    if (LegacyInput.GetKeyDown("f10") && window != null)
    {
        window.ToggleVisible();
        window.SavePrefs();
    }
}
```

`Init()` безопасно вызывать повторно: после первой попытки инициализации используется закэшированный результат. Методы wrapper-а также умеют лениво вызвать `Init()`, если он ещё не выполнялся, однако явный вызов в `Awake()` предпочтителен — delegates создаются в заранее определённый момент жизненного цикла плагина.

Состояние wrapper-а можно проверить через:

```csharp
bool initialized = LegacyInput.Initialized;
bool available = LegacyInput.Available;
```

`Available` означает, что `UnityEngine.Input` найден и как минимум строковый `GetKey(string)` удалось привязать к delegate. Отдельные API могут отсутствовать в необычной версии/сборке Unity; в таком случае соответствующие методы возвращают `false` или `0f`.

Поддерживаемые методы и свойства:

```csharp
// Keyboard
bool held = LegacyInput.GetKey("f10");
bool down = LegacyInput.GetKeyDown("f10");
bool up   = LegacyInput.GetKeyUp("f10");

// Mouse
bool mouseHeld = LegacyInput.GetMouseButton(0);
bool mouseDown = LegacyInput.GetMouseButtonDown(0);
bool mouseUp   = LegacyInput.GetMouseButtonUp(0);
Vector3 mousePosition = LegacyInput.MousePosition;

// Input Manager buttons
bool fire     = LegacyInput.GetButton("Fire1");
bool fireDown = LegacyInput.GetButtonDown("Fire1");
bool fireUp   = LegacyInput.GetButtonUp("Fire1");

// Input Manager axes
float horizontal = LegacyInput.GetAxis("Horizontal");
float raw         = LegacyInput.GetAxisRaw("Horizontal");

// Misc
bool anyKey = LegacyInput.AnyKey;
bool anyKeyDown = LegacyInput.AnyKeyDown;
```

Для keyboard API используются строковые имена клавиш, поддерживаемые стандартным `UnityEngine.Input.GetKey(string)`. `GetButton*` и `GetAxis*` работают с именами, реально определёнными в Input Manager конкретной игры.

> [!IMPORTANT]
> `LegacyInput` решает **assembly compatibility** между вариантами размещения `UnityEngine.Input`, но не является реализацией нового Unity Input System. Он требует, чтобы Legacy Input Manager (`UnityEngine.Input`) присутствовал и был доступен в игре. В современных Unity-проектах, собранных только с `Active Input Handling = Input System Package (New)`, Legacy Input может быть отключён; такой backend текущий wrapper не подменяет.

## Совместимость с версиями Unity

Нижний предел текущей версии определяется **структурой reference assemblies и .NET target framework проекта**.

Основной `LegacyUIFramework`:

- проект собирается как `net472`; готовая DLL рассчитана на Unity Mono runtime с совместимым .NET 4.x API;
- `.csproj` напрямую ссылается на модульные `UnityEngine.CoreModule.dll`, `UnityEngine.IMGUIModule.dll`, `UnityEngine.TextRenderingModule.dll` и `UnityEngine.UIModule.dll`; такая модульная структура UnityEngine официально появилась в Unity 2017.2;
- `LegacyUIInputBlocker` использует uGUI (`UnityEngine.UI.dll`, `Canvas`, `GraphicRaycaster`, `Image`), поэтому наличие Unity UI/uGUI является runtime-зависимостью framework;
- framework рассчитан на **Mono**-вариант Unity/BepInEx. IL2CPP в текущем виде не поддерживается.


`LegacyUIFramework.net35`- отдельная сборочная конфигурация LegacyUIFramework для старых Unity Mono игр, использующих профиль .NET Framework 3.5 и старую монолитную структуру Unity assemblies.

- target framework: `net35`;
- Unity API берётся из монолитного `UnityEngine.dll`;
- uGUI берётся из `UnityEngine.UI.dll`;
- исходники UI общие с основной сборкой, поэтому API двух вариантов не расходится.


Практически диапазон удобно считать так:

```text
Unity 2019.2 — Unity 6, Mono, .NET 4.x-compatible runtime
    основной рекомендуемый диапазон для текущей сборки

Unity 2017.2 — 2019.1
    условно совместимо, если конкретная игра собрана на .NET 4.x

Unity 4.6 — 2017.1, Mono, .NET 3.5 runtime
    поддерживается отдельным проектом LegacyUIFramework.net35;
    используются monolithic UnityEngine.dll + UnityEngine.UI.dll
```

> [!NOTE]
> `src/LegacyUIFramework/LegacyUIFramework.csproj` остаётся основной `net472`-сборкой
> `src/LegacyUIFramework.net35/LegacyUIFramework.net35.csproj` — альтернативная `net35`-сборка для старых Unity с монолитным UnityEngine.

Для Unity 2017.2+ рекомендуется обычный проект LegacyUIFramework, поскольку начиная с этой ветки Unity перешла на модульные `UnityEngine.*Module.dll`. При необходимости `net35` всё ещё может использоваться и на более новых Unity, но для этого нужен отдельный набор reference assemblies под конкретную игру.

## Минимальное окно

```csharp
using BepInEx;
using BigCityLegacy.UI;
using UnityEngine;

[BepInPlugin("my.plugin.ui", "My UI Plugin", "1.0.0")]
public sealed class MyUiPlugin : BaseUnityPlugin
{
    private LegacyUIWindow window;
    private string serverHost = "127.0.0.1";

    private void Awake()
    {
        LegacyInput.Init();

        window = new LegacyUIWindow(
            "My Window",
            new Rect(120f, 90f, 360f, 220f),
            new LegacyUIWindowOptions
            {
                ShowCloseButton = true,
                RightHint = "[F9]",
                PlayerPrefsKey = "MyUiPlugin.Window",
                FadeWhileDragging = true,
                DragAlpha = 0.65f,
                InputBlockMode = LegacyUIInputBlockMode.Window
            });
    }

    private void Update()
    {
        if (LegacyInput.GetKeyDown("f9"))
        {
            window.Visible = !window.Visible;
            window.SavePrefs();
        }
    }

    private void OnGUI()
    {
        if (window == null || !window.IsRendered) return;

        using (new LegacyUIGuiScope(-10000))
        {
            window.Draw(DrawContent);
        }
    }

    private void DrawContent(Rect content)
    {
        LegacyUILayout ui = new LegacyUILayout(content);

        Rect row = ui.Row(24f);
        LegacyUI.Label(new Rect(row.x, row.y, 90f, row.height), "Host");
        serverHost = LegacyUI.TextField(new Rect(row.x + 95f, row.y, row.width - 95f, row.height), serverHost);

        if (LegacyUI.GreenButton(ui.Row(26f), "Apply"))
        {
            Debug.Log("Host selected: " + serverHost);
        }
    }
}
```

## Модификаторы окна

`LegacyUIWindowOptions` сейчас поддерживает:

```csharp
new LegacyUIWindowOptions
{
    Draggable = true,
    ClampToScreen = true,
    ShowCloseButton = true,
    FadeWhileDragging = true,
    DragAlpha = 0.68f,
    BackgroundAlpha = 0.85f,
    Theme = customTheme,
    InputBlockMode = LegacyUIInputBlockMode.Window,
    HeaderHeight = 38f,
    ScreenPadding = 8f,
    RightHint = "[F8]",
    PlayerPrefsKey = "Some.Unique.Window.Key"
};
```

Если включён `FadeWhileDragging`, окно и все дочерние IMGUI-элементы рисуются с уменьшенной прозрачностью во время перетаскивания за заголовок.

`BackgroundAlpha` задаёт базовую прозрачность фона окна. Если значение равно `null`, при `BackdropBlur = true` используется `1f`, а при отключённом блюре — прозрачность из текущей темы. Явно заданное значение, включая `0f`, сохраняется. `BlurTintAlpha` по умолчанию равен `0.75f` и умножает прозрачность фона только при успешной отрисовке блюра; без доступного блюра фон рисуется с базовой прозрачностью. Значение по умолчанию вычисляется при отрисовке, поэтому переключение `BackdropBlur` не перезаписывает `BackgroundAlpha`.

Неявное значение `1f` и множитель `BlurTintAlpha` относятся только к фону самого окна. Вложенные панели (`LegacyUI.Panel` и фон `LegacyUIScrollView`) при незаданном `BackgroundAlpha` окна используют прозрачность своей текущей темы. Если `BackgroundAlpha` окна задан явно, панели наследуют это значение без множителя блюра; собственный `BackgroundAlpha` панели или ScrollView имеет приоритет. Наследование ограничено вызовом `window.Draw`: вложенное окно задаёт свой контекст, а при возврате или исключении восстанавливается предыдущий. Прозрачность анимации открытия и перетаскивания по-прежнему применяется ко всему содержимому.

`Theme` необязателен. Если он задан, только это окно и его содержимое рисуются в указанной теме. Глобальная тема framework не меняется.

`InputBlockMode` управляет тем, как окно поглощает события мыши после отрисовки собственных элементов:

```text
None   = 0 — не блокировать фоновые клики
Window = 1 — блокировать клики только внутри прямоугольника окна; режим по умолчанию
Screen = 2 — блокировать клики мыши по всему экрану, пока окно открыто
```

Если задан `PlayerPrefsKey`, framework сохраняет позицию, размер и видимость окна:

```text
<key>.x
<key>.y
<key>.w
<key>.h
<key>.visible
```

## Элементы управления

Framework содержит wrappers для часто используемых стилизованных controls:

```csharp
LegacyUI.Panel(rect);
LegacyUI.DrawBorder(rect);
LegacyUI.Separator(rect);
LegacyUI.Label(rect, "Label");
LegacyUI.Title(rect, "Title");
LegacyUI.MiniHint(rect, "Hint");
LegacyUI.Status(rect, "Status");
LegacyUI.HintBox(rect, "Hint box");

string value = LegacyUI.TextField(rect, value);
string text = LegacyUI.TextArea(rect, text);

bool clicked = LegacyUI.Button(rect, "Default");
bool ok = LegacyUI.GreenButton(rect, "Primary");
bool danger = LegacyUI.DangerButton(rect, "Danger");
bool activeTabClicked = LegacyUI.TabButton(rect, "Tab", selected);
bool enabled = LegacyUI.Toggle(rect, enabled, "Toggle label");

float x = LegacyUI.HorizontalSlider(rect, x, 0f, 1f);
float y = LegacyUI.VerticalSlider(rect, y, 0f, 1f);
float sx = LegacyUI.HorizontalScrollbar(rect, sx, 20f, 0f, 100f);
float sy = LegacyUI.VerticalScrollbar(rect, sy, 20f, 0f, 100f);
```

Helpers для sliders и scrollbars отрисовываются вручную и не зависят от изменения `GUI.skin`, поэтому несколько плагинов могут безопасно использовать framework, не конфликтуя за глобальное состояние skin.

`TextField` и `TextArea` автоматически применяют цвета редактирования текста из текущей активной темы: caret использует `Palette.TextBright`, а выделение — `Palette.Active` с уменьшенной прозрачностью. Unity хранит эти параметры в `GUI.skin.settings`, поэтому framework изменяет их только на время конкретного вызова text control и сразу восстанавливает предыдущие значения. Это работает с глобальной темой, `LegacyUI.WithTheme(...)`, темой окна и overload-ами отдельных элементов без постоянного изменения глобального `GUI.skin`.

## ScrollView

`LegacyUIScrollView` — отдельная scrollable area. `ViewRect` задаёт внешний видимый блок вместе со scrollbars, а `ContentRect` — виртуальное внутреннее полотно.

Конструктор с одним `Rect` включает автоматический расчёт внутреннего полотна. На каждом draw-проходе его размер пересчитывается по `LegacyUI`-элементам, отрисованным внутри callback, с добавлением `Padding`. Это позволяет напрямую строить динамические списки:

```csharp
private LegacyUIScrollView scrollView = new LegacyUIScrollView(
    new Rect(20f, 20f, 320f, 220f))
{
    Padding = 8f,
    ShowHorizontalScrollbar = false,
    ShowVerticalScrollbar = true
};

private void DrawFiles(string[] files)
{
    scrollView.Draw(delegate(Rect content)
    {
        LegacyUILayout list = new LegacyUILayout(content, 5f);
        for (int i = 0; i < files.Length; i++)
        {
            if (LegacyUI.Button(list.Row(26f), files[i]))
                Debug.Log(files[i]);
        }
    });
}
```

В автоматическом режиме `ContentRect` всегда не меньше видимой области контента и динамически увеличивается или уменьшается по текущим controls. Все стандартные helpers из `LegacyUI` автоматически участвуют в измерении. Если элемент рисуется напрямую через `GUI.*`, его `Rect` нужно зарегистрировать внутри callback вручную:

```csharp
Rect custom = new Rect(content.x, content.y + 40f, 500f, 24f);
GUI.Button(custom, "Raw IMGUI button");
scrollView.IncludeContentRect(custom);
```

Для фиксированного внутреннего полотна передайте второй `Rect` в конструктор либо присвойте `ContentRect`. Присваивание `ContentRect` автоматически отключает `AutoContentSize`:

```csharp
LegacyUIScrollView map = new LegacyUIScrollView(
    new Rect(20f, 20f, 320f, 220f),
    new Rect(0f, 0f, 900f, 700f));

map.Draw(delegate(Rect content)
{
    LegacyUI.Button(new Rect(content.x + 600f, content.y + 400f, 140f, 26f), "Far button");
});
```

`UseAutoContentSize()` возвращает динамический расчёт, а `ResetScroll()` сбрасывает прокрутку в левый верхний угол. `ShowHorizontalScrollbar` и `ShowVerticalScrollbar` управляют тем, какие оси резервируют место и рисуют стилизованные scrollbars framework. Для отдельного экземпляра также доступны `ScrollbarSize`, `ScrollbarSpacing`, `DrawBackground`, `BackgroundAlpha`, `ScrollPosition` и `Theme`.

Фон `LegacyUIScrollView` рисуется с непрозрачностью `Mathf.Clamp01(alpha) * 0.75f`, то есть на 25% ниже базового значения. Сначала выбирается собственный `BackgroundAlpha` ScrollView, затем явно заданный `BackgroundAlpha` содержащего окна, иначе `WindowBackground.a` текущей темы ScrollView. Например, `0.8f` даёт фон `0.6f`, а значение темы `0.85f` — `0.6375f`. Множитель влияет только на фон ScrollView, не на содержимое, рамку или полосы прокрутки; исходные настройки и палитра не изменяются.

### Виртуализация списков

Для длинного списка только для чтения используйте `DrawVisibleRows(rowCount, rowHeight, drawRow, rowSpacing)`. Метод рассчитывает размер всей области с учётом отступов и промежутков между строками. В колбэк попадают прямоугольник и индекс каждой видимой строки. Индексация начинается с нуля.

```csharp
scrollView.ShowHorizontalScrollbar = false;
scrollView.DrawVisibleRows(messages.Count, 18f, (row, index) =>
    LegacyUI.Label(row, messages[index]), rowSpacing: 2f);
```

Для строк разной высоты или области с горизонтальной прокруткой задайте полный `ContentRect` и вызовите `DrawVisible((content, viewport) => ...)`. Колбэк получает область содержимого с учётом отступов и видимую область в координатах содержимого. Например, по сохранённым координатам строк можно двоичным поиском найти первую строку, нижняя граница которой проходит ниже `viewport.yMin`, и продолжать отрисовку до строки, начало которой находится на уровне `viewport.yMax` или ниже.

Оба метода вызывают колбэки отрисовки только во время `Repaint`. Для кнопок, полей ввода и других элементов, обрабатывающих события IMGUI, используйте `Draw`.

> [!WARNING]
> **Warning — порядок объявления IMGUI-элементов рядом со ScrollView**
>
> `LegacyUIScrollView`, как и остальные элементы `LegacyUIFramework`, работает поверх Unity IMGUI. В IMGUI состояние интерактивных контролов связано с их внутренними `control ID`, которые Unity назначает в том числе на основании **порядка вызовов GUI-элементов внутри `OnGUI()`**.
>
> По этой причине следует соблюдать осторожность, если `ScrollView` содержит **динамическое количество элементов**, а после него в коде объявляются stateful-контролы, например `TextField`, `TextArea` или другие элементы, использующие keyboard/mouse focus.
>
> Например, потенциально проблемный порядок:
>
> ```csharp
> scroll.Draw(content =>
> {
>     for (int i = 0; i < dynamicItems.Count; i++)
>         LegacyUI.Button(...);
> });
>
> text = LegacyUI.TextField(textRect, text);
> ```
>
> Если количество элементов внутри `ScrollView` изменяется, количество созданных перед `TextField` IMGUI-контролов также изменяется. В некоторых версиях Unity это может привести к изменению внутреннего `control ID` поля между различными GUI events (`Layout`, `MouseDown`, `KeyDown`, `Repaint`).
>
> В результате визуально исправный `TextField` может вести себя некорректно:
>
> * не получать или терять keyboard focus;
> * не отображать caret;
> * не поддерживать выделение текста мышью;
> * терять текущую позицию курсора;
> * некорректно реагировать на клики или клавиатурный ввод.
>
> **Рекомендуемый подход:** интерактивные элементы, которым требуется стабильное состояние IMGUI, объявляйте **до динамического содержимого `ScrollView`**.
>
> ```csharp
> Rect scrollRect = ...;
> Rect textRect = ...;
>
> // Stateful controls first.
> text = LegacyUI.TextField(textRect, text);
>
> // Dynamic controls afterwards.
> scroll.ViewRect = scrollRect;
> scroll.Draw(content =>
> {
>     for (int i = 0; i < dynamicItems.Count; i++)
>         LegacyUI.Button(...);
> });
> ```
>
> Порядок вызовов IMGUI-элементов **не обязан совпадать с их визуальным расположением**. Положение элемента определяется переданным ему `Rect`, поэтому `TextField` можно вызвать раньше `ScrollView`, даже если визуально он находится ниже него.
>
> Особенно желательно использовать такой порядок для `TextField`, `TextArea` и других controls, состояние которых сохраняется Unity между GUI events.
>
> Также без необходимости не следует вручную комбинировать стандартный ввод IMGUI с `GUI.FocusControl`, собственным чтением `Input.inputString` или отдельной обработкой курсора/выделения. `LegacyUI.TextField` и `LegacyUI.TextArea` рассчитаны на штатный механизм фокуса Unity IMGUI.
>
> Сам `LegacyUIScrollView` при этом может содержать любое количество динамических `LegacyUI`-элементов. Ограничение относится именно к **стабильности порядка IMGUI controls, расположенных после динамически изменяющегося содержимого**.

## Масштабирование IMGUI

Масштабирование включено **по умолчанию** для всех контролов, рисуемых внутри `LegacyUIGuiScope`. Координаты `Rect`, размеры окон, `LegacyUILayout` и размеры `ScrollView` задаются **в виртуальных пикселях**, как и раньше. Библиотека применяет к их отрисовке общую матрицу `GUI.matrix`. Не умножайте `Rect` на коэффициент вручную.

По умолчанию режим `Automatic`: `min(Screen.width / 1920, Screen.height / 1080) × BaseScale`, ограниченный диапазоном `MinScale..MaxScale` (по умолчанию 0.75–4.0). Примеры при `BaseScale = 1`: FHD 1920×1080 → 1×, QHD 2560×1440 → 1.333×, UHD 3840×2160 → 2×. Для UHD 3× можно поставить `BaseScale = 1.5f`.

Настройки лучше хранить **отдельно для каждого плагина** (DLL framework может быть общей между несколькими плагинами):

```csharp
private readonly LegacyUIScaleSettings uiScale = new LegacyUIScaleSettings();

private void OnGUI()
{
    using (new LegacyUIGuiScope(-10000, uiScale))
    {
        window.Draw(DrawContent);
    }
}

// Настроить в Awake, из config, меню либо в любой удобный момент:
uiScale.Mode = LegacyUIScaleMode.Automatic;
uiScale.BaseScale = 1.5f;

// Альтернатива — точный коэффициент без привязки к разрешению:
uiScale.Mode = LegacyUIScaleMode.Manual;
uiScale.ManualScale = 1.25f;
```

Если не передавать `uiScale`, `LegacyUIGuiScope(-10000)` использует глобальные `LegacyUI.ScaleSettings` (по умолчанию automatic). `LegacyUI.Scale` возвращает эффективный коэффициент внутри текущего scope, `LegacyUI.VirtualScreenSize` — доступный размер экрана в виртуальных пикселях. `LegacyUI.MousePosition` предназначен для собственных обработчиков мыши. Стандартные окна, ползунки и input blocker автоматически учитывают масштаб.

Для отдельного окна доступен `LegacyUIWindowOptions.ScaleMultiplier` (по умолчанию 1×). Для группы/элемента:

```csharp
using (LegacyUI.WithScale(1.2f, new Vector2(buttonRect.x, buttonRect.y)))
{
    LegacyUI.Button(buttonRect, "Large button");
}
```

`WithScale` задаёт **относительный** множитель. Перегрузка с `pivot` сохраняет позицию опорной точки. Вложенные scopes перемножаются и автоматически возвращают прежнее `GUI.matrix` по `Dispose()`. Для размещения соседних увеличенных элементов в своём layout учитывайте занимаемое ими экранное пространство.

Не создавайте темы или stateful-контролы в `OnGUI()`; храните их как поля компонента, иначе можно получить лишние managed-аллокации и утечки нативных ресурсов Unity.

## LegacyUIDropdown

`LegacyUIDropdown` — stateful-контрол с постоянной шириной выпадающего списка (`PopupWidth`, 0 = ширина кнопки) и ограничением высоты (`MaxHeight`). Если вариантов больше, чем помещается, появляется прокрутка на базе `LegacyUIScrollView`. Выбранный индекс доступен через `SelectedIndex`, и событие `SelectionChanged` вызывается при изменении.

```csharp
// Awake:
dropdown = new LegacyUIDropdown(new[] { "Vanilla", "Sport", "Rally", "Drift" }, 0)
{
    PopupWidth = 260f,
    MaxHeight = 110f,
    ItemHeight = 27f
};

// OnGUI:
using (new LegacyUIGuiScope(-10000, uiScale))
{
    dropdown.HandlePopupInput(); // ДО остальных контролов, чтобы избежать click-through
    window.Draw(delegate(Rect area)
    {
        dropdown.Draw(new Rect(area.x, area.y + 60f, 210f, 27f));
    });
    dropdown.DrawPopup(); // ПОСЛЕ всего UI и ВНЕ GUI.BeginScrollView
}
```

`DrawPopup()` должен отрисовываться в том же координатном пространстве, что и `Draw()`, **последним**, вне clipping-областей `GUI.BeginScrollView/GUI.BeginGroup`. Внутри scrollview можно размещать кнопку-якорь только если вручную преобразовать координаты якоря в координаты внешнего GUI; проще располагать dropdown за пределами scrollview. `HandlePopupInput()` рекомендуется вызвать в начале OnGUI, чтобы контролы позади popup не перехватывали клики. При изменении списка используйте `Items`, не создавая новый dropdown каждый кадр.

## Counter

**Простой целочисленный счётчик** без состояния:

```csharp
quantity = LegacyUI.Counter(new Rect(15, 20, 200, 28), quantity,
                            step: 5, minValue: 0, maxValue: 100);
```

**Редактируемый числовой счётчик** с отдельным состоянием:

```csharp
// Awake:
boost = new LegacyUICounter(1.5f, 0.25f, 0f, 10f);
boost.NumberFormat = "0.00";

// OnGUI:
float selectedBoost = boost.Draw(new Rect(15, 60, 210, 28));
```

`Step` — цена одного нажатия ±; `MinValue` и `MaxValue` ограничивают значение. Значение можно вводить вручную (invariant формат с точкой); для запрета ввода установите `AllowTyping = false`. Опциональная `Theme` применяется только к счётчику. Для локального увеличения — `WithScale(...)`.

**Важно для IMGUI:** порядок stateful-контролов должен совпадать между `Layout`, `Repaint` и input events. Изменяемое количество кнопок в `ScrollView` перед `TextField`/`Counter` может сбросить caret/focus. Вызывайте поле ввода до динамического scrollview (визуальное расположение определяется `Rect`).


## Styles и тема

При необходимости можно обращаться к styles из framework напрямую:

```csharp
GUI.Label(rect, "Custom label", LegacyUI.Styles.Label);
GUI.Button(rect, "Custom", LegacyUI.Styles.Button);
```

Доступные свойства styles:

```text
Window
Label
Title
MiniHint
Hint
Status
TextField
TextArea
Button
GreenButton
DangerButton
Tab
CheckboxLabel
CloseButton
HorizontalSlider
HorizontalSliderThumb
VerticalSlider
VerticalSliderThumb
HorizontalScrollbar
HorizontalScrollbarThumb
VerticalScrollbar
VerticalScrollbarThumb
```

Чтобы глобально настроить цвета для одного плагина:

```csharp
LegacyUIPalette palette = new LegacyUIPalette();
palette.Active = new Color(0.20f, 0.45f, 0.80f, 1f);
palette.WindowBackground = new Color(0.04f, 0.04f, 0.05f, 0.88f);
LegacyUI.SetTheme(new LegacyUITheme(palette));
```

Глобальная тема по-прежнему удобна как тема по умолчанию для плагина, но также можно использовать и временные темы для отдельных окон, групп элементов или отдельных controls, не меняя глобальное состояние.

Создайте переиспользуемые темы один раз, например в `Awake()`:

```csharp
LegacyUIPalette bluePalette = new LegacyUIPalette();
bluePalette.Active = new Color(0.16f, 0.42f, 0.82f, 1f);
bluePalette.WindowBackground = new Color(0.04f, 0.05f, 0.08f, 0.88f);
LegacyUITheme blueTheme = new LegacyUITheme(bluePalette);
```

`LegacyUITheme` можно безопасно создавать в `Awake()` и другом коде инициализации вне `OnGUI`. Текстуры и стили создаются лениво при первом реальном рисовании. Если палитра изменяется уже после того, как тема была отрисована, вызовите `theme.Invalidate()` или замените палитру через `theme.SetPalette(...)`.

Использование темы для всего окна:

```csharp
window = new LegacyUIWindow(
    "Themed Window",
    new Rect(120f, 90f, 360f, 220f),
    new LegacyUIWindowOptions
    {
        Theme = blueTheme,
        ShowCloseButton = true
    });
```

Использование темы для группы controls:

```csharp
using (LegacyUI.WithTheme(blueTheme))
{
    LegacyUI.Panel(rect);
    LegacyUI.Title(titleRect, "Blue group");
    LegacyUI.Button(buttonRect, "Button");
}
```

Или тема только для одного элемента:

```csharp
LegacyUI.Button(rect, "Blue button", blueTheme);
LegacyUI.HorizontalSlider(rect, value, 0f, 1f, blueTheme);
LegacyUI.Panel(rect, 0.70f, blueTheme);
```

Scoped-темы работают как stack, поэтому вложенные темы разрешены. Освобождайте scope внутри того же `OnGUI`, где он был создан.

## Example plugin

`LegacyUIFramework.Example` рисует окно со следующими элементами:

```text
TextField
TextArea
Button
GreenButton
DangerButton
TabButton
Toggle
HintBox
ScrollView с автоматически рассчитываемым динамическим списком файлов
HorizontalScrollbar / VerticalScrollbar внутри ScrollView
Close button
Drag fade modifier
Input block mode switcher
Примеры themes для окна, группы и отдельного элемента
```

Этот плагин нужен только как пример использования. Для работы framework он не требуется.

## Правило интеграции для BigCityLegacy

Не переносить крупные необязательные UI helpers обратно в основной плагин BigCityLegacy. Новые плагины с большим количеством UI должны ссылаться на `LegacyUIFramework.dll` и хранить свою feature-логику в отдельных assemblies.

## Анимации

Анимации включены по умолчанию: окна и dropdown плавно появляются и исчезают, прозрачность при перетаскивании плавно меняется до `DragAlpha` и обратно, Toggle плавно меняет состояние, кнопки, вкладки, поля и ползунки реагируют на наведение. Длительности заданы в реальных секундах: пауза через `Time.timeScale = 0` не останавливает анимации. Нулевая длительность отключает отдельный переход, `Enabled = false` — все переходы данного объекта настроек.

```csharp
private readonly LegacyUIAnimationSettings animations = new LegacyUIAnimationSettings
{
    Enabled = true,
    WindowDuration = 0.18f,
    DragDuration = 0.12f,
    DropdownDuration = 0.14f,
    ToggleDuration = 0.12f,
    HoverDuration = 0.12f
};

// OnGUI: plugin defaults are scoped; other plugins keep their own settings.
using (new LegacyUIGuiScope(-10000, scaleSettings, animations))
{
    window.Draw(DrawContent);
}

// Optional per-window override:
window.Options.Animations = new LegacyUIAnimationSettings { WindowDuration = 0.3f };
// Or change the shared defaults outside plugin-specific scopes:
LegacyUI.AnimationSettings.Enabled = false;
```

`LegacyUI.WithAnimations(settings)` задаёт настройки для группы элементов. `LegacyUIWindowOptions.Animations` переопределяет настройки плагина; null наследует их. У dropdown есть собственное свойство `Animations`, по умолчанию наследуемое от якоря. Выход из scope восстанавливает настройки и GUI-состояние, в том числе при исключении.

`Visible` обозначает логическую видимость. Вызывайте `window.Draw(...)` на каждом проходе OnGUI или проверяйте `window.IsRendered`, чтобы fade-out успел закончиться. Не отключайте MonoBehaviour непосредственно в `Closed`: дождитесь `IsRendered == false`. Событие `Closed` по-прежнему вызывается сразу, а настройки сохраняют логическую видимость. Во время закрытия контент рисуется с отключённым вводом. `Opacity` возвращает текущую прозрачность окна. Dropdown сохраняет масштаб, тему и прозрачность якоря; вызывайте `DrawPopup()` последним, вне scroll-клипов, а `HandlePopupInput()` — перед окном.

## Прогрессбар

`LegacyUI.ProgressBar(rect, value, min, max, label)` отображает измеряемое значение. Для привязки через `Func<double>` используйте экземпляр `LegacyUIProgressBar` и `ValueProvider`; без callback используется поле `Value`. `Min` и `Max` можно менять между кадрами. Callback выполняется в GUI-потоке. Значение ограничивается диапазоном; поддерживается обратный диапазон. При равных границах или некорректном числе полоса пуста. Double позволяет работать с большими размерами загрузок. Элемент не принимает ввод и учитывается автоматическим расчётом ScrollView.

```csharp
LegacyUI.ProgressBar(new Rect(20, 90, 260, 22), health, 0d, 100d, "HP");

// Keep this instance across GUI calls:
var download = new LegacyUIProgressBar
{
    Min = 0d,
    Max = totalBytes,
    ValueProvider = () => downloadedBytes,
    ShowPercentage = true
};
// OnGUI:
download.Draw(new Rect(20, 120, 260, 22));

var palette = new LegacyUIPalette { ProgressFill = Color.green, ProgressTrack = Color.black };
var theme = new LegacyUITheme(palette);
using (LegacyUI.WithTheme(theme)) LegacyUI.ProgressBar(rect, currentValue, minimum, maximum);
```

Цвета задаются отдельно от кнопок и слайдеров: `LegacyUIPalette.ProgressFill` и `ProgressTrack`. По умолчанию подпись показывает процент; `ShowPercentage = false` скрывает её, `Label` задаёт свой текст. Прогрессбар и анимации доступны в основной и net35-сборках.

## Модуль блюра для MadOut2

Проект `src/LegacyUIFramework.Blur/LegacyUIFramework.Blur.csproj` собирает **LegacyUIFramework.Blur.dll** — необязательный модуль исключительно для **MadOut2 9.4**, использующего Built-in Render Pipeline. У модуля нет net35-сборки. Основная библиотека содержит только интерфейс `ILegacyUIBackdrop` и работает без этого модуля. BigCityLegacy подключает его на поддерживаемом клиенте; на dedicated/headless сервере он не создаётся.

```csharp
using BigCityLegacy.UI.Blur;

// MadOut2 9.4 client only; host owns the provider's lifetime:
LegacyBclBlur backdrop = LegacyBclBlur.Create(gameObject);
using (new LegacyUIGuiScope(-10000, scaleSettings, animations, backdrop))
    window.Draw(DrawContent);

window.Options.BackdropBlur = false; // disable for one window
window.Options.BlurTintAlpha = 0.75f;
// Or set window.Options.Backdrop to a specific ILegacyUIBackdrop provider.
```

Модуль использует реальную `Cam.me.unityCam` с запасным вариантом Camera.main. Добавленный image effect получает изображение до IMGUI и передаёт исходную сцену дальше без изменений. Основная камера пригодна для захвата и при рендере в `MainRenderTexture`: GameUI выводит эту текстуру на весь экран, поэтому координаты окон рассчитываются по размерам экрана независимо от масштаба рендера сцены. Другие камеры с offscreen-текстурами исключены. При прямом рендере на экран учитывается viewport камеры. Для блюра используется ссылка на штатный шейдер BlurBehind, его проход 0 и параметр `_Parameter`, с отдельным материалом. Состояние, настройки и глобальные shader-параметры штатного Canvas BlurBehind не изменяются. Восстановленный исходник шейдера является заглушкой реконструкции и не подменяет игровой шейдер.

Все окна используют общую уменьшенную текстуру; по умолчанию каждая сторона уменьшена в 4 раза. Настройки провайдера: `Downsample` (1–8), `Iterations` (0–4), `Radius` (0–8). Фрагмент фона следует за окном с учётом масштаба, viewport камеры и направления Y. При изменении разрешения или камеры ресурсы пересоздаются; при отсутствии окон, отключении или уничтожении освобождаются. Без подходящей камеры/шейдера или за пределами viewport используется обычный фон темы. `BlurTintAlpha` умножает прозрачность тонировки только при наличии блюра. Контент окна остаётся чётким.

## Состояние перетаскивания и ввод камеры

`window.isDragging` и `window.IsDragging` — read-only имена одного состояния захваченного перетаскивания заголовка. Состояние становится true при захвате заголовка левой кнопкой и сбрасывается при отпускании левой кнопки, закрытии окна, событии Ignore, отключении `Draggable` или обнаружении отпускания за пределами GUI. Отпускание другой кнопки не завершает перетаскивание левой. Флаг не зависит от анимации DragAlpha и не остаётся true во время возврата прозрачности.

`window.IsDragHandleAtScreenPoint(point)` проверяет последний отрисованный заголовок в физических пикселях экрана. Начало координат — снизу слева, как у Unity `Input.mousePosition`. Учитываются масштаб GUI/окна и область кнопки закрытия, которая исключена из захвата. Это позволяет игре исключить начальное нажатие из ввода камеры ещё до OnGUI, а через `isDragging` блокировать вращение на всём протяжении жеста. Эти проверки не создают экземпляры окон.

## BCL и Example-плагин

Блюр с более прозрачной тонировкой фона используется в окнах About, Server Connection, профиля игрока, апдейтера, VinylPort и его подтверждениях. Оверлей производительности также использует общий фон. У PointTool блюр явно отключён. При недоступности провайдера сохраняется обычный фон каждого окна.

Example-плагин имеет мягкую зависимость от BCL. При его наличии он получает компонент `ILegacyUIBackdrop` с объекта BCL и использует ту же текстуру захвата, без жёсткой зависимости от DLL BCL или Blur при сборке. Без BCL пример остаётся самостоятельным. В net35-примере эта интеграция также необязательна; совместимый провайдер там обычно отсутствует.

## Визуальные настройки HintBoxAlt

`LegacyUIHintBox` — состояние HintBoxAlt с `Visible`, `IsRendered`, `Opacity`, `Rect` и `Options`. Настройки `LegacyUIHintBoxOptions`: Theme, Animations (null наследует глобальные/scoped), Backdrop, BackdropBlur, BlurTintAlpha, BackgroundAlpha, BackgroundColor, ScaleMultiplier, Padding, DrawBorder и InputBlockMode. Цвет по умолчанию берётся из HintBackgroundAlt текущей темы. При включённом блюре неявная прозрачность фона равна 1; явно заданный BackgroundAlpha либо alpha собственного BackgroundColor имеет приоритет. BlurTintAlpha умножает фон только при успешном блюре. Контент остаётся чётким, а fade действует на весь блок по реальному времени. Draw восстанавливает GUI.color, GUI.enabled, тему и масштаб.

Существующий `LegacyUI.HintBoxAlt(rect, text)` использует fade-in и доступный провайдер блюра. `LegacyUI.StyledHintBoxAlt(rect, text, options)` предоставляет те же параметры в статическом вызове. Для управляемого fade-out используйте экземпляр: после Visible = false продолжайте Draw до IsRendered = false. Статический вызов не может рисовать fade-out после прекращения вызовов. Уменьшайте доступный virtual screen на ScaleMultiplier при самостоятельном вычислении положения. Модуль блюра остаётся отдельным, основная реализация HintBox работает также в net35.

```csharp
var hint = new LegacyUIHintBox(new Rect(20, 20, 400, 90), new LegacyUIHintBoxOptions
{
    BackdropBlur = true,
    BlurTintAlpha = 0.75f,
    BackgroundAlpha = 1f,
    BackgroundColor = new Color(0.03f, 0.03f, 0.04f, 1f),
    ScaleMultiplier = 1.5f,
    Animations = new LegacyUIAnimationSettings { WindowDuration = 0.2f }
});
// In OnGUI, also after setting Visible = false:
if (hint.IsRendered) hint.Draw("Text");
// A callback allows custom content inside the padding:
hint.Draw("", area => LegacyUI.Label(area, "Custom content"));
```


## ПКМ, контекстное меню, тултипы и иконки

Зона ПКМ принимает прямоугольник в текущей системе GUI и произвольный Action либо экземпляр контекстного меню. Меню использует ограниченный по высоте LegacyUIScrollView. HandleInput вызывается до обычных элементов, Draw — после окон и вне клипов. Тултип задаётся зоной с настраиваемой задержкой. Сохраняй экземпляры меню и тултипа между вызовами OnGUI. IconButton размещает Texture2D по центру либо слева вместе с текстом.

```csharp
private readonly LegacyUIContextMenu menu = new LegacyUIContextMenu();
private readonly LegacyUITooltip tooltip = new LegacyUITooltip { Delay = 0.6f };

// In OnGUI, inside LegacyUIGuiScope, before drawing windows.
menu.HandleInput();

using (new LegacyUIRightClickScope(rowRect, () => InspectSelected()))
using (tooltip.Zone(rowRect, "Inspect object", delay: 0.4f))
{
    LegacyUI.IconButton(rowRect, objectIcon, "Object", alignLeft: true);
}

// To open a menu, use the menu overload instead of an Action.
using (new LegacyUIRightClickScope(otherRect, menu))
{
    LegacyUI.Label(otherRect, "Right click");
}

// Populate menu.Items with LegacyUIContextItem(text, action).
// Use LegacyUIContextItem.Divider() for separators.
// These calls belong after all windows and scrollviews, in the root GUI scope.
menu.Draw();
tooltip.Draw();
```

## Недоступные элементы (disabled)

`LegacyUI.DisabledScope(condition)` отключает элемент или группу. Вложенная область не включает элементы, если родитель уже отключён. Состояние также поддерживает обычный `GUI.enabled = false`.

```csharp
using (LegacyUI.DisabledScope(selected == null))
{
    if (LegacyUI.IconButton(rect, icon, "Удалить", true)) DeleteSelected();
}
```

Кнопки, вкладки, переключатели, поля, слайдеры, dropdown и счётчики не принимают ввод в этом состоянии. Фон и текст темнеют, hover-подсветка отключается; у иконок кнопок непрозрачность умножается на `0.5`. Параметры темы: `Palette.DisabledBrightness` (по умолчанию `0.55`) и `Palette.DisabledIconAlpha` (`0.5`). Исходные `GUI.enabled` и цвет восстанавливаются при выходе из области, в том числе при исключении. Вложенные области не усиливают затемнение. У `LegacyUIDropdown` и `LegacyUICounter` также есть `Enabled` (по умолчанию `true`). Отключение dropdown закрывает список; отключение счётчика отменяет незавершённый ввод.

### Недоступное окно

`window.Enabled = false` (или `window.Disabled = true`) отключает элементы, закрытие и перетаскивание всего окна. Прозрачность плавно меняется до `Options.DisabledAlpha`, а если оно не задано — до `DragAlpha`. По умолчанию окно доступно. Для дочерних окон рисуйте отключённое родительское окно первым, затем активное дочернее. Родитель не поглощает IMGUI-события, необходимые дочернему окну; блокировка игрового ввода в его области сохраняется согласно `InputBlockMode`. Восстановите `Enabled = true` после закрытия дочернего окна.
