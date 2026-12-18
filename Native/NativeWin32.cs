using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace TOTVSHub
{
    public static class NativeWin32
    {
        public const uint PROCESS_TERMINATE = 0x0001;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const uint TOKEN_QUERY = 0x0008;
        public const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        public const uint SE_PRIVILEGE_ENABLED = 0x00000002;
        public const uint STILL_ACTIVE = 259;
        public const int WM_GETMINMAXINFO = 0x0024;
        public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool AdjustTokenPrivileges(
            IntPtr TokenHandle,
            bool DisableAllPrivileges,
            ref TOKEN_PRIVILEGES NewState,
            uint BufferLength,
            IntPtr PreviousState,
            IntPtr ReturnLength);

        private static bool _debugPrivilegeAttempted = false;

        public static bool IsCurrentProcessElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static void EnableSeDebugPrivilege()
        {
            if (_debugPrivilegeAttempted) return;
            _debugPrivilegeAttempted = true;
            IntPtr hToken = IntPtr.Zero;
            try
            {
                using (Process cur = Process.GetCurrentProcess())
                {
                    if (!OpenProcessToken(cur.Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out hToken))
                        return;

                    LUID luid;
                    if (!LookupPrivilegeValue(null, "SeDebugPrivilege", out luid))
                        return;

                    TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                    tp.PrivilegeCount = 1;
                    tp.Luid = luid;
                    tp.Attributes = SE_PRIVILEGE_ENABLED;

                    AdjustTokenPrivileges(hToken, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                }
            }
            catch { }
            finally
            {
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
            }
        }

        public static bool IsProcessAlive(int pid)
        {
            if (pid <= 0) return false;
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    uint exitCode;
                    if (GetExitCodeProcess(hProc, out exitCode))
                        return exitCode == STILL_ACTIVE;
                    return true;
                }

                int err = Marshal.GetLastWin32Error();
                if (err == 5) // ERROR_ACCESS_DENIED: processo existe (de outro usuario/elevado) e continua ativo!
                    return true;
                if (err == 87) // ERROR_INVALID_PARAMETER: PID nao existe mais
                    return false;
            }
            catch { }
            finally
            {
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }

            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    return p != null;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch
            {
                return true;
            }
        }

        public static bool TryTerminateProcessNative(int pid)
        {
            if (pid <= 0) return false;
            EnableSeDebugPrivilege();
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_TERMINATE, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    return TerminateProcess(hProc, 1);
                }
            }
            catch { }
            finally
            {
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }
            return false;
        }

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_MEMORY_COUNTERS_EX
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
            public UIntPtr PrivateUsage;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessTimes(
            IntPtr hProcess,
            out System.Runtime.InteropServices.ComTypes.FILETIME lpCreationTime,
            out System.Runtime.InteropServices.ComTypes.FILETIME lpExitTime,
            out System.Runtime.InteropServices.ComTypes.FILETIME lpKernelTime,
            out System.Runtime.InteropServices.ComTypes.FILETIME lpUserTime);

        [DllImport("psapi.dll", SetLastError = true)]
        public static extern bool GetProcessMemoryInfo(
            IntPtr hProcess,
            out PROCESS_MEMORY_COUNTERS_EX counters,
            uint size);

        public static string GetProcessImagePathSafe(int pid)
        {
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    StringBuilder sb = new StringBuilder(1024);
                    int size = sb.Capacity;
                    if (QueryFullProcessImageName(hProc, 0, sb, ref size))
                    {
                        return sb.ToString();
                    }
                }
            }
            catch { }
            finally
            {
                if (hProc != IntPtr.Zero)
                    CloseHandle(hProc);
            }
            return null;
        }

        public static string GetProcessOwnerUser(int pid)
        {
            if (pid <= 0) return null;

            // 1. Tentativa rapida nativa via Token do Processo
            IntPtr hProc = IntPtr.Zero;
            IntPtr hToken = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc != IntPtr.Zero && OpenProcessToken(hProc, TOKEN_QUERY, out hToken))
                {
                    using (WindowsIdentity wi = new WindowsIdentity(hToken))
                    {
                        string full = wi.Name;
                        if (!string.IsNullOrEmpty(full))
                        {
                            int slash = full.IndexOf('\\');
                            string res = slash >= 0 ? full.Substring(slash + 1) : full;
                            if (string.Equals(res, "SYSTEM", StringComparison.OrdinalIgnoreCase))
                                return "system";
                            return res;
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }

            // 2. Fallback via WMI Win32_Process GetOwner
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT ProcessId FROM Win32_Process WHERE ProcessId = " + pid))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        object[] outParams = new object[2];
                        int ret = Convert.ToInt32(o.InvokeMethod("GetOwner", outParams));
                        if (ret == 0 && outParams[0] != null && !string.IsNullOrWhiteSpace(outParams[0].ToString()))
                        {
                            string wmiUser = outParams[0].ToString().Trim();
                            int slash = wmiUser.IndexOf('\\');
                            string res = slash >= 0 ? wmiUser.Substring(slash + 1) : wmiUser;
                            if (string.Equals(res, "SYSTEM", StringComparison.OrdinalIgnoreCase))
                                return "system";
                            return res;
                        }
                    }
                }
            }
            catch { }

            // 3. Fallback via tasklist /v /fi "PID eq <pid>" /fo csv /nh
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "tasklist.exe";
                psi.Arguments = string.Format("/v /fi \"PID eq {0}\" /fo csv /nh", pid);
                psi.RedirectStandardOutput = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(2000);
                        if (!string.IsNullOrWhiteSpace(output))
                        {
                            string[] cols = output.Trim().Split(new string[] { "\",\"" }, StringSplitOptions.None);
                            if (cols.Length >= 7)
                            {
                                string userCol = cols[6].Trim('"').Trim();
                                if (string.Equals(userCol, "N/A", StringComparison.OrdinalIgnoreCase))
                                    return "system";
                                int slash = userCol.IndexOf('\\');
                                string res = slash >= 0 ? userCol.Substring(slash + 1) : userCol;
                                if (string.Equals(res, "SYSTEM", StringComparison.OrdinalIgnoreCase))
                                    return "system";
                                return res;
                            }
                        }
                    }
                }
            }
            catch { }

            return "system";
        }

        public static int GetProcessIdByTcpPort(int port)
        {
            if (port <= 0) return 0;
            try
            {
                Dictionary<int, int> map = GetListeningTcpPortsMap();
                int pid;
                if (map.TryGetValue(port, out pid) && pid > 0)
                    return pid;
            }
            catch { }
            return 0;
        }

        public static Dictionary<int, int> GetListeningTcpPortsMap()
        {
            Dictionary<int, int> map = new Dictionary<int, int>();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "netstat.exe";
                psi.Arguments = "-ano";
                psi.RedirectStandardOutput = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(2000);
                        if (!string.IsNullOrEmpty(output))
                        {
                            string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                            foreach (string line in lines)
                            {
                                string trimmedLine = line.TrimStart();
                                if (!trimmedLine.StartsWith("TCP", StringComparison.OrdinalIgnoreCase))
                                    continue;
                                string upper = trimmedLine.ToUpperInvariant();
                                if (!upper.Contains("LISTENING") && !upper.Contains("ESCUTANDO"))
                                    continue;

                                var m = System.Text.RegularExpressions.Regex.Match(
                                    line,
                                    @":(?<p>\d+)\s+\S+\s+(?:LISTENING|ESCUTANDO)\s+(?<pid>\d+)",
                                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                if (m.Success)
                                {
                                    int port, pid;
                                    if (int.TryParse(m.Groups["p"].Value, out port) &&
                                        int.TryParse(m.Groups["pid"].Value, out pid) &&
                                        port > 0 && pid > 0)
                                    {
                                        if (!map.ContainsKey(port))
                                            map[port] = pid;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return map;
        }

        public static string GetProcessNameSafe(int pid)
        {
            if (pid <= 0) return "";
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    return p.ProcessName;
                }
            }
            catch { }
            try
            {
                string path = GetProcessImagePathSafe(pid);
                if (!string.IsNullOrEmpty(path))
                    return System.IO.Path.GetFileNameWithoutExtension(path);
            }
            catch { }
            return "PID " + pid;
        }

        public static void GetProcessCpuAndRam(int pid, ref TimeSpan lastCpuTime, ref DateTime lastSampleTime, out double cpuPercent, out long ramMb)
        {
            cpuPercent = 0;
            ramMb = 0;
            if (pid <= 0) return;

            IntPtr hProc = IntPtr.Zero;
            try
            {
                uint access = PROCESS_QUERY_LIMITED_INFORMATION | 0x0010 | 0x0400;
                hProc = OpenProcess(access, false, pid);
                if (hProc == IntPtr.Zero)
                    hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);

                if (hProc != IntPtr.Zero)
                {
                    PROCESS_MEMORY_COUNTERS_EX counters;
                    counters.cb = (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS_EX));
                    if (GetProcessMemoryInfo(hProc, out counters, counters.cb))
                    {
                        ulong ws = counters.WorkingSetSize.ToUInt64();
                        if (ws > 0)
                        {
                            ramMb = (long)Math.Round(ws / (1024.0 * 1024.0));
                            if (ramMb == 0) ramMb = 1;
                        }
                    }

                    System.Runtime.InteropServices.ComTypes.FILETIME ftCreate, ftExit, ftKernel, ftUser;
                    if (GetProcessTimes(hProc, out ftCreate, out ftExit, out ftKernel, out ftUser))
                    {
                        long kTicks = (((long)ftKernel.dwHighDateTime) << 32) | (uint)ftKernel.dwLowDateTime;
                        long uTicks = (((long)ftUser.dwHighDateTime) << 32) | (uint)ftUser.dwLowDateTime;
                        TimeSpan totalProcessorTime = TimeSpan.FromTicks(kTicks + uTicks);

                        DateTime now = DateTime.UtcNow;
                        if (lastSampleTime > DateTime.MinValue && now > lastSampleTime)
                        {
                            double elapsedMs = (now - lastSampleTime).TotalMilliseconds;
                            double cpuUsedMs = (totalProcessorTime - lastCpuTime).TotalMilliseconds;
                            if (elapsedMs > 0)
                            {
                                cpuPercent = Math.Round((cpuUsedMs / (elapsedMs * Environment.ProcessorCount)) * 100.0, 1);
                                if (cpuPercent < 0) cpuPercent = 0;
                                if (cpuPercent > 100) cpuPercent = 100;
                            }
                        }

                        lastCpuTime = totalProcessorTime;
                        lastSampleTime = now;
                    }
                }
            }
            catch { }
            finally
            {
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }

            if (ramMb <= 0)
            {
                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        long ws = p.WorkingSet64;
                        if (ws <= 0) ws = p.PagedMemorySize64;
                        if (ws > 0)
                        {
                            ramMb = (long)Math.Round(ws / (1024.0 * 1024.0));
                            if (ramMb == 0) ramMb = 1;
                        }
                    }
                }
                catch { }
            }

            if (lastCpuTime == TimeSpan.Zero)
            {
                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        DateTime now = DateTime.UtcNow;
                        TimeSpan totalProcessorTime = p.TotalProcessorTime;

                        if (lastSampleTime > DateTime.MinValue && now > lastSampleTime)
                        {
                            double elapsedMs = (now - lastSampleTime).TotalMilliseconds;
                            double cpuUsedMs = (totalProcessorTime - lastCpuTime).TotalMilliseconds;
                            if (elapsedMs > 0)
                            {
                                cpuPercent = Math.Round((cpuUsedMs / (elapsedMs * Environment.ProcessorCount)) * 100.0, 1);
                                if (cpuPercent < 0) cpuPercent = 0;
                                if (cpuPercent > 100) cpuPercent = 100;
                            }
                        }

                        lastCpuTime = totalProcessorTime;
                        lastSampleTime = now;
                    }
                }
                catch { }
            }
        }

        public static IntPtr MultiMonitorWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
            {
                MINMAXINFO mmi = (MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    MONITORINFO monitorInfo = new MONITORINFO();
                    monitorInfo.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(monitor, ref monitorInfo))
                    {
                        RECT rcWork = monitorInfo.rcWork;
                        RECT rcMonitor = monitorInfo.rcMonitor;
                        mmi.ptMaxPosition.X = Math.Abs(rcWork.Left - rcMonitor.Left);
                        mmi.ptMaxPosition.Y = Math.Abs(rcWork.Top - rcMonitor.Top);
                        mmi.ptMaxSize.X = Math.Abs(rcWork.Right - rcWork.Left);
                        mmi.ptMaxSize.Y = Math.Abs(rcWork.Bottom - rcWork.Top);
                    }
                }
                Marshal.StructureToPtr(mmi, lParam, true);
                handled = true;
            }
            return IntPtr.Zero;
        }

        // ====================================================================
        // Seletor Moderno de Pasta (IFileOpenDialog / FOS_PICKFOLDERS)
        // Mesmo estilo moderno do OpenFileDialog do Windows 10/11
        // ====================================================================
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogCom { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialogCom
        {
            [PreserveSig] uint Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItemCom psi);
            void SetFolder(IShellItemCom psi);
            void GetFolder(out IShellItemCom ppsi);
            void GetCurrentSelection(out IShellItemCom ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItemCom ppsi);
            void AddPlace(IShellItemCom psi, int alignment);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemCom
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItemCom ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItemCom psi, uint hint, out int piOrder);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemCom ppv);

        public static string PickFolderModern(IntPtr ownerHwnd, string title, string initialDirectory)
        {
            IFileDialogCom dialog = null;
            IShellItemCom initialItem = null;
            IShellItemCom resultItem = null;
            try
            {
                dialog = (IFileDialogCom)new FileOpenDialogCom();
                uint options;
                dialog.GetOptions(out options);
                // FOS_PICKFOLDERS (0x20) | FOS_FORCEFILESYSTEM (0x40) | FOS_PATHMUSTEXIST (0x800)
                dialog.SetOptions(options | 0x00000020u | 0x00000040u | 0x00000800u);

                if (!string.IsNullOrWhiteSpace(title))
                    dialog.SetTitle(title);

                if (!string.IsNullOrWhiteSpace(initialDirectory) && System.IO.Directory.Exists(initialDirectory))
                {
                    Guid shellItemGuid = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
                    if (SHCreateItemFromParsingName(initialDirectory, IntPtr.Zero, ref shellItemGuid, out initialItem) == 0 && initialItem != null)
                    {
                        dialog.SetFolder(initialItem);
                    }
                }

                uint hr = dialog.Show(ownerHwnd);
                if (hr == 0)
                {
                    dialog.GetResult(out resultItem);
                    if (resultItem != null)
                    {
                        string path;
                        resultItem.GetDisplayName(0x80058000u, out path); // SIGDN_FILESYSPATH
                        return path;
                    }
                }
                return null;
            }
            catch
            {
                using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                {
                    if (!string.IsNullOrWhiteSpace(title)) fbd.Description = title;
                    if (!string.IsNullOrWhiteSpace(initialDirectory) && System.IO.Directory.Exists(initialDirectory))
                        fbd.SelectedPath = initialDirectory;
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                        return fbd.SelectedPath;
                }
                return null;
            }
            finally
            {
                if (resultItem != null) try { Marshal.ReleaseComObject(resultItem); } catch { }
                if (initialItem != null) try { Marshal.ReleaseComObject(initialItem); } catch { }
                if (dialog != null) try { Marshal.ReleaseComObject(dialog); } catch { }
            }
        }
    }
}