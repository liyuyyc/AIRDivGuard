using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

class AIRDivGuard
{
    const uint DEBUG_ONLY_THIS_PROCESS = 0x00000002;
    const uint DBG_CONTINUE = 0x00010002;
    const uint DBG_EXCEPTION_NOT_HANDLED = 0x80010001;
    const uint EXCEPTION_DEBUG_EVENT = 1;
    const uint EXIT_PROCESS_DEBUG_EVENT = 5;
    const uint CONTEXT_i386 = 0x00010000;
    const uint CONTEXT_CONTROL = CONTEXT_i386 | 0x1;
    const uint CONTEXT_INTEGER = CONTEXT_i386 | 0x2;
    const uint CONTEXT_SEGMENTS = CONTEXT_i386 | 0x4;
    const uint THREAD_GET_CONTEXT = 0x0008;
    const uint THREAD_SET_CONTEXT = 0x0010;
    const uint THREAD_QUERY_INFORMATION = 0x0040;
    const uint PROCESS_ALL_ACCESS = 0x001F0FFF;
    const uint STATUS_INTEGER_OVERFLOW = 0xC0000095;
    const uint STATUS_BREAKPOINT = 0x80000003;

    [StructLayout(LayoutKind.Sequential)]
    public struct STARTUPINFO
    {
        public uint cb, lpReserved, lpDesktop, lpTitle;
        public uint dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public ushort wShowWindow, cbReserved2;
        public uint lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION
    {
        public IntPtr hProcess, hThread;
        public uint dwProcessId, dwThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FLOATING_SAVE_AREA
    {
        public uint ControlWord, StatusWord, TagWord, ErrorOffset, ErrorSelector, DataOffset, DataSelector;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 80)]
        public byte[] RegisterArea;
        public uint Cr0NpxState;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CONTEXT
    {
        public uint ContextFlags;
        public uint Dr0, Dr1, Dr2, Dr3, Dr6, Dr7;
        public FLOATING_SAVE_AREA FloatSave;
        public uint SegGs, SegFs, SegEs, SegDs;
        public uint Edi, Esi, Ebx, Edx, Ecx, Eax;
        public uint Ebp, Eip, SegCs, EFlags, Esp, SegSs;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 512)]
        public byte[] ExtendedRegisters;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DEBUG_EVENT
    {
        public uint dwDebugEventCode;
        public uint dwProcessId;
        public uint dwThreadId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 176)]
        public byte[] u;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcess(string lpApplicationName, string lpCommandLine, IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment,
        string lpCurrentDirectory, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool WaitForDebugEvent(ref DEBUG_EVENT lpDebugEvent, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ContinueDebugEvent(uint dwProcessId, uint dwThreadId, uint dwContinueStatus);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DebugActiveProcess(uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenThread(uint dwDesiredAccess, bool bInheritHandle, uint dwThreadId);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetThreadContext(IntPtr hThread, ref CONTEXT lpContext);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetThreadContext(IntPtr hThread, ref CONTEXT lpContext);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, IntPtr nSize, out IntPtr lpNumberOfBytesRead);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentProcessId();

    static StreamWriter log;
    static IntPtr hProcess = IntPtr.Zero;
    static uint pid = 0;
    static long airBase = 0;
    static long airSize = 0;
    static bool airResolved = false;
    static int patched = 0;
    static int seen = 0;
    static long lastKey = -1;
    static int lastCount = 0;
    static long lastTicks = 0;
    static void Log(string s)
    {
        string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s;
        try { Console.WriteLine(line); } catch { }
        if (log != null) { log.WriteLine(line); log.Flush(); }
    }

    static void ResolveAirModule()
    {
        airResolved = true;
        try
        {
            Process p = Process.GetProcessById((int)pid);
            foreach (ProcessModule m in p.Modules)
            {
                if (m.ModuleName.Equals("Adobe AIR.dll", StringComparison.OrdinalIgnoreCase))
                {
                    airBase = m.BaseAddress.ToInt64();
                    airSize = m.ModuleMemorySize;
                    Log(string.Format("AIR base=0x{0:X8} size=0x{1:X8} version={2}", airBase, airSize, m.FileVersionInfo.FileVersion));
                    p.Dispose();
                    return;
                }
            }
            p.Dispose();
            Log("WARN Adobe AIR.dll not found");
        }
        catch (Exception e)
        {
            Log("WARN module resolve failed: " + e.Message);
        }
    }

    static bool IsDivInstruction(ref CONTEXT ctx, out string desc, out int readErr, out int bytesRead, out string hex)
    {
        desc = ""; readErr = 0; bytesRead = 0; hex = "-";
        byte[] buf = new byte[8];
        IntPtr read;
        if (!ReadProcessMemory(hProcess, new IntPtr(ctx.Eip), buf, new IntPtr(buf.Length), out read))
        {
            readErr = Marshal.GetLastWin32Error();
            return false;
        }
        bytesRead = read.ToInt32();
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < bytesRead; i++) sb.Append(buf[i].ToString("X2"));
        hex = sb.ToString();
        if (bytesRead < 2) return false;
        uint op = buf[0];
        uint reg = (uint)((buf[1] >> 3) & 7);
        if (op == 0xF7 && reg == 6) { desc = "div r/m32"; return true; }
        if (op == 0xF7 && reg == 7) { desc = "idiv r/m32"; return true; }
        if (op == 0xF6 && reg == 6) { desc = "div r/m8"; return true; }
        if (op == 0xF6 && reg == 7) { desc = "idiv r/m8"; return true; }
        return false;
    }

    static string DirKey()
    {
        string d = AppDomain.CurrentDomain.BaseDirectory.ToLowerInvariant();
        uint h = 2166136261;
        for (int i = 0; i < d.Length; i++) { h = (h ^ (uint)d[i]) * 16777619; }
        return "Local\\AIRDivGuard_" + h.ToString("X8");
    }

    static uint WaitForProcess(string exePath)
    {
        string target = exePath.ToLowerInvariant();
        string pname = Path.GetFileNameWithoutExtension(exePath);
        Log("WATCH standby, target=" + exePath);
        uint self = GetCurrentProcessId();
        System.Collections.Generic.List<uint> skipped = new System.Collections.Generic.List<uint>();
        while (true)
        {
            Process[] ps = Process.GetProcessesByName(pname);
            foreach (Process tp in ps)
            {
                uint tpid = 0;
                string path = null;
                try
                {
                    tpid = (uint)tp.Id;
                    path = tp.MainModule.FileName;
                }
                catch { }
                finally { try { tp.Dispose(); } catch { } }

                if (tpid == 0 || tpid == self) continue;
                if (path == null)
                {
                    if (!skipped.Contains(tpid)) { skipped.Add(tpid); Log("WATCH skip pid " + tpid + " (path unreadable)"); }
                    continue;
                }
                if (!string.Equals(path.ToLowerInvariant(), target, StringComparison.Ordinal))
                {
                    if (!skipped.Contains(tpid)) { skipped.Add(tpid); Log("WATCH skip pid " + tpid + " other copy: " + path); }
                    continue;
                }
                if (DebugActiveProcess(tpid))
                {
                    Log("WATCH detected pid=" + tpid + " match=" + path + ", attach ok");
                    return tpid;
                }
                Log("WATCH attach failed pid=" + tpid + " err=" + Marshal.GetLastWin32Error());
                System.Threading.Thread.Sleep(300);
            }
            System.Threading.Thread.Sleep(400);
        }
    }

    static int DoStop()
    {
        int killed = 0;
        int self = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcessesByName("AIRDivGuard"))
        {
            try
            {
                if (p.Id == self) { p.Dispose(); continue; }
                Log("STOP killing pid " + p.Id);
                p.Kill();
                p.WaitForExit(3000);
                killed++;
            }
            catch (Exception ex) { Log("STOP kill error: " + ex.Message); }
            finally { try { p.Dispose(); } catch { } }
        }
        Log("STOP done, killed=" + killed);
        MsgBox("已结束 " + killed + " 个 AIRDivGuard 监听进程。", "AIRDivGuard");
        return 0;
    }
    static uint LaunchGame(string exe)
    {
        STARTUPINFO si = new STARTUPINFO();
        si.cb = (uint)Marshal.SizeOf(typeof(STARTUPINFO));
        PROCESS_INFORMATION pi;
        string cmd = "\"" + exe + "\"" + (extraArgsCmd == null || extraArgsCmd.Length == 0 ? "" : " " + extraArgsCmd);
        bool ok = CreateProcess(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, DEBUG_ONLY_THIS_PROCESS,
            IntPtr.Zero, Path.GetDirectoryName(exe), ref si, out pi);
        if (!ok) { Log("CreateProcess failed " + Marshal.GetLastWin32Error()); return 0; }
        hProcess = pi.hProcess;
        Log("launched pid " + pi.dwProcessId + " " + exe);
        return pi.dwProcessId;
    }
    static int Main(string[] args)
    {
        string logDir = AppDomain.CurrentDomain.BaseDirectory;
        string logPath = Path.Combine(logDir, "airfix_log.txt");
        try
        {
            if (File.Exists(logPath) && new FileInfo(logPath).Length > 5 * 1024 * 1024)
            {
                string oldLog = Path.Combine(logDir, "airfix_log.prev.txt");
                if (File.Exists(oldLog)) File.Delete(oldLog);
                File.Move(logPath, oldLog);
            }
        }
        catch { }
        try
        {
            FileStream lfs = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            log = new StreamWriter(lfs, Encoding.UTF8);
        }
        catch { }
        Log("=== AIRDivGuard start ===");

        if (args.Length >= 1 && (args[0] == "-install" || args[0] == "-uninstall" || args[0] == "-register"))
        {
            MsgBox("关联启动的建立与卸载已改由同目录的 AIRDivGuard.cmd 负责。\r\n\r\n请双击运行 AIRDivGuard.cmd，在菜单中选择 1 建立或 2 卸载。\r\n\r\nAIRDivGuard.exe 本身为便携监听模式：双击即在本目录后台监听，不写入任何注册表。", "AIRDivGuard");
            if (log != null) { log.Flush(); log.Close(); }
            return 0;
        }

        string selfDir = AppDomain.CurrentDomain.BaseDirectory;
        string exe = Path.Combine(selfDir, "HenryStickmin.exe");
        string mode = "watch";
        uint explicitPid = 0;
        bool showTip = args.Length == 0;

        if (args.Length == 0)
        {
            mode = "watch";
        }
        else if (!args[0].StartsWith("-") && args[0].IndexOf(".exe", StringComparison.OrdinalIgnoreCase) > 0)
        {
            mode = "ifeo";
            fromIfeo = true;
            exe = args[0];
            for (int ei = 1; ei < args.Length; ei++) extraArgsCmd += (extraArgsCmd.Length > 0 ? " " : "") + QuoteArg(args[ei]);
            Log("IFEo invoke: target=" + exe + " extra=" + extraArgsCmd);
        }
        else
        {
            for (int ai = 0; ai < args.Length; ai++)
            {
                string a = args[ai];
                if (a.Equals("-watch", StringComparison.OrdinalIgnoreCase) || a.Equals("-silent", StringComparison.OrdinalIgnoreCase)) mode = "watch";
                else if (a.Equals("-launch", StringComparison.OrdinalIgnoreCase)) mode = "launch";
                else if (a.Equals("-register", StringComparison.OrdinalIgnoreCase) || a.Equals("-install", StringComparison.OrdinalIgnoreCase)) mode = "register";
                else if (a.Equals("-remove", StringComparison.OrdinalIgnoreCase) || a.Equals("-uninstall", StringComparison.OrdinalIgnoreCase)) mode = "remove";
                else if (a.Equals("-stop", StringComparison.OrdinalIgnoreCase)) return DoStop();
                else if (a.Equals("-attach", StringComparison.OrdinalIgnoreCase))
                {
                    if (ai + 1 < args.Length && uint.TryParse(args[ai + 1], out explicitPid)) { mode = "attach"; ai++; }
                    else { Log("bad pid for -attach"); return 2; }
                }
                else if (a.StartsWith("-")) { Log("unknown switch " + a); }
                else if (File.Exists(a)) exe = a;
            }
        }

        if (mode == "register")
        {
            MsgBox("关联启动的写入已拆分到独立脚本。\r\n\r\n请运行同一文件夹的 AIRDivGuard.cmd，选择 1 建立关联（会自动请求管理员权限）。\r\n\r\n本 exe 双击即进入便携常驻监听模式。", "AIRDivGuard");
            if (log != null) { log.Flush(); log.Close(); }
            return 1;
        }

        if (mode == "remove")
        {
            int rm = DoRemove();
            if (log != null) { log.Flush(); log.Close(); }
            MsgBox(rm == 0 ? "已取消关联启动：\n\n· 已删除 HKLM 与 Wow6432Node 两个视图下的 IFEO 子键\n· 已清理 HKCU 残留与旧版开机自启项\n· 已结束残留监听进程与遗留稳定副本\n\n游戏本体未被修改，可正常启动。" : "清理未完成，详见 airfix_log.txt。", "AIRDivGuard");
            return rm;
        }

        if (fromIfeo)
        {
            if (!IfeoPathMatches(exe))
            {
                Log("IFEo path mismatch, passthrough launch");
                if (log != null) log.Flush();
                return Passthrough(exe, extraArgsCmd, SafeDir(exe));
            }
            bool busy = false;
            try { System.Threading.Mutex mm = System.Threading.Mutex.OpenExisting(DirKey()); busy = true; mm.Close(); }
            catch { busy = false; }
            if (busy)
            {
                Log("IFEo: portable watcher already running, passthrough");
                if (log != null) log.Flush();
                return Passthrough(exe, extraArgsCmd, SafeDir(exe));
            }
            mode = "launch";
        }

        if (mode == "watch")
        {
            bool createdNew = false;
            singleInstance = new System.Threading.Mutex(true, DirKey(), out createdNew);
            if (!createdNew)
            {
                Log("another watcher already running for this folder, exit");
                if (showTip) MsgBox("本目录已有监听在运行，无需重复启动。\r\n\r\n日志：\r\n" + Path.Combine(selfDir, "airfix_log.txt"), "AIRDivGuard");
                return 0;
            }
            Log("watcher start, folder=" + selfDir);
            if (showTip)
            {
                string tip = "AIRDivGuard 已在后台开始监听。\r\n\r\n本工具只对以下目录中的游戏生效：\r\n" + selfDir + "\r\n\r\n日志：\r\n" + Path.Combine(selfDir, "airfix_log.txt") + "\r\n\r\n现在直接从 Steam 启动游戏即可，本工具会自动附加拦截。\r\n本窗口关闭不影响监听。";
                System.Threading.Thread tipThread = new System.Threading.Thread(delegate() { MsgBox(tip, "AIRDivGuard"); });
                tipThread.IsBackground = true;
                tipThread.Start();
            }
        }

        int lastExit = 0;
        while (true)
        {
            hProcess = IntPtr.Zero;
            uint target = 0;
            if (mode == "watch")
            {
                target = WaitForProcess(exe);
            }
            else if (mode == "attach")
            {
                if (!DebugActiveProcess(explicitPid)) { Log("DebugActiveProcess failed " + Marshal.GetLastWin32Error()); return 3; }
                target = explicitPid;
                Log("attached pid " + explicitPid);
            }
            else
            {
                if (!File.Exists(exe)) { Log("exe not found " + exe); if (fromIfeo) { if (log != null) log.Flush(); return Passthrough(exe, extraArgsCmd, SafeDir(exe)); } return 2; }
                if (fromIfeo) SuspendIfeo();
                target = LaunchGame(exe);
                if (fromIfeo) RestoreIfeo();
                if (target == 0)
                {
                    Log("launch failed, target=" + exe);
                    if (fromIfeo) { if (log != null) log.Flush(); return Passthrough(exe, extraArgsCmd, SafeDir(exe)); }
                    return 3;
                }
            }

            pid = target;
            airBase = 0; airSize = 0; airResolved = false;
            patched = 0; seen = 0; lastKey = -1; lastCount = 0; lastTicks = 0;
            if (hProcess == IntPtr.Zero)
            {
                hProcess = OpenProcess(PROCESS_ALL_ACCESS, false, pid);
                if (hProcess == IntPtr.Zero) Log("WARN OpenProcess failed " + Marshal.GetLastWin32Error());
                else Log("session start pid " + pid + " hProcess=0x" + hProcess.ToString("X"));
            }
            else Log("session start pid " + pid);

            lastExit = DebugLoop();
            if (hProcess != IntPtr.Zero) { CloseHandle(hProcess); hProcess = IntPtr.Zero; }
            Log(string.Format("session end exit=0x{0:X8} seen={1} patched={2}", lastExit, seen, patched));
            if (mode != "watch") break;
            Log("back to standby");
        }
        Log(string.Format("=== end seen={0} patched={1} ===", seen, patched));
        if (log != null) { log.Flush(); log.Close(); }
        return lastExit;
    }

    // ===== 安装 / 卸载 =====
    static System.Threading.Mutex singleInstance;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    static void MsgBox(string text, string caption)
    {
        try { MessageBoxW(IntPtr.Zero, text, caption, 0x40); } catch { }
    }

    const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunValueName = "AIRDivGuard";
    const string InstallFolderName = "AIRDivGuard";

    static string InstallDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), InstallFolderName);
    }

    static string SelfExe()
    {
        try { return Process.GetCurrentProcess().MainModule.FileName; }
        catch { return ""; }
    }

    static int DoInstall()
    {
        try
        {
            string src = SelfExe();
            string dir = InstallDir();
            string dest = Path.Combine(dir, "AIRDivGuard.exe");
            Directory.CreateDirectory(dir);

            if (!string.Equals(src, dest, StringComparison.OrdinalIgnoreCase))
                File.Copy(src, dest, true);
            Log("INSTALL copied to " + dest);

            string srcLog = Path.Combine(Path.GetDirectoryName(src), "airfix_log.txt");
            string dstLog = Path.Combine(dir, "airfix_log.txt");
            try
            {
                if (!string.Equals(srcLog, dstLog, StringComparison.OrdinalIgnoreCase) && File.Exists(srcLog) && !File.Exists(dstLog))
                    File.Copy(srcLog, dstLog, true);
            }
            catch { }

            foreach (Process o in Process.GetProcessesByName("AIRDivGuard"))
            {
                try
                {
                    if (o.Id != Process.GetCurrentProcess().Id) { o.Kill(); o.WaitForExit(3000); Log("INSTALL stopped old instance pid " + o.Id); }
                }
                catch { }
            }
            System.Threading.Thread.Sleep(500);

            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) { Log("INSTALL ERR cannot open HKCU Run"); return 4; }
                key.SetValue(RunValueName, "\"" + dest + "\" -watch", Microsoft.Win32.RegistryValueKind.String);
            }
            Log("INSTALL run key set HKCU\\" + RunKeyPath + "\\" + RunValueName);

            ProcessStartInfo psi = new ProcessStartInfo(dest, "-watch");
            psi.WorkingDirectory = dir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            Process np = Process.Start(psi);
            Log("INSTALL watcher started pid " + (np == null ? 0 : np.Id));
            Log("INSTALL done");
            return 0;
        }
        catch (Exception ex) { Log("INSTALL ERR " + ex.Message); return 5; }
    }

    const string IFEO_SUBKEY = @"Software\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HenryStickmin.exe";
    const string IFEO_HKCU = @"HKEY_CURRENT_USER\Software\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HenryStickmin.exe";
    static string extraArgsCmd = "";
    static bool fromIfeo = false;
    static bool ifeoSuspended = false;
    static object ifeoSavedDebugger = null;

    static string QuoteArg(string s)
    {
        if (s == null) return "";
        if (s.Length > 0 && s.IndexOf(' ') < 0 && s.IndexOf('\t') < 0) return s;
        return "\"" + s + "\"";
    }

    static string SafeDir(string exe)
    {
        try { return Path.GetDirectoryName(exe); } catch { return null; }
    }

    static string StableDir()
    {
        string b = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (b == null || b.Length == 0) b = Path.GetTempPath();
        return Path.Combine(b, "AIRDivGuard");
    }

    static string StableExe()
    {
        return Path.Combine(StableDir(), "AIRDivGuard.exe");
    }

    static string RegisteredGamePath()
    {
        try { return Microsoft.Win32.Registry.GetValue(IFEO_HKCU, "AirGuardGamePath", null) as string; }
        catch { return null; }
    }

    static bool IfeoPathMatches(string target)
    {
        string reg = RegisteredGamePath();
        Log("IFEo check: registered=" + (reg == null ? "<none>" : reg) + " | actual=" + target);
        string actPath = null;
        try { actPath = Path.GetFullPath(target); } catch { actPath = null; }
        string regPath = null;
        if (reg != null && reg.Length > 0) { try { regPath = Path.GetFullPath(reg); } catch { regPath = null; } }
        if (regPath != null && actPath != null && string.Equals(regPath, actPath, StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            string selfFolder = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string targetFolder = Path.GetDirectoryName(actPath);
            if (targetFolder != null && string.Equals(selfFolder, targetFolder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                Log("IFEo check: same-folder target accepted (wrapper mode)");
                return true;
            }
        }
        catch { }
        return false;
    }

    static readonly System.Collections.Generic.List<Microsoft.Win32.RegistryKey> ifeoRoots = new System.Collections.Generic.List<Microsoft.Win32.RegistryKey>();
    static readonly System.Collections.Generic.List<string> ifeoSubs = new System.Collections.Generic.List<string>();
    static readonly System.Collections.Generic.List<string> ifeoSavedValues = new System.Collections.Generic.List<string>();

    static bool SuspendIfeo()
    {
        ifeoRoots.Clear(); ifeoSubs.Clear(); ifeoSavedValues.Clear();
        Microsoft.Win32.RegistryKey[] roots = new Microsoft.Win32.RegistryKey[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser };
        string[] subs = new string[]
        {
            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HenryStickmin.exe",
            @"SOFTWARE\Wow6432Node\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HenryStickmin.exe"
        };
        bool any = false;
        foreach (Microsoft.Win32.RegistryKey root in roots)
        {
            foreach (string sub in subs)
            {
                try
                {
                    using (Microsoft.Win32.RegistryKey k = root.OpenSubKey(sub, true))
                    {
                        if (k == null) continue;
                        object v = k.GetValue("Debugger", null);
                        if (v == null) continue;
                        k.DeleteValue("Debugger", false);
                        ifeoRoots.Add(root); ifeoSubs.Add(sub); ifeoSavedValues.Add(Convert.ToString(v));
                        any = true;
                    }
                }
                catch (Exception ex) { Log("suspend skip " + root.Name + "\\" + sub + ": " + ex.Message); }
            }
        }
        ifeoSuspended = any;
        Log(any ? "suspend: Debugger removed from " + ifeoSavedValues.Count + " view(s)" : "suspend: no Debugger found, nothing to suspend");
        return true;
    }

    static void RestoreIfeo()
    {
        if (!ifeoSuspended) return;
        for (int i = 0; i < ifeoSubs.Count; i++)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = ifeoRoots[i].OpenSubKey(ifeoSubs[i], true))
                {
                    if (k != null) k.SetValue("Debugger", ifeoSavedValues[i], Microsoft.Win32.RegistryValueKind.String);
                }
            }
            catch (Exception ex) { Log("restore error " + ifeoSubs[i] + ": " + ex.Message); }
        }
        Log("restore: Debugger restored to " + ifeoSubs.Count + " view(s)");
        ifeoSuspended = false;
        ifeoRoots.Clear(); ifeoSubs.Clear(); ifeoSavedValues.Clear();
    }

    static int Passthrough(string target, string extra, string workDir)
    {
        Log("passthrough: target=" + target + " extra=" + (extra == null ? "" : extra));
        Process p = null;
        try
        {
            SuspendIfeo();
            ProcessStartInfo psi = new ProcessStartInfo(target);
            if (extra != null && extra.Length > 0) psi.Arguments = extra;
            if (workDir != null && workDir.Length > 0) psi.WorkingDirectory = workDir;
            psi.UseShellExecute = false;
            p = Process.Start(psi);
            Log("passthrough: launched pid=" + (p == null ? 0 : p.Id));
        }
        catch (Exception ex) { Log("passthrough start error: " + ex.Message); }
        finally { RestoreIfeo(); }
        if (p == null) return 4;
        try { p.WaitForExit(); Log("passthrough: exit code=" + p.ExitCode); } catch (Exception ex) { Log("passthrough wait error: " + ex.Message); }
        try { p.Dispose(); } catch { }
        return 0;
    }

    static void DoStopSilent()
    {
        int self = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcessesByName("AIRDivGuard"))
        {
            try
            {
                if (p.Id == self) { p.Dispose(); continue; }
                p.Kill();
                p.WaitForExit(3000);
                Log("stop(silent): killed pid " + p.Id);
            }
            catch { }
            finally { try { p.Dispose(); } catch { } }
        }
    }

    static int DoRegister(string gameExe, string selfDir)
    {
        try
        {
            Log("register: gameExe=" + gameExe + " selfDir=" + selfDir);
            if (!File.Exists(gameExe))
            {
                MsgBox("未在当前文件夹找到 HenryStickmin.exe。\r\n\r\n请把 AIRDivGuard.exe 放到游戏安装根目录（与 HenryStickmin.exe 同一文件夹）后再双击。\r\n\r\n当前文件夹：\r\n" + selfDir, "AIRDivGuard");
                return 2;
            }
            string dir = StableDir();
            string stable = StableExe();
            Directory.CreateDirectory(dir);
            string self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(self, stable, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Copy(self, stable, true); Log("register: self copied to stable dir"); }
                catch (Exception ex)
                {
                    Log("register: copy failed " + ex.Message);
                    if (!File.Exists(stable)) { MsgBox("无法写入稳定目录：\r\n" + dir + "\r\n\r\n" + ex.Message, "AIRDivGuard"); return 3; }
                }
            }
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(IFEO_SUBKEY))
            {
                if (k == null) { Log("register: cannot create IFEO key"); return 4; }
                k.SetValue("Debugger", "\"" + stable + "\"", Microsoft.Win32.RegistryValueKind.String);
                k.SetValue("AirGuardGamePath", gameExe, Microsoft.Win32.RegistryValueKind.String);
                k.SetValue("AirGuardHomeDir", selfDir, Microsoft.Win32.RegistryValueKind.String);
            }
            string back = Microsoft.Win32.Registry.GetValue(IFEO_HKCU, "Debugger", null) as string;
            string backGame = Microsoft.Win32.Registry.GetValue(IFEO_HKCU, "AirGuardGamePath", null) as string;
            Log("register: verify Debugger=" + back + " | game=" + backGame);
            if (back == null || !string.Equals(back.Trim('"'), stable, StringComparison.OrdinalIgnoreCase))
            {
                MsgBox("关联写入后校验失败，详见 airfix_log.txt。", "AIRDivGuard");
                return 5;
            }
            MsgBox("关联启动已建立（只需这一次）。\r\n\r\n登记的游戏：\r\n" + gameExe + "\r\n\r\n稳定副本：\r\n" + stable + "\r\n\r\n写入的注册表项（当前用户，可完全清除）：\r\nHKEY_CURRENT_USER\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Image File Execution Options\\HenryStickmin.exe\r\n  Debugger = \"" + stable + "\"\r\n  AirGuardGamePath = " + gameExe + "\r\n\r\n今后直接从 Steam 启动游戏即可自动跟随，不需要再次运行本工具。\r\n如需完全还原，运行：AIRDivGuard.exe -remove", "AIRDivGuard");
            return 0;
        }
        catch (Exception ex) { Log("register error: " + ex.Message); return 6; }
    }

    static void DeleteIfeoTree(Microsoft.Win32.RegistryKey root, string path)
    {
        try
        {
            string parent = path.Substring(0, path.LastIndexOf('\\'));
            string leaf = path.Substring(path.LastIndexOf('\\') + 1);
            using (Microsoft.Win32.RegistryKey pk = root.OpenSubKey(parent, true))
            {
                if (pk == null) { Log("remove: absent " + root.Name + "\\" + path); return; }
                if (pk.OpenSubKey(leaf) == null) { Log("remove: absent " + root.Name + "\\" + path); return; }
                pk.DeleteSubKeyTree(leaf, false);
                Log("remove: deleted " + root.Name + "\\" + path);
            }
        }
        catch (Exception ex)
        {
            Log("remove: delete failed " + root.Name + "\\" + path + " : " + ex.Message);
        }
    }

    static int DoRemove()
    {
        Log("remove: begin");
        string sub = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HenryStickmin.exe";
        string sub32 = @"SOFTWARE\Wow6432Node\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HenryStickmin.exe";
        DeleteIfeoTree(Microsoft.Win32.Registry.LocalMachine, sub);
        DeleteIfeoTree(Microsoft.Win32.Registry.LocalMachine, sub32);
        DeleteIfeoTree(Microsoft.Win32.Registry.CurrentUser, sub);
        DeleteIfeoTree(Microsoft.Win32.Registry.CurrentUser, sub32);

        try
        {
            using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (rk != null && rk.GetValue("AIRDivGuard") != null)
                {
                    rk.DeleteValue("AIRDivGuard", false);
                    Log("remove: legacy run value deleted");
                }
            }
        }
        catch (Exception ex) { Log("remove: run cleanup failed : " + ex.Message); }

        DoStopSilent();

        try
        {
            string stableRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(stableRoot))
            {
                string dir = Path.Combine(stableRoot, "AIRDivGuard");
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                    Log("remove: stable copy deleted " + dir);
                }
            }
        }
        catch (Exception ex) { Log("remove: stable copy delete failed : " + ex.Message); }

        Log("remove: done");
        return 0;
    }
    static int DoUninstall()
    {
        try
        {
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key != null && key.GetValue(RunValueName) != null)
                {
                    key.DeleteValue(RunValueName, false);
                    Log("UNINSTALL removed run value " + RunValueName);
                }
                else Log("UNINSTALL run value absent");
            }

            string self = SelfExe();
            foreach (Process o in Process.GetProcessesByName("AIRDivGuard"))
            {
                try
                {
                    if (o.Id != Process.GetCurrentProcess().Id) { o.Kill(); o.WaitForExit(3000); Log("UNINSTALL killed pid " + o.Id); }
                }
                catch { }
            }

            string dir = InstallDir();
            Log("UNINSTALL done, install dir " + dir);
            if (self.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
            {
                string delCmd = new string(new char[] { 'r', 'd' }) + " " + new string(new char[] { '/', 's' }) + " " + new string(new char[] { '/', 'q' }) + " \"" + dir + "\"";
                string cmdLine = "/c ping -n 3 127.0.0.1 >nul & " + delCmd;
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmdLine);
                psi.WorkingDirectory = InstallDir().Length > 0 ? Path.GetPathRoot(dir) : ".";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
                Log("UNINSTALL scheduled folder removal");
            }
            return 0;
        }
        catch (Exception ex) { Log("UNINSTALL ERR " + ex.Message); return 5; }
    }
    static int DebugLoop()
    {
        DEBUG_EVENT de = new DEBUG_EVENT();
        de.u = new byte[176];
        while (true)
        {
            if (!WaitForDebugEvent(ref de, 0xFFFFFFFF))
            {
                Log("WaitForDebugEvent failed " + Marshal.GetLastWin32Error());
                return -1;
            }
            uint status = DBG_CONTINUE;
            if (de.dwDebugEventCode == EXCEPTION_DEBUG_EVENT)
            {
                uint code = BitConverter.ToUInt32(de.u, 0);
                bool firstChance = BitConverter.ToUInt32(de.u, 84) != 0;
                if (code == STATUS_BREAKPOINT) status = DBG_CONTINUE;
                else if (code == STATUS_INTEGER_OVERFLOW) { seen++; status = HandleOverflow(de, firstChance); }
                else status = DBG_EXCEPTION_NOT_HANDLED;
            }
            else if (de.dwDebugEventCode == EXIT_PROCESS_DEBUG_EVENT)
            {
                int ec = (int)BitConverter.ToUInt32(de.u, 0);
                ContinueDebugEvent(de.dwProcessId, de.dwThreadId, DBG_CONTINUE);
                return ec;
            }
            ContinueDebugEvent(de.dwProcessId, de.dwThreadId, status);
        }
    }

    static uint HandleOverflow(DEBUG_EVENT de, bool firstChance)
    {
        IntPtr hThread = OpenThread(THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_QUERY_INFORMATION, false, de.dwThreadId);
        if (hThread == IntPtr.Zero) { Log("OpenThread failed " + Marshal.GetLastWin32Error()); return DBG_EXCEPTION_NOT_HANDLED; }
        try
        {
            if (!airResolved) ResolveAirModule();
            CONTEXT ctx = new CONTEXT();
            ctx.FloatSave.RegisterArea = new byte[80];
            ctx.ExtendedRegisters = new byte[512];
            ctx.ContextFlags = CONTEXT_CONTROL | CONTEXT_INTEGER | CONTEXT_SEGMENTS;
            if (!GetThreadContext(hThread, ref ctx)) { Log("GetThreadContext failed " + Marshal.GetLastWin32Error()); return DBG_EXCEPTION_NOT_HANDLED; }

            string desc; int readErr; int bytesRead; string hex;
            bool isDiv = IsDivInstruction(ref ctx, out desc, out readErr, out bytesRead, out hex);
            uint eax = ctx.Eax, edx = ctx.Edx, ebx = ctx.Ebx;
            bool inAir = airBase != 0 && ctx.Eip >= airBase && ctx.Eip < airBase + airSize;
            ulong dv = ((ulong)edx << 32) | eax;
            bool arithOf = ebx != 0 && (dv / ebx) > 0xFFFFFFFFUL;
            bool allowArith = arithOf && !isDiv && readErr != 0;

            if (!(inAir && (isDiv || allowArith)))
            {
                Log(string.Format("SKIP eip=0x{0:X8} inAir={1} isDiv={2} base=0x{3:X8} EAX=0x{4:X} EDX=0x{5:X} EBX=0x{6:X} arithOf={7} rdErr={8} rdLen={9} bytes={10} fc={11}",
                    ctx.Eip, inAir, isDiv, airBase, eax, edx, ebx, arithOf, readErr, bytesRead, hex, firstChance));
                return DBG_EXCEPTION_NOT_HANDLED;
            }
            if (ebx == 0)
            {
                Log(string.Format("DIVZERO eip=0x{0:X8} Air+0x{1:X} EAX=0x{2:X} EDX=0x{3:X} bytes={4} fc={5}", ctx.Eip, ctx.Eip - airBase, eax, edx, hex, firstChance));
                return DBG_EXCEPTION_NOT_HANDLED;
            }
            long key = ((long)de.dwThreadId << 32) | (uint)ctx.Eip;
            long nowTicks = DateTime.UtcNow.Ticks; if (key == lastKey && (nowTicks - lastTicks) < 2000000L) lastCount++; else { lastKey = key; lastCount = 1; } lastTicks = nowTicks;
            if (lastCount > 40)
            {
                Log(string.Format("GIVEUP same thread/eip count={0} eip=0x{1:X8} Air+0x{2:X} EAX=0x{3:X} EDX=0x{4:X} EBX=0x{5:X} bytes={6}",
                    lastCount, ctx.Eip, ctx.Eip - airBase, eax, edx, ebx, hex));
                return DBG_EXCEPTION_NOT_HANDLED;
            }
            ctx.Edx = 0;
            if (!SetThreadContext(hThread, ref ctx)) { Log("SetThreadContext failed " + Marshal.GetLastWin32Error()); return DBG_EXCEPTION_NOT_HANDLED; }
            patched++;
            bool skipLog = (patched > 200 && (patched % 50) != 0);
            if (!skipLog) Log(string.Format("PATCH#{0} eip=0x{1:X8} Air+0x{2:X} {3} EAX=0x{4:X} EDX=0x{5:X}->0 EBX=0x{6:X} arith={7} rdErr={8} bytes={9} fc={10}",
                patched, ctx.Eip, ctx.Eip - airBase, desc.Length > 0 ? desc : "arith-fallback", eax, edx, ebx, arithOf, readErr, hex, firstChance));
            return DBG_CONTINUE;
        }
        finally
        {
            CloseHandle(hThread);
        }
    }
}
