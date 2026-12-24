using System.Runtime.CompilerServices;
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
    /// <param name="x">Left coordinate in physical pixels.</param>
    /// <param name="y">Top coordinate in physical pixels.</param>
    /// <param name="w">Width in physical pixels.</param>
    /// <param name="h">Height in physical pixels.</param>
    /// <param name="color">Fill color.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddSolidQuad(float x, float y, float w, float h, RgbaColor color)
    {
        if (w <= 0f || h <= 0f || color.Alpha == 0)
        {
            return;
        }

        EnsureCapacity(4, 6);
        int baseIdx = _vertexCount;
        SdlBindings.SdlColor c = new() { R = color.Red, G = color.Green, B = color.Blue, A = color.Alpha };

        _vertices[baseIdx] = new SdlBindings.SdlVertex { Position = new() { X = x, Y = y }, Color = c };
        _vertices[baseIdx + 1] = new SdlBindings.SdlVertex { Position = new() { X = x + w, Y = y }, Color = c };
        _vertices[baseIdx + 2] = new SdlBindings.SdlVertex { Position = new() { X = x + w, Y = y + h }, Color = c };
        _vertices[baseIdx + 3] = new SdlBindings.SdlVertex { Position = new() { X = x, Y = y + h }, Color = c };

        WriteQuadIndices(baseIdx);
    }

    /// <summary>Queues a textured quad with arbitrary UV orientation.</summary>
    /// <param name="x0">Left coordinate.</param>
    /// <param name="y0">Top coordinate.</param>
    /// <param name="x1">Right coordinate.</param>
    /// <param name="y1">Bottom coordinate.</param>
    /// <param name="u0">Left texture coordinate.</param>
    /// <param name="v0">Top texture coordinate.</param>
    /// <param name="u1">Right texture coordinate.</param>
    /// <param name="v1">Bottom texture coordinate.</param>
    /// <param name="color">Tint color.</param>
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
        EnsureCapacity(4, 6);
        int baseIdx = _vertexCount;
        SdlBindings.SdlColor c = new() { R = color.Red, G = color.Green, B = color.Blue, A = color.Alpha };

        _vertices[baseIdx] = new SdlBindings.SdlVertex { Position = new() { X = x0, Y = y0 }, Color = c, TexCoord = new() { X = u0, Y = v0 } };
        _vertices[baseIdx + 1] = new SdlBindings.SdlVertex { Position = new() { X = x1, Y = y0 }, Color = c, TexCoord = new() { X = u1, Y = v0 } };
        _vertices[baseIdx + 2] = new SdlBindings.SdlVertex { Position = new() { X = x1, Y = y1 }, Color = c, TexCoord = new() { X = u1, Y = v1 } };
        _vertices[baseIdx + 3] = new SdlBindings.SdlVertex { Position = new() { X = x0, Y = y1 }, Color = c, TexCoord = new() { X = u0, Y = v1 } };

        WriteQuadIndices(baseIdx);
    }

    /// <summary>Submits all queued geometry to <paramref name="renderer"/> using <paramref name="texture"/> and resets counts.</summary>
    /// <param name="renderer">Native SDL2 renderer handle.</param>
    /// <param name="texture">Native SDL2 texture handle, or zero for solid untextured geometry.</param>
    public void Flush(nint renderer, nint texture)
    {
        if (_indexCount <= 0)
        {
            return;
        }

        fixed (SdlBindings.SdlVertex* vPtr = _vertices)
        fixed (int* iPtr = _indices)
        {
            SdlBindings.RenderGeometry(renderer, texture, vPtr, _vertexCount, iPtr, _indexCount);
        }

        Reset();
    }

    private void WriteQuadIndices(int baseIdx)
    {
        _indices[_indexCount] = baseIdx;
        _indices[_indexCount + 1] = baseIdx + 1;
        _indices[_indexCount + 2] = baseIdx + 2;
        _indices[_indexCount + 3] = baseIdx;
        _indices[_indexCount + 4] = baseIdx + 2;
        _indices[_indexCount + 5] = baseIdx + 3;

        _vertexCount += 4;
        _indexCount += 6;
    }

    private void EnsureCapacity(int addVertices, int addIndices)
    {
        if (_vertexCount + addVertices > _vertices.Length)
        {
            Array.Resize(ref _vertices, _vertices.Length * 2);
        }

        if (_indexCount + addIndices > _indices.Length)
        {
            Array.Resize(ref _indices, _indices.Length * 2);
        }
    }
}
