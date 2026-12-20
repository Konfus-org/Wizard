using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Wizard.Engines;

/// <summary>
/// A Windows job object that stops each process in it when Wizard stops, also when Wizard crashes.
/// </summary>
/// <remarks>
/// The OS closes the handle of the job when Wizard stops, and then stops each process in the job. Do not dispose the
/// job while the engine must run: that stops the engine.
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class KillOnCloseJob : IDisposable
{
    private const int ExtendedLimitInformationClass = 9;
    private const uint KillOnJobClose = 0x2000;

    private readonly SafeFileHandle _job;

    /// <summary>
    /// Makes the job.
    /// </summary>
    /// <exception cref="Win32Exception">If Windows cannot make the job.</exception>
    public KillOnCloseJob()
    {
        _job = CreateJobObject(IntPtr.Zero, null);
        if (_job.IsInvalid)
            throw new Win32Exception();

        ExtendedLimits limits = new() { Basic = new BasicLimits { LimitFlags = KillOnJobClose } };
        if (
            !SetInformationJobObject(
                _job,
                ExtendedLimitInformationClass,
                limits,
                (uint)Marshal.SizeOf<ExtendedLimits>()
            )
        )
        {
            _job.Dispose();
            throw new Win32Exception();
        }
    }

    /// <summary>
    /// Puts a process in the job. A process that it starts after this is also in the job.
    /// </summary>
    /// <param name="process">The process, which must run.</param>
    /// <exception cref="Win32Exception">If Windows cannot put the process in the job.</exception>
    public void Add(Process process)
    {
        if (!AssignProcessToJobObject(_job, process.SafeHandle))
            throw new Win32Exception();
    }

    /// <summary>
    /// Closes the job, and stops each process that is still in it.
    /// </summary>
    public void Dispose() => _job.Dispose();

    [LibraryImport(
        "kernel32.dll",
        EntryPoint = "CreateJobObjectW",
        SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16
    )]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(
        SafeFileHandle job,
        int infoClass,
        in ExtendedLimits info,
        uint length
    );

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    /// <summary>
    /// <c>JOBOBJECT_BASIC_LIMIT_INFORMATION</c>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimits
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    /// <summary>
    /// <c>JOBOBJECT_EXTENDED_LIMIT_INFORMATION</c>, with <c>IO_COUNTERS</c> in place.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public BasicLimits Basic;
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }
}
