using System.Runtime.InteropServices;
using System.Text;

namespace EscMark.Wayland.Interop;

/// <summary>
/// Marshals null-terminated UTF-8 strings for Wayland protocol requests and native interop calls.
/// </summary>
internal static unsafe class Utf8Marshaler
{
    public static void MarshalStringRequest(nint proxy, uint opcode, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value + "\0");
        fixed (byte* ptr = bytes)
        {
            Span<WaylandBindings.WlArgument> args = stackalloc WaylandBindings.WlArgument[1];
            args[0].S = ptr;
            WaylandBindings.MarshalArgs(proxy, opcode, null, WaylandBindings.ProxyGetVersion(proxy), 0u, args);
        }
    }

    public static byte* AllocNullTerminated(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        byte* ptr = (byte*)NativeMemory.AllocZeroed((nuint)(bytes.Length + 1));
        bytes.AsSpan().CopyTo(new Span<byte>(ptr, bytes.Length));
        return ptr;
    }

    public static void Free(byte* ptr)
    {
        if (ptr != null)
        {
            NativeMemory.Free(ptr);
        }
    }

    public static void DestroyProxy(ref nint proxy, uint releaseOpcode, bool hasDestructor)
    {
        if (proxy == 0)
        {
            return;
        }

        if (hasDestructor)
        {
            WaylandBindings.MarshalVoid(proxy, releaseOpcode, WaylandBindings.MarshalFlagDestroy);
        }
        else
        {
            WaylandBindings.ProxyDestroy(proxy);
        }

        proxy = 0;
    }
}
