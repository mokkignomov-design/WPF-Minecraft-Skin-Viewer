using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace WpfMinecraftSkinViewer.Rendering;

internal sealed class ManagedSkinRenderer
{
    private const double CameraDistance = 50;
    private const double FieldOfViewDegrees = 45;
    private const double NearPlaneDistance = 25;
    private const double FarPlaneDistance = 100;
    private const float OverlayDepthBias = 0.02f;
    private const float DepthTieTolerance = 0.0001f;

    private readonly List<Triangle> _triangles = new();
    private byte[]? _texture;
    private int _textureWidth;
    private int _textureHeight;
    private float[] _depthBuffer = Array.Empty<float>();
    private byte[] _layerBuffer = Array.Empty<byte>();

    public bool HasScene => _texture is not null && _triangles.Count > 0;

    public void SetScene(BitmapSource skin, MeshGeometry3D baseMesh, MeshGeometry3D overlayMesh)
    {
        var converted = new FormatConvertedBitmap(skin, PixelFormats.Bgra32, null, 0);
        _textureWidth = converted.PixelWidth;
        _textureHeight = converted.PixelHeight;
        _texture = new byte[_textureWidth * _textureHeight * 4];
        converted.CopyPixels(_texture, _textureWidth * 4, 0);

        _triangles.Clear();
        AddMesh(baseMesh, false);
        AddMesh(overlayMesh, true);
    }

    public void Clear()
    {
        _texture = null;
        _textureWidth = 0;
        _textureHeight = 0;
        _triangles.Clear();
    }

    public void Render(byte[] pixels, int width, int height, double angleX, double angleY)
    {
        int pixelCount = checked(width * height);
        if (pixels.Length < pixelCount * 4)
            throw new ArgumentException("The pixel buffer is smaller than the render target.", nameof(pixels));

        Array.Clear(pixels, 0, pixelCount * 4);
        if (!HasScene || width <= 0 || height <= 0) return;

        EnsureBuffers(pixelCount);
        Array.Fill(_depthBuffer, float.PositiveInfinity, 0, pixelCount);
        Array.Clear(_layerBuffer, 0, pixelCount);

        double radiansX = angleX * Math.PI / 180;
        double radiansY = angleY * Math.PI / 180;
        double cosX = Math.Cos(radiansX);
        double sinX = Math.Sin(radiansX);
        double cosY = Math.Cos(radiansY);
        double sinY = Math.Sin(radiansY);
        double focalLength = height * 0.5 / Math.Tan(FieldOfViewDegrees * Math.PI / 360);

        foreach (var triangle in _triangles)
        {
            if (!TryProject(triangle.A, cosX, sinX, cosY, sinY, focalLength, width, height, out var a) ||
                !TryProject(triangle.B, cosX, sinX, cosY, sinY, focalLength, width, height, out var b) ||
                !TryProject(triangle.C, cosX, sinX, cosY, sinY, focalLength, width, height, out var c))
                continue;

            Rasterize(triangle, a, b, c, pixels, width, height);
        }
    }

    private void AddMesh(MeshGeometry3D mesh, bool isOverlay)
    {
        for (int i = 0; i < mesh.TriangleIndices.Count; i += 3)
        {
            _triangles.Add(new Triangle(
                CreateVertex(mesh, mesh.TriangleIndices[i]),
                CreateVertex(mesh, mesh.TriangleIndices[i + 1]),
                CreateVertex(mesh, mesh.TriangleIndices[i + 2]),
                isOverlay));
        }
    }

    private static Vertex CreateVertex(MeshGeometry3D mesh, int index)
    {
        Point3D position = mesh.Positions[index];
        Point uv = mesh.TextureCoordinates[index];
        return new Vertex(position.X, position.Y, position.Z, uv.X, uv.Y);
    }

    private void EnsureBuffers(int pixelCount)
    {
        if (_depthBuffer.Length >= pixelCount) return;
        _depthBuffer = new float[pixelCount];
        _layerBuffer = new byte[pixelCount];
    }

    private static bool TryProject(
        Vertex vertex,
        double cosX,
        double sinX,
        double cosY,
        double sinY,
        double focalLength,
        int width,
        int height,
        out ScreenVertex projected)
    {
        double x = vertex.X * cosY + vertex.Z * sinY;
        double zAfterY = -vertex.X * sinY + vertex.Z * cosY;
        double y = vertex.Y * cosX - zAfterY * sinX;
        double z = vertex.Y * sinX + zAfterY * cosX;
        double cameraDepth = CameraDistance - z;

        if (cameraDepth <= NearPlaneDistance || cameraDepth >= FarPlaneDistance)
        {
            projected = default;
            return false;
        }

        double inverseDepth = 1 / cameraDepth;
        projected = new ScreenVertex(
            width * 0.5 + x * focalLength * inverseDepth,
            height * 0.5 - y * focalLength * inverseDepth,
            inverseDepth,
            vertex.U * inverseDepth,
            vertex.V * inverseDepth);
        return true;
    }

