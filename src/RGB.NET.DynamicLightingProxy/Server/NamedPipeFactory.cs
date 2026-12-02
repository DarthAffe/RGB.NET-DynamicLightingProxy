using System;
using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// Creates the instances of the pipe the proxy listens on.
/// </summary>
/// <remarks>
/// Only the user the proxy runs as can connect, and only from this machine. .NET's PipeOptions.CurrentUserOnly sets the access but still lets
/// remote clients in (\\host\pipe\...), so the pipe is created directly with PIPE_REJECT_REMOTE_CLIENTS.
/// </remarks>
internal static partial class NamedPipeFactory
{
    #region Constants

    private const uint PIPE_ACCESS_DUPLEX = 0x00000003;
    private const uint FILE_FLAG_FIRST_PIPE_INSTANCE = 0x00080000;
    private const uint FILE_FLAG_OVERLAPPED = 0x40000000;
    private const uint PIPE_TYPE_BYTE = 0x00000000;
    private const uint PIPE_REJECT_REMOTE_CLIENTS = 0x00000008;
    private const uint PIPE_UNLIMITED_INSTANCES = 255;
    private const uint BUFFER_SIZE = 64 * 1024;

    #endregion

    #region Methods

    /// <summary>
    /// Creates an instance of the pipe that waits for a client.
    /// </summary>
    /// <param name="name">The name of the pipe, without \\.\pipe\.</param>
    /// <param name="isFirst">A value indicating whether it's the first instance. It fails if another process has the pipe already.</param>
    /// <returns>The pipe, not connected yet.</returns>
    /// <exception cref="Win32Exception">The pipe couldn't be created, for the first instance usually because another process has it.</exception>
    public static unsafe NamedPipeServerStream Create(string name, bool isFirst)
    {
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("The user of the process isn't known.");
        PipeSecurity security = new();
        security.SetOwner(user);
        security.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.FullControl, AccessControlType.Allow));
        byte[] descriptor = security.GetSecurityDescriptorBinaryForm();

        fixed (byte* pointer = descriptor)
        {
            SECURITY_ATTRIBUTES attributes = new() { nLength = sizeof(SECURITY_ATTRIBUTES), lpSecurityDescriptor = (nint)pointer };
            uint openMode = PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED | (isFirst ? FILE_FLAG_FIRST_PIPE_INSTANCE : 0);

            SafePipeHandle handle = CreateNamedPipeW(@"\\.\pipe\" + name, openMode, PIPE_TYPE_BYTE | PIPE_REJECT_REMOTE_CLIENTS, PIPE_UNLIMITED_INSTANCES,
                                                     BUFFER_SIZE, BUFFER_SIZE, 0, ref attributes);
            if (handle.IsInvalid)
            {
                Win32Exception exception = new();
                handle.Dispose();
                throw exception;
            }

            return new NamedPipeServerStream(PipeDirection.InOut, true, false, handle);
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafePipeHandle CreateNamedPipeW(string name, uint openMode, uint pipeMode, uint maxInstances, uint outBufferSize, uint inBufferSize,
                                                           uint defaultTimeout, ref SECURITY_ATTRIBUTES attributes);

    #endregion

    #region Types

    [StructLayout(LayoutKind.Sequential)]
    private struct SECURITY_ATTRIBUTES
    {
        public int nLength;
        public nint lpSecurityDescriptor;
        public int bInheritHandle;
    }

    #endregion
}
