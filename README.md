# 🧊 WPF Minecraft Skin Viewer

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Platform: .NET](https://img.shields.io/badge/Platform-.NET%209%2B-blue.svg)]()

Лёгкий WPF-компонент для отображения скинов Minecraft в 3D. Подходит для лаунчеров, личных кабинетов и редакторов скинов.

A lightweight WPF component for displaying Minecraft skins in 3D. Suitable for launchers, user profiles, and skin editors.

Проект не использует Unity или тяжёлые 3D-библиотеки. В `SkinView` можно выбрать управляемый CPU-растеризатор с per-pixel depth buffer или стандартный WPF `Viewport3D` для более отзывчивого взаимодействия.

The project avoids Unity and heavyweight 3D libraries. `SkinView` can use either a managed CPU rasterizer with a per-pixel depth buffer or the standard WPF `Viewport3D` for more responsive interaction.

---

## ✨ Ключевые особенности / Key Features

* **Два режима рендеринга**: `Managed` даёт точный per-pixel depth test, а `WpfViewport3D` использует стандартный WPF 3D pipeline и обычно лучше подходит для интенсивного ручного вращения.

  **Two rendering modes**: `Managed` provides an exact per-pixel depth test, while `WpfViewport3D` uses the standard WPF 3D pipeline and is generally better for intensive mouse dragging.

* **Слои скина**: Отрисовываются базовая модель и внешние слои — например, волосы, куртка и рукава.

  **Skin overlays**: Both the base model and outer layers—such as hair, jackets, and sleeves—are rendered.

* **Slim/Classic**: Тип Slim определяется по стандартному альфа-маркеру; для Slim используются руки шириной 3 пикселя.

  **Slim/Classic models**: Slim is detected using the standard alpha marker, and Slim arms are rendered 3 pixels wide.

* **Управление**: Автовращение включено по умолчанию. Пользователь также может вращать модель мышью.

  **Interaction**: Automatic rotation is enabled by default. Users can also rotate the model with the mouse.

* **Пиксельная текстура**: Используются ближайшая фильтрация и UV-границы по центрам крайних texel-ов, чтобы соседние участки атласа не просачивались на грани.

  **Pixel-art textures**: Nearest-neighbor scaling and UV bounds aligned to edge texel centers help prevent neighboring atlas pixels from bleeding onto faces.

---

## 🚀 Быстрый старт / Quick Start

### 1. Установка / Installation

Скопируйте `TestSolution/SkinView.cs` в WPF-проект на .NET 9 или новее. Контрол находится в namespace `WpfMinecraftSkinViewer.Controls`.

Copy `TestSolution/SkinView.cs` into a WPF project targeting .NET 9 or later. The control is in the `WpfMinecraftSkinViewer.Controls` namespace.

Поддерживаются стандартные квадратные скины Minecraft `64×64` и их равномерно увеличенные варианты (`128×128`, `256×256` и т. п.). Старый формат `64×32` и другие пропорции не поддерживаются; неподдерживаемый размер будет отклонён свойством `SkinSource`.

Standard square Minecraft skins (`64×64`) and uniformly scaled versions (`128×128`, `256×256`, and so on) are supported. The legacy `64×32` format and other aspect ratios are not supported; `SkinSource` rejects unsupported dimensions.

### 2. Подключение в XAML / Add the control in XAML

Объявите namespace и добавьте `SkinView` в разметку. В примере автовращение явно включено.

Declare the namespace and add `SkinView` to your XAML. Automatic rotation is explicitly enabled in this example.

```xml
<Window ... xmlns:skin="clr-namespace:WpfMinecraftSkinViewer.Controls">
    <skin:SkinView x:Name="PlayerPreview"
                   Width="300"
                   Height="400"
                   SkinSource="{Binding MyBitmapImage}"
                   RendererMode="Managed"
                   AutoRotate="True"
                   RotationSpeed="25"
                   AutoRotateDelay="0:0:4"
                   MaximumVerticalAngle="70"
                   MouseSensitivity="1" />
</Window>
```

### 3. Загрузка скина / Load a skin

Передайте изображение `BitmapSource` в `SkinSource` через binding или напрямую из кода.

Assign a `BitmapSource` to `SkinSource` using a binding or directly from code.

```csharp
PlayerPreview.SkinSource = new BitmapImage(new Uri("https://minotar.net/skin/Steve", UriKind.Absolute));
```

---

## ⚙️ Настройки SkinView / SkinView Properties

Все перечисленные ниже параметры — публичные WPF Dependency Properties. Их можно задавать в XAML, привязывать к ViewModel или устанавливать из кода.

All properties listed below are public WPF Dependency Properties. Set them in XAML, bind them to a view model, or assign them from code.

| Свойство / Property | Тип / Type | По умолчанию / Default | Описание / Description |
|---|---|---|---|
| `SkinSource` | `BitmapSource?` | `null` | RU: Источник текстуры скина. При `null` модель очищается. Допустимы квадратные текстуры размером `64×64` или кратным ему. <br> EN: Skin texture source. Setting it to `null` clears the model. Supported textures are square and `64×64` or an integer multiple. |
| `AutoRotate` | `bool` | `true` | RU: Включает или отключает автовращение. Отключение не блокирует ручное вращение мышью. <br> EN: Enables or disables automatic rotation. Disabling it does not prevent mouse dragging. |
| `RotationSpeed` | `double` | `25` | RU: Скорость автовращения в градусах в секунду. Допустимо конечное значение `>= 0`; `0` останавливает автоповорот. <br> EN: Automatic rotation speed in degrees per second. Must be a finite value `>= 0`; `0` stops automatic rotation. |
| `AutoRotateDelay` | `TimeSpan` | `00:00:04` | RU: Пауза после последнего взаимодействия мышью перед возобновлением автовращения. Допустимо `>= 0`. <br> EN: Delay after the last mouse interaction before automatic rotation resumes. Must be `>= 0`. |
| `MaximumVerticalAngle` | `double` | `70` | RU: Максимальный наклон модели вверх/вниз в градусах. Допустимый диапазон: `0–90`. <br> EN: Maximum upward/downward model tilt in degrees. Valid range: `0–90`. |
| `MouseSensitivity` | `double` | `1` | RU: Чувствительность ручного вращения в градусах на DIP перемещения мыши. Допустимо конечное значение `>= 0`; `0` отключает вращение мышью. <br> EN: Mouse-drag rotation sensitivity in degrees per DIP moved. Must be a finite value `>= 0`; `0` disables mouse rotation. |
| `RendererMode` | `SkinRendererMode` | `Managed` | RU: `Managed` использует собственный CPU-растеризатор с управляемой глубиной и более чётким устранением Z-fighting. `WpfViewport3D` использует стандартный рендерер WPF для более отзывчивого вращения, но мерцание Z-fighting может вернуться. <br> EN: `Managed` uses the custom CPU rasterizer with controlled depth and more reliable Z-fighting elimination. `WpfViewport3D` uses the standard WPF renderer for more responsive rotation, but Z-fighting may return. |

Пример биндинга переключателя автовращения: `AutoRotate="{Binding IsAutoRotateEnabled}"`. Для тестового окна автовращение явно включено.

To bind the automatic-rotation toggle, use `AutoRotate="{Binding IsAutoRotateEnabled}"`. Automatic rotation is explicitly enabled in the demo window.

---

## 🛠 Техническое устройство / Implementation Notes

**Геометрия**: Части модели собираются вручную через `MeshGeometry3D` с UV-координатами стандартной развёртки Minecraft.

**Geometry**: Model parts are built manually with `MeshGeometry3D` and UV coordinates for the standard Minecraft skin layout.

**Растеризация**: В режиме `Managed` `ManagedSkinRenderer` преобразует меши в экранные треугольники, семплирует BGRA-текстуру ближайшим texel-ом и ведёт depth buffer отдельно для каждого пикселя. При равной глубине оверлеи имеют явный приоритет. В режиме `WpfViewport3D` та же геометрия выводится стандартным `Viewport3D` WPF.

**Rasterization**: In `Managed` mode, `ManagedSkinRenderer` transforms meshes into screen-space triangles, samples the BGRA texture with nearest-texel filtering, and keeps a per-pixel depth buffer. Overlays have explicit priority when depths are equal. `WpfViewport3D` renders the same geometry through WPF's standard `Viewport3D`.

**Второй вариант вывода — CPU-рендерер**: `ManagedSkinRenderer` реализован GitHub Copilot в рамках этого обновления по запросу и обратной связи автора проекта. Этот программный рендерер выполняет растеризацию на CPU и даёт прямой контроль над глубиной для борьбы с Z-fighting; исходный WPF `Viewport3D` оставлен как более отзывчивая альтернатива при ручном вращении.

**Second rendering path — CPU renderer**: `ManagedSkinRenderer` was implemented by GitHub Copilot for this update in response to the project author's request and feedback. This software renderer rasterizes on the CPU and provides direct depth control to address Z-fighting; the original WPF `Viewport3D` remains available as a more responsive option for mouse dragging.

**Оптимизация CPU**: Координаты треугольников интерполируются инкрементально по строкам пикселей; задние грани полностью непрозрачных участков отбрасываются. Во время ручного вращения несколько событий мыши объединяются в один CPU-рендер на кадр. Прозрачные участки остаются двусторонними.

**CPU optimization**: Triangle attributes are interpolated incrementally across pixel rows, and backfaces of fully opaque regions are culled. Multiple mouse-move events are coalesced into at most one CPU render per frame while dragging. Transparent regions remain two-sided.

**Камера**: Диапазон near/far clipping plane сужен под размеры модели. При изменении габаритов модели пересмотрите `NearPlaneDistance` и `FarPlaneDistance` в `ManagedSkinRenderer`.

**Camera**: The near/far clipping range is tightened to the model bounds. If you change the model dimensions, review `NearPlaneDistance` and `FarPlaneDistance` in `ManagedSkinRenderer`.

---

## ⚠️ Ограничения / Limitations

**UI-поток**: WPF обновляет 3D-сцену на UI-потоке. Автовращение синхронизировано с событиями рендеринга WPF и приостанавливается, когда контрол выгружен; блокировка UI всё равно остановит отображение кадров.

**UI thread**: WPF updates the 3D scene on the UI thread. Automatic rotation follows WPF rendering events and pauses while the control is unloaded; a blocked UI thread will still prevent frames from being displayed.

**Z-fighting**: В режиме `Managed` собственный depth buffer сравнивает глубину каждого фрагмента, а для одинаковой глубины использует явный приоритет слоя. Это устраняет зависимость от порядка отрисовки оверлея и тела. В `WpfViewport3D` используются стандартные правила глубины WPF, поэтому Z-fighting может быть заметен.

**Z-fighting**: In `Managed` mode the custom depth buffer compares every fragment, with an explicit layer priority for equal depths. This removes draw-order ambiguity between overlays and the base model. `WpfViewport3D` uses WPF's standard depth handling, so Z-fighting may be visible.

**Slim-маркер**: Определение модели основано на прозрачности стандартного пикселя-маркера. Если этот пиксель перекрашен, Slim-скин может определиться как Classic.

**Slim marker**: Model detection relies on the transparency of the standard marker pixel. If that pixel is painted over, a Slim skin may be detected as Classic.

**Формат скина**: Формат `64×32` и изображения с другим соотношением сторон не поддерживаются.

**Skin format**: The `64×32` format and images with other aspect ratios are not supported.

**Производительность**: `Managed` растеризует на CPU и на UI-потоке; ручные события мыши ограничены частотой кадров, но большие области всё ещё увеличивают стоимость. Для более быстрого интерактивного вращения выберите `RendererMode="WpfViewport3D"`.

**Performance**: `Managed` rasterizes on the CPU and UI thread; mouse updates are coalesced to the frame rate, but larger controls still cost more. Choose `RendererMode="WpfViewport3D"` for more responsive interactive rotation.

---

## 🤝 Обратная связь / Feedback

Если вы нашли ошибку или хотите предложить улучшение — откройте Issue или Pull Request.

If you find a bug or have an improvement to suggest, please open an issue or pull request.

## 📸 Примеры / Screenshots

![Демонстрация / Demo](TestSolution/Gif1.gif)

![Пример 1 — Steve / Example 1 — Steve](TestSolution/image.png)

![Пример 2 — Slim + Overlays / Example 2 — Slim + Overlays](TestSolution/image2.png)

Разработано в рамках проекта Runia.

Developed as part of the Runia project.

Отдельная благодарность разработчику OML Launcher за использование этого решения. Буду рад обратной связи: если есть предложения или вы нашли ошибку/баг, пожалуйста, сообщите об этом через Issue или Pull Request.

Special thanks to the developer of OML Launcher for using this solution. Feedback is very welcome—if you have suggestions or find an error/bug, please report it through an Issue or Pull Request.
