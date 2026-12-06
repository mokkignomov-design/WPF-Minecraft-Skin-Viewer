using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using WpfMinecraftSkinViewer.Rendering;

namespace WpfMinecraftSkinViewer.Controls;

public class SkinView : Control
{
    private readonly Image _display;
    private readonly ManagedSkinRenderer _renderer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _lastFrameTime;
    private TimeSpan _lastInteractionTime;
    private bool _renderingSubscribed;
    private WriteableBitmap? _frame;
    private byte[] _pixelBuffer = Array.Empty<byte>();
    private double _currentAngleX;
    private double _currentAngleY;

    private const double DefaultRotationSpeed = 25;
    private const double DefaultMaximumVerticalAngle = 70;
    private const double DefaultMouseSensitivity = 1;

    public static readonly DependencyProperty AutoRotateProperty = DependencyProperty.Register(
        nameof(AutoRotate), typeof(bool), typeof(SkinView),
        new PropertyMetadata(true, (d, e) => ((SkinView)d).UpdateRenderingSubscription()));

    public bool AutoRotate { get => (bool)GetValue(AutoRotateProperty); set => SetValue(AutoRotateProperty, value); }

    public static readonly DependencyProperty RotationSpeedProperty = DependencyProperty.Register(
        nameof(RotationSpeed), typeof(double), typeof(SkinView),
        new PropertyMetadata(DefaultRotationSpeed, (d, e) => ((SkinView)d).UpdateRenderingSubscription()), IsValidRotationSpeed);

    public double RotationSpeed { get => (double)GetValue(RotationSpeedProperty); set => SetValue(RotationSpeedProperty, value); }

    public static readonly DependencyProperty AutoRotateDelayProperty = DependencyProperty.Register(
        nameof(AutoRotateDelay), typeof(TimeSpan), typeof(SkinView), new PropertyMetadata(TimeSpan.FromSeconds(4)), IsValidAutoRotateDelay);

    public TimeSpan AutoRotateDelay { get => (TimeSpan)GetValue(AutoRotateDelayProperty); set => SetValue(AutoRotateDelayProperty, value); }

    public static readonly DependencyProperty MaximumVerticalAngleProperty = DependencyProperty.Register(
        nameof(MaximumVerticalAngle), typeof(double), typeof(SkinView),
        new PropertyMetadata(DefaultMaximumVerticalAngle), IsValidMaximumVerticalAngle);

    public double MaximumVerticalAngle { get => (double)GetValue(MaximumVerticalAngleProperty); set => SetValue(MaximumVerticalAngleProperty, value); }

    public static readonly DependencyProperty MouseSensitivityProperty = DependencyProperty.Register(
        nameof(MouseSensitivity), typeof(double), typeof(SkinView),
        new PropertyMetadata(DefaultMouseSensitivity), IsValidMouseSensitivity);

    public double MouseSensitivity { get => (double)GetValue(MouseSensitivityProperty); set => SetValue(MouseSensitivityProperty, value); }

    public static readonly DependencyProperty SkinSourceProperty = DependencyProperty.Register(
        nameof(SkinSource), typeof(BitmapSource), typeof(SkinView),
        new PropertyMetadata(null, (d, e) => ((SkinView)d).UpdateModel()), IsSupportedSkinSize);

    public BitmapSource? SkinSource { get => (BitmapSource?)GetValue(SkinSourceProperty); set => SetValue(SkinSourceProperty, value); }

    public SkinView()
    {
        _display = new Image { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(_display, BitmapScalingMode.NearestNeighbor);
        AddVisualChild(_display);

        Loaded += (s, e) =>
        {
            _lastFrameTime = _clock.Elapsed;
            _lastInteractionTime = _lastFrameTime;
            UpdateRenderingSubscription();
        };
        Unloaded += (s, e) => StopRenderingSubscription();

        Point lastPos = new Point();
        MouseDown += (s, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                lastPos = e.GetPosition(this);
                CaptureMouse();
                _lastInteractionTime = _clock.Elapsed;
            }
        };
        MouseMove += (s, e) => {
            if (IsMouseCaptured)
            {
                var pos = e.GetPosition(this);
                _currentAngleY = NormalizeDegrees(_currentAngleY + (pos.X - lastPos.X) * MouseSensitivity);
                _currentAngleX = Math.Clamp(_currentAngleX + (pos.Y - lastPos.Y) * MouseSensitivity, -MaximumVerticalAngle, MaximumVerticalAngle);

                RenderCurrentFrame();
                lastPos = pos;
                _lastInteractionTime = _clock.Elapsed;
            }
        };
        MouseUp += (s, e) =>
        {
            ReleaseMouseCapture();
            _lastInteractionTime = _clock.Elapsed;
        };
    }

