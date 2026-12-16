using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Yoink;

static class Native
{
	public const int WM_CLIPBOARDUPDATE = 0x031D;

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool AddClipboardFormatListener(IntPtr hwnd);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

	[DllImport("user32.dll")]
	public static extern bool FlashWindow(IntPtr hwnd, bool invert);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	struct STARTUPINFO
	{
		public int cb;
		public string? lpReserved, lpDesktop, lpTitle;
		public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
		public short wShowWindow, cbReserved2;
		public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

	[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	static extern bool CreateProcess(string? app, string cmdLine, IntPtr pa, IntPtr ta, bool inherit, uint flags,
		IntPtr env, string? cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

	[DllImport("kernel32.dll")]
	static extern bool CloseHandle(IntPtr h);

	const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000, CREATE_NEW_PROCESS_GROUP = 0x00000200;

	/// <summary>Start a process outside our job object (Chrome puts native hosts in one), no handle inheritance.</summary>
	public static void StartDetached(string exe, string args)
	{
		string cmd = $"\"{exe}\" {args}";
		var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>() };
		string cwd = Path.GetDirectoryName(exe)!;
		if (!CreateProcess(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP,
				IntPtr.Zero, cwd, ref si, out var pi))
		{
			// Job doesn't allow breakaway: start normally and hope it isn't kill-on-close.
			if (!CreateProcess(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, CREATE_NEW_PROCESS_GROUP, IntPtr.Zero, cwd, ref si, out pi))
				throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		CloseHandle(pi.hThread);
		CloseHandle(pi.hProcess);
	}
}
