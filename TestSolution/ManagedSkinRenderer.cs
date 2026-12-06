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
    private const float DepthTieTolerance = 0.0000001f;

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
        Array.Fill(_depthBuffer, float.NegativeInfinity, 0, pixelCount);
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
            var a = CreateVertex(mesh, mesh.TriangleIndices[i]);
            var b = CreateVertex(mesh, mesh.TriangleIndices[i + 1]);
            var c = CreateVertex(mesh, mesh.TriangleIndices[i + 2]);
            _triangles.Add(new Triangle(
                a,
                b,
                c,
                isOverlay,
                HasTransparentTexel(a, b, c)));
        }
    }

    private bool HasTransparentTexel(Vertex a, Vertex b, Vertex c)
    {
        int minX = Math.Clamp((int)Math.Floor(Math.Min(a.U, Math.Min(b.U, c.U)) * _textureWidth), 0, _textureWidth - 1);
        int maxX = Math.Clamp((int)Math.Ceiling(Math.Max(a.U, Math.Max(b.U, c.U)) * _textureWidth) - 1, 0, _textureWidth - 1);
        int minY = Math.Clamp((int)Math.Floor(Math.Min(a.V, Math.Min(b.V, c.V)) * _textureHeight), 0, _textureHeight - 1);
        int maxY = Math.Clamp((int)Math.Ceiling(Math.Max(a.V, Math.Max(b.V, c.V)) * _textureHeight) - 1, 0, _textureHeight - 1);

        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            if (_texture![(y * _textureWidth + x) * 4 + 3] < 255)
                return true;
        }

        return false;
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
        if (!triangle.HasTransparency && area >= 0) return;

        int minX = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
        int maxX = Math.Min(width - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))) - 1);
        int minY = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y))));
        int maxY = Math.Min(height - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))) - 1);
        if (minX > maxX || minY > maxY) return;

        double inverseArea = 1 / area;
        double weightAStepX = (b.Y - c.Y) * inverseArea;
        double weightAStepY = (c.X - b.X) * inverseArea;
        double weightBStepX = (c.Y - a.Y) * inverseArea;
        double weightBStepY = (a.X - c.X) * inverseArea;
        double weightCStepX = (a.Y - b.Y) * inverseArea;
        double weightCStepY = (b.X - a.X) * inverseArea;

        double startX = minX + 0.5;
        double startY = minY + 0.5;
        double weightAStart = Edge(b.X, b.Y, c.X, c.Y, startX, startY) * inverseArea;
        double weightBStart = Edge(c.X, c.Y, a.X, a.Y, startX, startY) * inverseArea;
        double weightCStart = 1 - weightAStart - weightBStart;

        double inverseDepthA = a.InverseDepth;
        double inverseDepthB = b.InverseDepth;
        double inverseDepthC = c.InverseDepth;
        double uOverDepthA = a.UOverDepth;
        double uOverDepthB = b.UOverDepth;
        double uOverDepthC = c.UOverDepth;
        double vOverDepthA = a.VOverDepth;
        double vOverDepthB = b.VOverDepth;
        double vOverDepthC = c.VOverDepth;

        double inverseDepthStepX = weightAStepX * inverseDepthA + weightBStepX * inverseDepthB + weightCStepX * inverseDepthC;
        double inverseDepthStepY = weightAStepY * inverseDepthA + weightBStepY * inverseDepthB + weightCStepY * inverseDepthC;
        double uOverDepthStepX = weightAStepX * uOverDepthA + weightBStepX * uOverDepthB + weightCStepX * uOverDepthC;
        double uOverDepthStepY = weightAStepY * uOverDepthA + weightBStepY * uOverDepthB + weightCStepY * uOverDepthC;
        double vOverDepthStepX = weightAStepX * vOverDepthA + weightBStepX * vOverDepthB + weightCStepX * vOverDepthC;
        double vOverDepthStepY = weightAStepY * vOverDepthA + weightBStepY * vOverDepthB + weightCStepY * vOverDepthC;

        double inverseDepthRow = weightAStart * inverseDepthA + weightBStart * inverseDepthB + weightCStart * inverseDepthC;
        double uOverDepthRow = weightAStart * uOverDepthA + weightBStart * uOverDepthB + weightCStart * uOverDepthC;
        double vOverDepthRow = weightAStart * vOverDepthA + weightBStart * vOverDepthB + weightCStart * vOverDepthC;
        double edgeAStepX = b.Y - c.Y;
        double edgeBStepX = c.Y - a.Y;
        double edgeCStepX = a.Y - b.Y;
        double edgeAStepY = c.X - b.X;
        double edgeBStepY = a.X - c.X;
        double edgeCStepY = b.X - a.X;
        double edgeARow = Edge(b.X, b.Y, c.X, c.Y, startX, startY);
        double edgeBRow = Edge(c.X, c.Y, a.X, a.Y, startX, startY);
        double edgeCRow = Edge(a.X, a.Y, b.X, b.Y, startX, startY);
        double edgeSign = area > 0 ? 1 : -1;

        for (int y = minY; y <= maxY; y++)
        {
            double edgeA = edgeARow;
            double edgeB = edgeBRow;
            double edgeC = edgeCRow;
            double inverseDepth = inverseDepthRow;
            double uOverDepth = uOverDepthRow;
            double vOverDepth = vOverDepthRow;
            for (int x = minX; x <= maxX; x++)
            {
                if (edgeA * edgeSign >= -1e-9 && edgeB * edgeSign >= -1e-9 && edgeC * edgeSign >= -1e-9 && inverseDepth > 0)
                {
                    float testDepth = (float)inverseDepth;
                    int index = y * width + x;
                    float storedDepth = _depthBuffer[index];
                    byte layer = triangle.IsOverlay ? (byte)1 : (byte)0;
                    if (testDepth > storedDepth + DepthTieTolerance ||
                        (Math.Abs(testDepth - storedDepth) <= DepthTieTolerance && layer >= _layerBuffer[index]))
                    {
                        double reciprocalDepth = 1 / inverseDepth;
                        int textureX = Math.Clamp((int)(uOverDepth * reciprocalDepth * _textureWidth), 0, _textureWidth - 1);
                        int textureY = Math.Clamp((int)(vOverDepth * reciprocalDepth * _textureHeight), 0, _textureHeight - 1);
                        int textureIndex = (textureY * _textureWidth + textureX) * 4;
                        byte alpha = _texture![textureIndex + 3];
                        if (alpha != 0)
                        {
                            BlendPixel(pixels, index * 4, _texture, textureIndex, alpha);
                            _depthBuffer[index] = testDepth;
                            _layerBuffer[index] = layer;
                        }
                    }
                }

                edgeA += edgeAStepX;
                edgeB += edgeBStepX;
                edgeC += edgeCStepX;
                inverseDepth += inverseDepthStepX;
                uOverDepth += uOverDepthStepX;
                vOverDepth += vOverDepthStepX;
            }

            edgeARow += edgeAStepY;
            edgeBRow += edgeBStepY;
            edgeCRow += edgeCStepY;
            inverseDepthRow += inverseDepthStepY;
            uOverDepthRow += uOverDepthStepY;
            vOverDepthRow += vOverDepthStepY;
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
    private readonly record struct Triangle(Vertex A, Vertex B, Vertex C, bool IsOverlay, bool HasTransparency);
}