    private void UpdateRenderingSubscription()
    {
        if (AutoRotate && RotationSpeed > 0 && IsLoaded)
        {
            if (_renderingSubscribed) return;
            _lastFrameTime = _clock.Elapsed;
            CompositionTarget.Rendering += OnRendering;
            _renderingSubscribed = true;
            return;
        }

        StopRenderingSubscription();
    }

    private void StopRenderingSubscription()
    {
        if (!_renderingSubscribed) return;
        CompositionTarget.Rendering -= OnRendering;
        _renderingSubscribed = false;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed;
        var elapsed = now - _lastFrameTime;
        _lastFrameTime = now;

        if (IsMouseCaptured || now - _lastInteractionTime < AutoRotateDelay || elapsed <= TimeSpan.Zero)
            return;

        _currentAngleY = NormalizeDegrees(_currentAngleY + RotationSpeed * elapsed.TotalSeconds);
        RenderCurrentFrame();
    }

    private static double NormalizeDegrees(double angle)
    {
        angle %= 360;
        return angle < 0 ? angle + 360 : angle;
    }

    private static bool IsValidRotationSpeed(object value) =>
        value is double speed && double.IsFinite(speed) && speed >= 0;

    private static bool IsValidAutoRotateDelay(object value) =>
        value is TimeSpan delay && delay >= TimeSpan.Zero;

    private static bool IsValidMaximumVerticalAngle(object value) =>
        value is double angle && double.IsFinite(angle) && angle >= 0 && angle <= 90;

    private static bool IsValidMouseSensitivity(object value) =>
        value is double sensitivity && double.IsFinite(sensitivity) && sensitivity >= 0;

    private void UpdateModel()
    {
        if (SkinSource == null)
        {
            _renderer.Clear();
            RenderCurrentFrame();
            return;
        }

        var baseMesh = new MeshGeometry3D();
        var overlayMesh = new MeshGeometry3D();

        bool isSlim = IsSlimSkin(SkinSource);

        void AddPart(double x, double y, double z, double w, double h, double d, int u, int v, double inf, bool isOverlay, bool isArm = false, bool isLeft = false)
        {
            double actualW = (isArm && isSlim) ? 3 : w;
            double renderX = x + (isArm && isSlim ? (isLeft ? 0.5 : -0.5) : 0);
            AddBoxToMesh(isOverlay ? overlayMesh : baseMesh, renderX, y, z, actualW, h, d, u, v, inf, isOverlay ? 0.08 : 0);
        }

        // Голова
        AddPart(0, 10, 0, 8, 8, 8, 8, 8, 1.0, false);
        AddPart(0, 10, 0, 8, 8, 8, 40, 8, 1.12, true);
        // Тело
        AddPart(0, 0, 0, 8, 12, 4, 20, 20, 1.0, false);
        AddPart(0, 0, 0, 8, 12, 4, 20, 36, 1.06, true);

        if (SkinSource.PixelHeight >= 64)
        {
            // Руки
            AddPart(-6, 0, 0, 4, 12, 4, 44, 20, 1.0, false, true, true);
            AddPart(-6, 0, 0, 4, 12, 4, 44, 36, 1.08, true, true, true);
            AddPart(6, 0, 0, 4, 12, 4, 36, 52, 1.0, false, true, false);
            AddPart(6, 0, 0, 4, 12, 4, 52, 52, 1.08, true, true, false);
            // Ноги
            AddPart(-2, -12, 0, 4, 12, 4, 4, 20, 1.0, false);
            AddPart(-2, -12, 0, 4, 12, 4, 4, 36, 1.08, true);
            AddPart(2, -12, 0, 4, 12, 4, 20, 52, 1.0, false);
            AddPart(2, -12, 0, 4, 12, 4, 4, 52, 1.08, true);
        }

        _renderer.SetScene(SkinSource, baseMesh, overlayMesh);
        RenderCurrentFrame();
    }

    private static bool IsSlimSkin(BitmapSource skin)
    {
        if (skin.PixelWidth < 64 || skin.PixelWidth != skin.PixelHeight || skin.PixelWidth % 64 != 0) return false;

        const int markerX = 54;
        const int markerY = 20;
        var scaleX = skin.PixelWidth / 64.0;
        var scaleY = skin.PixelHeight / 64.0;
        var x = (int)Math.Floor((markerX + 0.5) * scaleX);
        var y = (int)Math.Floor((markerY + 0.5) * scaleY);
        var pixel = new CroppedBitmap(skin, new Int32Rect(x, y, 1, 1));
        var bgraPixel = new FormatConvertedBitmap(pixel, PixelFormats.Bgra32, null, 0);
        byte[] color = new byte[4];
        bgraPixel.CopyPixels(color, 4, 0);
        return color[3] < 128;
    }

