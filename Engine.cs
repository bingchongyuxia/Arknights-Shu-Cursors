using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Xml;
using Microsoft.Win32;

// Per-user installer. The login entry is optional and never selects a theme.
internal static partial class Engine
{
    const string Cursors = @"Control Panel\Cursors";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string TaskName = "ShuCursors.AutoSize.v11";
    const string Relative = @"ShuCursors\v11";
    static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Relative);
    static readonly string Backup = Path.Combine(Root, "Before.xml");
    static readonly string OldCommand = "\"" + Path.Combine(Root, "ShuSize.exe") + "\" --login";
    static readonly string Helper = Path.Combine(Root, "ShuSize-1.1.1.exe");
    static readonly string Command = "\"" + Helper + "\" --login";
    static readonly string GuardCommand = "\"" + Helper + "\" --guard";
    static readonly string[] Roles =
        "Arrow Help AppStarting Wait Crosshair IBeam NWPen No SizeNS SizeWE SizeNWSE SizeNESW SizeAll UpArrow Hand Pin Person".Split(' ');
    static readonly int[] Ids = {
        32512,32651,32650,32514,32515,32513,32631,32648,32645,
        32644,32642,32643,32646,32516,32649,32671,32672
    };

    [StructLayout(LayoutKind.Sequential)]
    struct IconInfo { public int Icon, X, Y; public IntPtr Mask, Color; }
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo {
        public int Type, Width, Height, Stride;
        public ushort Planes, Bits;
        public IntPtr Data;
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode, ExactSpelling=true, SetLastError=true)]
    static extern IntPtr LoadImageW(IntPtr module, string file, int kind, int x, int y, int flags);
    [DllImport("user32.dll", SetLastError=true)]
    static extern IntPtr LoadCursorW(IntPtr instance, IntPtr id);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetSystemCursor(IntPtr cursor, int id);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
    [DllImport("user32.dll", SetLastError=true)] static extern bool GetIconInfo(IntPtr cursor, out IconInfo info);
    [DllImport("gdi32.dll", SetLastError=true)]
    static extern int GetObjectW(IntPtr obj, int size, out BitmapInfo bits);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SystemParametersInfoW(uint action, uint param, IntPtr value, uint flags);

    struct Shape {
        public int Width, Height, X, Y;
        public bool Same(Shape other) {
            return Width == other.Width && Height == other.Height && X == other.X && Y == other.Y;
        }
    }
    static Shape Measure(IntPtr h)
    {
        IconInfo info;
        if (h == IntPtr.Zero || !GetIconInfo(h, out info))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法读取当前指针。");
        try {
            BitmapInfo bm;
            bool mono = info.Color == IntPtr.Zero;
            if (GetObjectW(mono ? info.Mask : info.Color, Marshal.SizeOf(typeof(BitmapInfo)), out bm) == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "无法确认指针尺寸。");
            return new Shape { Width=bm.Width, Height=mono ? bm.Height/2 : bm.Height, X=info.X, Y=info.Y };
        } finally {
            if (info.Mask != IntPtr.Zero) DeleteObject(info.Mask);
            if (info.Color != IntPtr.Zero) DeleteObject(info.Color);
        }
    }
    static Shape Live(int i) { return Measure(LoadCursorW(IntPtr.Zero, new IntPtr(Ids[i]))); }
    public static int LiveWidth() { return Live(0).Width; }
    public static string Current()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Cursors))
            return k == null ? "" : (k.GetValue("") as string ?? "");
    }

    sealed class Pack
    {
        public readonly string Scheme, Source, Destination, Listing;
        public readonly int Size;
        public Pack(string theme, int size, string legacyFolder = null)
        {
            if ((theme != "Harvest" && theme != "Paopao") || (size != 32 && size != 48 && size != 64))
                throw new ArgumentException("请选择有效主题和尺寸。");
            Size = size;
            Scheme = "Shu - " + theme + " " + size + (legacyFolder == null ? " px" : "");
            Source = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Shu-" + theme, size.ToString());
            Destination = legacyFolder ?? Path.Combine(Root, theme, size.ToString());
            string prefix = Path.Combine(@"%LOCALAPPDATA%", Relative, theme, size.ToString());
            Listing = String.Join(",", Array.ConvertAll(Roles, r => Path.Combine(prefix, r + ".ani")));
        }
        public string FileAt(int i) { return Path.Combine(Destination, Roles[i] + ".ani"); }
        public bool Selected()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Cursors)) {
                if (k == null || k.GetValue("") as string != Scheme) return false;
                for (int i=0; i<Roles.Length; ++i)
                    if (!String.Equals(Environment.ExpandEnvironmentVariables(k.GetValue(Roles[i]) as string ?? ""),
                                       FileAt(i), StringComparison.OrdinalIgnoreCase))
                        return false;
                return true;
            }
        }
    }

    static IntPtr Load(string file, int side)
    {
        // LR_LOADFROMFILE only. LR_DEFAULTSIZE would silently rescale the image.
        IntPtr h = LoadImageW(IntPtr.Zero, file, 2, side, side, 0x10);
        if (h == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法加载光标，请完整解压安装包。\n" + file);
        return h;
    }

    sealed class Set : IDisposable
    {
        readonly IntPtr[] handles = new IntPtr[Roles.Length];
        readonly Shape[] expected = new Shape[Roles.Length];
        public Set(Pack p, bool source)
        {
            try {
                for (int i=0; i<Roles.Length; ++i) {
                    string path = source ? Path.Combine(p.Source, Roles[i]+".ani") : p.FileAt(i);
                    // Verify native dimensions before requesting a specific size.
                    handles[i] = Load(path, 0);
                    Shape s = expected[i] = Measure(handles[i]);
                    if (s.Width != p.Size || s.Height != p.Size || (uint)s.X >= p.Size || (uint)s.Y >= p.Size)
                        throw new InvalidDataException(Roles[i] + " 的尺寸或点击位置异常，请重新解压。");
                    if (!source) {
                        DestroyCursor(handles[i]);
                        handles[i] = IntPtr.Zero;
                        handles[i] = Load(path, p.Size);
                        if (!s.Same(Measure(handles[i]))) throw new InvalidDataException("光标加载后尺寸异常。");
                    }
                }
            } catch { Dispose(); throw; }
        }
        public Shape[] Reference() { return (Shape[])expected.Clone(); }
        public bool Install(Pack p, bool login, bool force, bool guard = false)
        {
            for (int i=0; i<Roles.Length; ++i) {
                if (!force && expected[i].Same(Live(i))) continue;
                if (login && (!(guard ? GuardEnabled() : OnceEnabled()) || !p.Selected())) return false;
                if (!SetSystemCursor(handles[i], Ids[i]))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "未能应用 " + Roles[i] + "。");
                handles[i] = IntPtr.Zero; // SetSystemCursor takes ownership.
            }
            Thread.Sleep(200);
            for (int i=0; i<Roles.Length; ++i)
                if (!expected[i].Same(Live(i))) return false;
            return true;
        }
        public void Dispose()
        {
            foreach (IntPtr h in handles) if (h != IntPtr.Zero) DestroyCursor(h);
        }
    }

    public static void Validate(string theme, int size)
    {
        using (new Set(new Pack(theme, size), true)) {}
    }

    static void EnsureDirectory(string path)
    {
        Directory.CreateDirectory(path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("安装目录被重定向，请检查路径。\n" + path);
    }
    static void CopyNew(string source, string target)
    {
        if (!File.Exists(target)) File.Copy(source, target, false);
        if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0 ||
            !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(source), File.ReadAllBytes(target)))
            throw new IOException("目标文件与安装包不一致，已停止以保留原文件。\n" + target);
    }

    // The list is fixed. No key names, commands or registry locations come from XML.
    static readonly string[] Values = Array.ConvertAll(
        ("|Scheme Source|CursorBaseSize|" + String.Join("|", Roles)).Split('|'), s => s);
    const RegistryValueOptions Raw = RegistryValueOptions.DoNotExpandEnvironmentNames;
    static XmlDocument Snapshot(RegistryKey k)
    {
        XmlDocument doc = new XmlDocument();
        XmlElement root = doc.CreateElement("ShuV11");
        doc.AppendChild(root);
        for (int i=0; i<Values.Length; ++i) {
            string name = Values[i];
            XmlElement entry = doc.CreateElement("item");
            root.AppendChild(entry);
            entry.SetAttribute("name", name);
            object val = k.GetValue(name, null, Raw);
            if (val != null) {
                RegistryValueKind kind = k.GetValueKind(name);
                if (kind != RegistryValueKind.String && kind != RegistryValueKind.ExpandString &&
                    kind != RegistryValueKind.DWord) throw new InvalidDataException("原方案包含不支持的注册表值。");
                entry.SetAttribute("kind", kind.ToString());
                entry.InnerText = val.ToString();
            }
            if (i >= 3) entry.SetAttribute("width", Live(i-3).Width.ToString());
        }
        return doc;
    }
    static XmlDocument ReadBackup()
    {
        if (!File.Exists(Backup)) throw new IOException("还没有安装前的备份。");
        XmlDocument doc = new XmlDocument();
        doc.XmlResolver = null;
        using (XmlReader r = XmlReader.Create(Backup, new XmlReaderSettings {
            DtdProcessing=DtdProcessing.Prohibit, MaxCharactersInDocument=131072, XmlResolver=null }))
            doc.Load(r);
        XmlElement root=doc.DocumentElement;
        if (root.Name != "ShuV11" || root.ChildNodes.Count != Values.Length)
            throw new InvalidDataException("原方案备份不完整。");
        for (int i=0; i<Values.Length; ++i) {
            XmlElement e = root.ChildNodes[i] as XmlElement;
            if (e == null || e.GetAttribute("name") != Values[i])
                throw new InvalidDataException("原方案备份格式有误。");
            string kind = e.GetAttribute("kind");
            if (kind=="DWord") Int32.Parse(e.InnerText);
            else if (kind!="" && kind!="String" && kind!="ExpandString")
                throw new InvalidDataException("原方案备份类型有误。");
            if (i>=3 && (uint)(Int32.Parse(e.GetAttribute("width"))-1) >= 1024)
                throw new InvalidDataException("原方案备份尺寸有误。");
        }
        return doc;
    }
    static void SaveFirst(XmlDocument before)
    {
        if (!File.Exists(Backup)) {
            string tmp = Backup + "." + Guid.NewGuid().ToString("N");
            try {
                using (FileStream s = File.Open(tmp, FileMode.CreateNew, FileAccess.Write)) before.Save(s);
                File.Move(tmp, Backup);
            } finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        ReadBackup();
    }
    static void WriteOriginal(RegistryKey k, XmlDocument state)
    {
        for (int i=0; i<Values.Length; ++i) {
            XmlElement e = (XmlElement)state.DocumentElement.ChildNodes[i];
            string kind = e.GetAttribute("kind");
            if (kind=="") k.DeleteValue(Values[i], false);
            else if (kind=="DWord") k.SetValue(Values[i], Int32.Parse(e.InnerText), RegistryValueKind.DWord);
            else k.SetValue(Values[i], e.InnerText, kind=="String" ? RegistryValueKind.String : RegistryValueKind.ExpandString);
        }
    }
    static void Reset(RegistryKey k, XmlDocument state)
    {
        WriteOriginal(k,state);
        if (!SystemParametersInfoW(0x57, 0, IntPtr.Zero, 2))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows 未能重新加载原指针。");
        // Windows may also resize previously installed custom animations.
        for (int i=0; i<Roles.Length; ++i) {
            string file = k.GetValue(Roles[i]) as string;
            if (String.IsNullOrEmpty(file) || !File.Exists(file) ||
                !String.Equals(Path.GetExtension(file), ".ani", StringComparison.OrdinalIgnoreCase)) continue;
            int side = Int32.Parse(((XmlElement)state.DocumentElement.ChildNodes[i+3]).GetAttribute("width"));
            IntPtr h = Load(file,side);
            if (!SetSystemCursor(h,Ids[i])) {
                DestroyCursor(h);
                throw new InvalidOperationException("无法恢复原指针 " + Roles[i] + "。");
            }
        }
    }

    static object StartupValue()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Run))
            return k == null ? null : k.GetValue(TaskName, null, Raw);
    }
    static bool Ours(object value)
    {
        return Command.Equals(value) || GuardCommand.Equals(value) || OldCommand.Equals(value);
    }
    public static bool AutoEnabled() { return Ours(StartupValue()); }
    public static bool GuardEnabled() { return GuardCommand.Equals(StartupValue()); }
    static bool OnceEnabled() { return Command.Equals(StartupValue()); }
    static void WriteStartup(string command)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Run)) {
            if (command != null) k.SetValue(TaskName, command, RegistryValueKind.String);
            else k.DeleteValue(TaskName, false);
        }
    }
    static void ConfigureAuto(bool enabled, bool guard = false)
    {
        object prior = StartupValue();
        if (prior != null && !Ours(prior)) {
            if (enabled) throw new InvalidOperationException("同名登录项已被占用，已保留原设置。");
            return;
        }
        string next = guard ? GuardCommand : (enabled ? Command : null);
        if (!Object.Equals(prior,next)) WriteStartup(next);
        if (!guard) return;
        try {
            using (System.Diagnostics.Process proc = System.Diagnostics.Process.Start(
                       new System.Diagnostics.ProcessStartInfo(Helper,"--guard") {
                           WorkingDirectory=Root, UseShellExecute=false })) {
                if (proc == null) throw new InvalidOperationException("未能启动守护程序。");
            }
        } catch {
            WriteStartup(prior as string);
            throw;
        }
    }

    // Serialize short operations across copies of the two single packs and the bundle.
    static void Locked(Action action)
    {
        using (Mutex gate = new Mutex(false, @"Local\ShuCursors.v11.Change")) {
            try {
                if (!gate.WaitOne(2500)) throw new InvalidOperationException("另一个安装窗口正在应用光标，请稍后再试。");
            } catch (AbandonedMutexException) {}
            try { action(); } finally { gate.ReleaseMutex(); }
        }
    }
    public static void Apply(string theme, int size, bool auto, bool guard)
    {
        auto = auto || guard;
        Validate(theme,size);
        Pack p = new Pack(theme,size);
        Locked(delegate {
            EnsureDirectory(Path.GetDirectoryName(Root));
            EnsureDirectory(Root);
            EnsureDirectory(Path.GetDirectoryName(p.Destination));
            EnsureDirectory(p.Destination);
            for (int i=0; i<Roles.Length; ++i) CopyNew(Path.Combine(p.Source,Roles[i]+".ani"),p.FileAt(i));
            if (auto) CopyNew(Assembly.GetExecutingAssembly().Location,Helper);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Cursors))
            using (RegistryKey schemes = k.CreateSubKey("Schemes")) {
                object old = schemes.GetValue(p.Scheme,null,Raw);
                if (old != null && !p.Listing.Equals(old)) throw new InvalidOperationException("同名方案已存在，已保留原方案。");
                XmlDocument before = Snapshot(k);
                SaveFirst(before);
                try {
                    if (old == null) schemes.SetValue(p.Scheme,p.Listing,RegistryValueKind.ExpandString);
                    for (int i=0; i<Roles.Length; ++i) k.SetValue(Roles[i],p.FileAt(i),RegistryValueKind.String);
                    k.SetValue("Scheme Source",1,RegistryValueKind.DWord);
                    k.SetValue("",p.Scheme,RegistryValueKind.String);
                    if (!SystemParametersInfoW(0x57,0,IntPtr.Zero,2))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "系统未能刷新指针。");
                    bool ok=false;
                    for (int attempt=0; attempt<3 && !ok; ++attempt)
                        using (Set set = new Set(p,false)) ok=set.Install(p,false,true);
                    if (!ok || !p.Selected()) throw new InvalidOperationException("系统未保持所选尺寸，请关闭鼠标属性窗口后重试。");
                    ConfigureAuto(auto, guard);
                } catch {
                    if (old == null) schemes.DeleteValue(p.Scheme,false);
                    Reset(k,before);
                    throw;
                }
            }
        });
    }
    public static void Restore()
    {
        Locked(delegate {
            XmlDocument original = ReadBackup();
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Cursors)) {
                XmlDocument before=Snapshot(k);
                try { Reset(k,original); ConfigureAuto(false); }
                catch { Reset(k,before); throw; }
            }
        });
    }
    static Pack SelectedPack()
    {
        string current = Current();
        if (!current.StartsWith("Shu - ",StringComparison.Ordinal)) return null;
        foreach (string theme in new string[] {"Harvest","Paopao"})
            foreach (int size in new int[] {32,48,64}) {
                string name = "Shu - " + theme + " " + size;
                if (current == name + " px") {
                    Pack p = new Pack(theme,size);
                    return p.Selected() ? p : null;
                }
                if (current != name) continue;
                // The original per-user and system INF schemes use different layouts.
                string side = size.ToString();
                string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Cursors", (theme=="Paopao" ? "ShuPP" : "Shu") + side);
                string system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "Cursors", theme=="Paopao" ? "ShuPP"+side : Path.Combine("ShuHarvest",side));
                foreach (string folder in new string[] {local,system}) {
                    Pack p = new Pack(theme,size,folder);
                    if (p.Selected()) return p;
                }
            }
        return null;
    }
    public static int Login()
    {
        bool ok = false;
        foreach (int delay in new int[] {0,8000,22000}) {
            if (delay > 0) Thread.Sleep(delay);
            try {
                bool stop = false;
                Locked(delegate {
                    if (!OnceEnabled()) { stop=true; return; }
                    Pack p=SelectedPack();
                    if (p==null) { stop=true; return; }
                    using (Set set=new Set(p,false)) ok=set.Install(p,true,delay==0 || !ok);
                });
                if (stop) return 0;
            } catch { ok=false; }
        }
        return ok ? 0 : 1;
    }
}