    private void Rasterize(
        Triangle triangle,
        ScreenVertex a,
        ScreenVertex b,
        ScreenVertex c,
        byte[] pixels,
        int width,
        int height)
    {
        double area = Edge(a.X, a.Y, b.X, b.Y, c.X, c.Y);
        if (Math.Abs(area) < 1e-8) return;

        int minX = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
        int maxX = Math.Min(width - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))) - 1);
        int minY = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
        int maxY = Math.Min(height - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))) - 1);
        if (minX > maxX || minY > maxY) return;

        for (int y = minY; y <= maxY; y++)
        {
            double sampleY = y + 0.5;
            for (int x = minX; x <= maxX; x++)
            {
                double sampleX = x + 0.5;
                double weightA = Edge(b.X, b.Y, c.X, c.Y, sampleX, sampleY) / area;
                double weightB = Edge(c.X, c.Y, a.X, a.Y, sampleX, sampleY) / area;
                double weightC = 1 - weightA - weightB;
                if (weightA < -1e-9 || weightB < -1e-9 || weightC < -1e-9) continue;

                double inverseDepth = weightA * a.InverseDepth + weightB * b.InverseDepth + weightC * c.InverseDepth;
                if (inverseDepth <= 0) continue;

                float depth = (float)(1 / inverseDepth);
                float testDepth = triangle.IsOverlay ? depth - OverlayDepthBias : depth;
                int index = y * width + x;
                float storedDepth = _depthBuffer[index];
                byte layer = triangle.IsOverlay ? (byte)1 : (byte)0;
                if (testDepth > storedDepth + DepthTieTolerance ||
                    (Math.Abs(testDepth - storedDepth) <= DepthTieTolerance && layer < _layerBuffer[index]))
                    continue;

                double u = (weightA * a.UOverDepth + weightB * b.UOverDepth + weightC * c.UOverDepth) / inverseDepth;
                double v = (weightA * a.VOverDepth + weightB * b.VOverDepth + weightC * c.VOverDepth) / inverseDepth;
                int textureX = Math.Clamp((int)(u * _textureWidth), 0, _textureWidth - 1);
                int textureY = Math.Clamp((int)(v * _textureHeight), 0, _textureHeight - 1);
                int textureIndex = (textureY * _textureWidth + textureX) * 4;
                byte alpha = _texture![textureIndex + 3];
                if (alpha == 0) continue;

                int pixelIndex = index * 4;
                BlendPixel(pixels, pixelIndex, _texture, textureIndex, alpha);
                _depthBuffer[index] = testDepth;
                _layerBuffer[index] = layer;
            }
        }
    }

    private static void BlendPixel(byte[] target, int targetIndex, byte[] source, int sourceIndex, byte alpha)
    {
        if (alpha == 255)
        {
            target[targetIndex] = source[sourceIndex];
            target[targetIndex + 1] = source[sourceIndex + 1];
            target[targetIndex + 2] = source[sourceIndex + 2];
            target[targetIndex + 3] = 255;
            return;
        }

        double sourceAlpha = alpha / 255.0;
        double destinationAlpha = target[targetIndex + 3] / 255.0;
        double resultAlpha = sourceAlpha + destinationAlpha * (1 - sourceAlpha);
        if (resultAlpha <= 0) return;

        double destinationWeight = destinationAlpha * (1 - sourceAlpha);
        target[targetIndex] = ToByte((source[sourceIndex] * sourceAlpha + target[targetIndex] * destinationWeight) / resultAlpha);
        target[targetIndex + 1] = ToByte((source[sourceIndex + 1] * sourceAlpha + target[targetIndex + 1] * destinationWeight) / resultAlpha);
        target[targetIndex + 2] = ToByte((source[sourceIndex + 2] * sourceAlpha + target[targetIndex + 2] * destinationWeight) / resultAlpha);
        target[targetIndex + 3] = ToByte(resultAlpha * 255);
    }

    private static byte ToByte(double value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);

    private static double Edge(double ax, double ay, double bx, double by, double px, double py) =>
        (bx - ax) * (py - ay) - (by - ay) * (px - ax);

    private readonly record struct Vertex(double X, double Y, double Z, double U, double V);
    private readonly record struct ScreenVertex(double X, double Y, double InverseDepth, double UOverDepth, double VOverDepth);
    private readonly record struct Triangle(Vertex A, Vertex B, Vertex C, bool IsOverlay);
}