    private static bool IsSupportedSkinSize(object value) =>
        value is null || value is BitmapSource skin && skin.PixelWidth >= 64 &&
        skin.PixelWidth == skin.PixelHeight && skin.PixelWidth % 64 == 0;

    private void AddBoxToMesh(MeshGeometry3D mesh, double x, double y, double z, double w, double h, double d, int u, int v, double inf, double surfaceOffset)
    {
        double hw = w / 2 * inf + surfaceOffset;
        double hh = h / 2 * inf + surfaceOffset;
        double hd = d / 2 * inf + surfaceOffset;
        Point3D[] p = {
            new (x-hw, y+hh, z+hd), new (x+hw, y+hh, z+hd), new (x+hw, y-hh, z+hd), new (x-hw, y-hh, z+hd),
            new (x+hw, y+hh, z-hd), new (x-hw, y+hh, z-hd), new (x-hw, y-hh, z-hd), new (x+hw, y-hh, z-hd)
        };

        double tw = SkinSource!.PixelWidth, th = SkinSource!.PixelHeight;
        double scaleX = tw / 64.0, scaleY = th / 64.0;
        const double edgeInset = 0.5;

        void AddFace(Point3D p1, Point3D p2, Point3D p3, Point3D p4, double uS, double vS, double uW, double vH, bool flipUV = false)
        {
            int b = mesh.Positions.Count;
            mesh.Positions.Add(p1); mesh.Positions.Add(p2); mesh.Positions.Add(p3); mesh.Positions.Add(p4);
            double u1 = (uS * scaleX + edgeInset) / tw, v1 = (vS * scaleY + edgeInset) / th;
            double u2 = ((uS + uW) * scaleX - edgeInset) / tw, v2 = ((vS + vH) * scaleY - edgeInset) / th;
            if (flipUV)
            {
                mesh.TextureCoordinates.Add(new Point(u1, v2)); mesh.TextureCoordinates.Add(new Point(u1, v1));
                mesh.TextureCoordinates.Add(new Point(u2, v1)); mesh.TextureCoordinates.Add(new Point(u2, v2));
            }
            else
            {
                mesh.TextureCoordinates.Add(new Point(u1, v1)); mesh.TextureCoordinates.Add(new Point(u2, v1));
                mesh.TextureCoordinates.Add(new Point(u2, v2)); mesh.TextureCoordinates.Add(new Point(u1, v2));
            }
            mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 2); mesh.TriangleIndices.Add(b + 1);
            mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 3); mesh.TriangleIndices.Add(b + 2);
        }

        AddFace(p[0], p[1], p[2], p[3], u, v, w, h);             // Front
        AddFace(p[1], p[4], p[7], p[2], u + w, v, d, h);         // Right
        AddFace(p[4], p[5], p[6], p[7], u + w + d, v, w, h);     // Back
        AddFace(p[5], p[0], p[3], p[6], u - d, v, d, h);         // Left
        AddFace(p[5], p[4], p[1], p[0], u, v - d, w, d);         // Top
        AddFace(p[2], p[7], p[6], p[3], u + w, v - d, w, d, true); // Bottom
    }

    private void RenderCurrentFrame()
    {
        if (_frame == null) return;

        _renderer.Render(_pixelBuffer, _frame.PixelWidth, _frame.PixelHeight, _currentAngleX, _currentAngleY);
        _frame.WritePixels(new Int32Rect(0, 0, _frame.PixelWidth, _frame.PixelHeight), _pixelBuffer, _frame.PixelWidth * 4, 0);
    }

    protected override Visual GetVisualChild(int index) => _display;
    protected override int VisualChildrenCount => 1;
    protected override Size ArrangeOverride(Size sz)
    {
        _display.Arrange(new Rect(sz));

        var dpi = VisualTreeHelper.GetDpi(this);
        int pixelWidth = Math.Max(1, (int)Math.Ceiling(sz.Width * dpi.DpiScaleX));
        int pixelHeight = Math.Max(1, (int)Math.Ceiling(sz.Height * dpi.DpiScaleY));
        if (_frame == null || _frame.PixelWidth != pixelWidth || _frame.PixelHeight != pixelHeight)
        {
            _frame = new WriteableBitmap(pixelWidth, pixelHeight, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Bgra32, null);
            _pixelBuffer = new byte[checked(pixelWidth * pixelHeight * 4)];
            _display.Source = _frame;
        }

        RenderCurrentFrame();
        return sz;
    }
}