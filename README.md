# 🧊 WPF Minecraft Skin Viewer

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Platform: .NET](https://img.shields.io/badge/Platform-.NET%209%2B-blue.svg)]()

Лёгкий WPF-компонент для отображения скинов Minecraft в 3D. Подходит для лаунчеров, личных кабинетов и редакторов скинов.

A lightweight WPF component for displaying Minecraft skins in 3D. Suitable for launchers, user profiles, and skin editors.

Проект намеренно не использует Unity, HelixToolkit или другие тяжёлые зависимости: рендеринг выполняется встроенным WPF `Viewport3D`.

The project intentionally avoids Unity, HelixToolkit, and other heavy dependencies: rendering uses the built-in WPF `Viewport3D`.

---

## ✨ Ключевые особенности / Key Features

* **Нативный WPF 3D**: Контрол встроен в дерево WPF-элементов и не требует сторонних библиотек.

  **Native WPF 3D**: The control integrates with the WPF visual tree and requires no third-party libraries.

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

Пример биндинга переключателя автовращения: `AutoRotate="{Binding IsAutoRotateEnabled}"`. Для тестового окна автовращение явно включено.

To bind the automatic-rotation toggle, use `AutoRotate="{Binding IsAutoRotateEnabled}"`. Automatic rotation is explicitly enabled in the demo window.

---

## 🛠 Техническое устройство / Implementation Notes

**Геометрия**: Части модели собираются вручную через `MeshGeometry3D` с UV-координатами стандартной развёртки Minecraft.

**Geometry**: Model parts are built manually with `MeshGeometry3D` and UV coordinates for the standard Minecraft skin layout.

**Материалы**: Текстура проходит через `VisualBrush` и `Image` с `NearestNeighbor`. Оверлейная геометрия физически вынесена относительно базовой, чтобы снизить риск Z-fighting.

**Materials**: The texture uses a `VisualBrush` backed by an `Image` with `NearestNeighbor` scaling. Overlay geometry is physically offset from the base to reduce Z-fighting.

**Камера**: Диапазон near/far clipping plane сужен под размеры модели, чтобы повысить точность depth buffer. Если менять габариты модели, пересмотрите константы `CameraNearPlaneDistance` и `CameraFarPlaneDistance` в начале класса.

**Camera**: The near/far clipping range is tightened to the model bounds to improve depth-buffer precision. If you change the model dimensions, review the `CameraNearPlaneDistance` and `CameraFarPlaneDistance` constants near the top of the class.

---

## ⚠️ Ограничения / Limitations

**UI-поток**: WPF обновляет 3D-сцену на UI-потоке. Автовращение синхронизировано с событиями рендеринга WPF и приостанавливается, когда контрол выгружен; блокировка UI всё равно остановит отображение кадров.

**UI thread**: WPF updates the 3D scene on the UI thread. Automatic rotation follows WPF rendering events and pauses while the control is unloaded; a blocked UI thread will still prevent frames from being displayed.

**Z-fighting**: `Viewport3D` не предоставляет публичного polygon offset/depth bias. Геометрический вынос оверлеев и суженный диапазон камеры уменьшают артефакты; строго совпадающие поверхности и пересечения частей всё ещё могут мерцать.

**Z-fighting**: `Viewport3D` exposes no public polygon offset/depth bias. Overlay geometry offsets and a tighter camera range reduce artifacts; exactly coplanar surfaces and intersecting parts may still flicker.

**Slim-маркер**: Определение модели основано на прозрачности стандартного пикселя-маркера. Если этот пиксель перекрашен, Slim-скин может определиться как Classic.

**Slim marker**: Model detection relies on the transparency of the standard marker pixel. If that pixel is painted over, a Slim skin may be detected as Classic.

**Формат скина**: Формат `64×32` и изображения с другим соотношением сторон не поддерживаются.

**Skin format**: The `64×32` format and images with other aspect ratios are not supported.

**VisualBrush**: При сильном масштабировании или на отдельных графических конфигурациях WPF-кисть может давать артефакты.

**VisualBrush**: WPF brush artifacts may occur at extreme scaling or on specific graphics configurations.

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