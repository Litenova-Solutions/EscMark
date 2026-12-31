using System.Runtime.InteropServices;
using System.Text;
using EscMark.Wayland.Interop;

namespace EscMark.Wayland.Clipboard;

/// <summary>
/// Bounded POSIX pipe creation, read, and write primitives used for Wayland clipboard data transfers.
/// </summary>
internal sealed unsafe class PosixPipeTransfer
{
    public bool TryCreatePipe(out int readFd, out int writeFd)
    {
        int* fds = stackalloc int[2];
        fds[0] = -1;
        fds[1] = -1;
        if (LibcBindings.Pipe2(fds, LibcBindings.OCloexec) != 0)
        {
            if (fds[0] >= 0)
            {
                LibcBindings.Close(fds[0]);
            }

            if (fds[1] >= 0)
            {
                LibcBindings.Close(fds[1]);
            }

            readFd = -1;
            writeFd = -1;
            return false;
        }

        readFd = fds[0];
        writeFd = fds[1];
        return true;
    }

    public string ReadUtf8Text(int readFd, int maxBytes, int budgetMs)
    {
        byte[]? bytes = ReadBytes(readFd, maxBytes, budgetMs);
        return bytes is null ? string.Empty : Encoding.UTF8.GetString(bytes);
    }

    public byte[]? ReadBytes(int readFd, int maxBytes, int timeoutMs)
    {
        using MemoryStream stream = new();
        byte[] buffer = new byte[4096];
        long deadline = Environment.TickCount64 + timeoutMs;
        LibcBindings.PollFd* pollFd = stackalloc LibcBindings.PollFd[1];

        while (stream.Length < maxBytes)
        {
            long remainingMs = deadline - Environment.TickCount64;
            if (remainingMs <= 0)
            {
                break;
            }

            pollFd[0].Fd = readFd;
            pollFd[0].Events = LibcBindings.PollIn;
            pollFd[0].Revents = 0;
            int pollResult = LibcBindings.Poll(pollFd, 1, (int)remainingMs);

            if (pollResult < 0)
            {
                if (Marshal.GetLastPInvokeError() == LibcBindings.EIntr)
                {
                    continue;
                }

                break;
            }

            if (pollResult == 0 || (pollFd[0].Revents & (LibcBindings.PollIn | LibcBindings.PollHup | LibcBindings.PollErr)) == 0)
            {
                break;
            }

            nint read;
            fixed (byte* bufferPtr = buffer)
            {
                read = LibcBindings.Read(readFd, bufferPtr, (nuint)buffer.Length);
            }

            if (read > 0)
            {
                int available = maxBytes - (int)stream.Length;
                int toWrite = read < available ? (int)read : available;
                stream.Write(buffer, 0, toWrite);
                continue;
            }

            if (read == 0)
            {
                break;
            }

            int error = Marshal.GetLastPInvokeError();
            if (error == LibcBindings.EAgain || error == LibcBindings.EIntr)
            {
                continue;
            }

            break;
        }

        return stream.Length == 0 ? null : stream.ToArray();
    }

    public void WriteBytes(int fd, byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return;
        }

        fixed (byte* ptr = bytes)
        {
            int offset = 0;
            while (offset < bytes.Length)
            {
                nint written = LibcBindings.Write(fd, ptr + offset, (nuint)(bytes.Length - offset));
                if (written <= 0)
                {
                    break;
                }

                offset += (int)written;
            }
        }
    }
}
