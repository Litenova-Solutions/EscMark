using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using EscMark.Linux.Abstractions.Rendering;
using EscMark.Linux.Interop;
using EscMark.Markdown.Abstractions.Styling;

namespace EscMark.Linux.Graphics;

/// <summary>
/// Pre-allocated GPU vertex and index buffer that batches solid or textured quads for submission via <c>SDL_RenderGeometry</c>.
/// </summary>
internal sealed unsafe class VertexBuffer
{
    private SdlBindings.SdlVertex[] _vertices;
    private int[] _indices;
    private int _vertexCount;
    private int _indexCount;

    /// <summary>Creates a vertex buffer with the requested initial quad capacity.</summary>
    /// <param name="initialQuadCapacity">Initial number of quads to pre-allocate.</param>
    public VertexBuffer(int initialQuadCapacity)
    {
        if (initialQuadCapacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialQuadCapacity));
        }

        _vertices = new SdlBindings.SdlVertex[initialQuadCapacity * 4];
        _indices = new int[initialQuadCapacity * 6];
    }

    /// <summary>Gets the number of queued indices ready for submission.</summary>
    public int IndexCount => _indexCount;

    /// <summary>Clears pending geometry without freeing backing arrays.</summary>
    public void Reset()
    {
        _vertexCount = 0;
        _indexCount = 0;
    }

    /// <summary>Queues a solid RGBA rectangle.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddSolidQuad(float x, float y, float w, float h, RgbaColor color)
    {
        if (w <= 0f || h <= 0f || color.Alpha == 0)
        {
            return;
        }

        if (_vertexCount + 4 > _vertices.Length || _indexCount + 6 > _indices.Length)
        {
            Grow();
        }

        int baseIdx = _vertexCount;
        SdlBindings.SdlColor c = new() { R = color.Red, G = color.Green, B = color.Blue, A = color.Alpha };
        ref SdlBindings.SdlVertex v = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_vertices), baseIdx);
        float x1 = x + w;
        float y1 = y + h;

        v = new SdlBindings.SdlVertex { Position = new() { X = x, Y = y }, Color = c };
        Unsafe.Add(ref v, 1) = new SdlBindings.SdlVertex { Position = new() { X = x1, Y = y }, Color = c };
        Unsafe.Add(ref v, 2) = new SdlBindings.SdlVertex { Position = new() { X = x1, Y = y1 }, Color = c };
        Unsafe.Add(ref v, 3) = new SdlBindings.SdlVertex { Position = new() { X = x, Y = y1 }, Color = c };

        WriteQuadIndices(baseIdx);
    }

    /// <summary>Queues a textured quad with arbitrary UV orientation.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddTexturedQuad(
        float x0,
        float y0,
        float x1,
        float y1,
        float u0,
        float v0,
        float u1,
        float v1,
        RgbaColor color)
    {
        if (_vertexCount + 4 > _vertices.Length || _indexCount + 6 > _indices.Length)
        {
            Grow();
        }

        int baseIdx = _vertexCount;
        SdlBindings.SdlColor c = new() { R = color.Red, G = color.Green, B = color.Blue, A = color.Alpha };
        ref SdlBindings.SdlVertex v = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_vertices), baseIdx);

        v = new SdlBindings.SdlVertex { Position = new() { X = x0, Y = y0 }, Color = c, TexCoord = new() { X = u0, Y = v0 } };
        Unsafe.Add(ref v, 1) = new SdlBindings.SdlVertex { Position = new() { X = x1, Y = y0 }, Color = c, TexCoord = new() { X = u1, Y = v0 } };
        Unsafe.Add(ref v, 2) = new SdlBindings.SdlVertex { Position = new() { X = x1, Y = y1 }, Color = c, TexCoord = new() { X = u1, Y = v1 } };
        Unsafe.Add(ref v, 3) = new SdlBindings.SdlVertex { Position = new() { X = x0, Y = y1 }, Color = c, TexCoord = new() { X = u0, Y = v1 } };

        WriteQuadIndices(baseIdx);
    }

    /// <summary>Submits all queued geometry to <paramref name="target"/> using <paramref name="texture"/> and resets counts.</summary>
    public void Flush(IRenderTarget target, nint texture, int textureWidth = 0, int textureHeight = 0)
    {
        if (_indexCount <= 0)
        {
            return;
        }

        ReadOnlySpan<SdlBindings.SdlVertex> verts = _vertices.AsSpan(0, _vertexCount);
        ReadOnlySpan<int> indices = _indices.AsSpan(0, _indexCount);
        if (texture == 0)
        {
            target.DrawSolidGeometry(verts, indices);
        }
        else
        {
            target.DrawTexturedGeometry(texture, textureWidth, textureHeight, verts, indices);
        }

        Reset();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WriteQuadIndices(int baseIdx)
    {
        ref int idx = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_indices), _indexCount);
        idx = baseIdx;
        Unsafe.Add(ref idx, 1) = baseIdx + 1;
        Unsafe.Add(ref idx, 2) = baseIdx + 2;
        Unsafe.Add(ref idx, 3) = baseIdx;
        Unsafe.Add(ref idx, 4) = baseIdx + 2;
        Unsafe.Add(ref idx, 5) = baseIdx + 3;

        _vertexCount += 4;
        _indexCount += 6;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        if (_vertexCount + 4 > _vertices.Length)
        {
            Array.Resize(ref _vertices, _vertices.Length * 2);
        }

        if (_indexCount + 6 > _indices.Length)
        {
            Array.Resize(ref _indices, _indices.Length * 2);
        }
    }
}
