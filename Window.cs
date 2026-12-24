using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class ShuWindow : Form
{
    static readonly Color Paper = Color.FromArgb(253, 251, 243);
    static readonly Color Ink = Color.FromArgb(28, 67, 58);
    static readonly Color Pine = Color.FromArgb(24, 105, 85);
    static readonly Color Sage = Color.FromArgb(218, 234, 218);
    static readonly Color Muted = Color.FromArgb(88, 111, 98);
    static readonly Color Gold = Color.FromArgb(186, 137, 49);
    static readonly string[] Roles = { "Arrow", "Hand", "Wait" };
    static readonly string[] RoleLabels = { "常规", "链接", "忙碌" };
    const int W = 704, H = 438;
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly List<string> themes = new List<string>();
    readonly List<Choice> options = new List<Choice>();
    readonly Timer timer = new Timer();
    readonly Stopwatch watch = new Stopwatch();
    readonly CheckBox login = new CheckBox();
    readonly CheckBox guard = new CheckBox();
    readonly Choice apply;
    readonly float scale;
    readonly Font normal, heading, smaller, bold;
    string theme, status = "";
    int size = 48, role, frame;
    Animation anim;
    bool working, optionsEdited;

    int Px(int n) { return (int)Math.Round(n * scale); }
    Rectangle R(int x, int y, int w, int h) { return new Rectangle(Px(x), Px(y), Px(w), Px(h)); }
    static string NameOf(string id) { return id == "Harvest" ? "稻穗摇摇" : "黍泡泡"; }
    string FileOf(string id, int pixels, int action) {
        return Path.Combine(root, "Shu-" + id, pixels.ToString(), Roles[action] + ".ani");
    }

    public ShuWindow()
    {
        Text = "黍的动态光标";
        ShowIcon = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Paper;
        DoubleBuffered = true;
        Size area = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            scale = Math.Min(g.DpiX / 96f, Math.Min((area.Width-26f)/W, (area.Height-74f)/H));
        ClientSize = new Size(Px(W), Px(H));
        normal = Face(15, false);
        bold = Face(15, true);
        smaller = Face(13, false);
        heading = Face(26, true);
        foreach (string id in new[] { "Harvest", "Paopao" })
            if (Directory.Exists(Path.Combine(root, "Shu-" + id))) themes.Add(id);
        theme = themes.Count == 0 ? "" : themes[0];
        try {
            string current = Engine.Current() ?? "";
            foreach (string id in themes) {
                if (current.IndexOf(id, StringComparison.OrdinalIgnoreCase) < 0) continue;
                theme = id;
                foreach (int n in new[] { 32, 48, 64 })
                    if (current.EndsWith(n.ToString()) || current.EndsWith(n+" px", StringComparison.OrdinalIgnoreCase)) size = n;
            }
        } catch { /* Keep the first available theme if Windows cannot report a selection. */ }

        int j = 0;
        foreach (string id in themes) {
            string t = id;
            Add(NameOf(t), R(306 + 188*j++,103, themes.Count == 1 ? 366 : 178,41),
                delegate { theme=t; Preview(); }, delegate { return theme == t; });
        }
        for (int i=0; i<3; i++) {
            int n = 32 + 16*i;
            Choice c = Add(n.ToString(), R(306+125*i,190,116,41),
                delegate { size=n; Preview(); }, delegate { return size == n; });
            c.AccessibleName = n+" 像素";
        }
        AddOption(login,307,"登录时恢复尺寸");
        AddOption(guard,495,"后台守护尺寸");
        login.CheckedChanged += delegate {
            if (!login.Checked) guard.Checked = false;
            optionsEdited = true;
            Invalidate(R(306,279,368,37));
        };
        guard.CheckedChanged += delegate {
            if (guard.Checked) login.Checked = true;
            optionsEdited = true;
            Invalidate(R(306,279,368,37));
        };
        ReadOptions();
        // The tray menu may have disabled the guard while this window was open.
        Activated += delegate {
            if (!working && !optionsEdited) ReadOptions();
        };
        apply = Add("应用光标", R(306,331,227,47), delegate { Run(false); }, null);
        apply.Primary = true;
        Add("还原设置", R(545,331,127,47), delegate { Run(true); }, null);
        for (int i=0; i<3; ++i) {
            int k = i;
            Choice c = Add(RoleLabels[i], R(21+80*i,369,72,37),
                delegate { role=k; Preview(); }, delegate { return role == k; });
            c.AccessibleName = "预览"+RoleLabels[i]+"指针";
        }
        ReadStatus();
        timer.Interval = 30;
        timer.Tick += delegate {
            if (anim == null || WindowState == FormWindowState.Minimized) return;
            int next = anim.FrameAt(watch.ElapsedMilliseconds);
            if (frame == next) return;
            frame = next;
            Invalidate(R(20,51,235,307));
        };
        Preview();
    }

    Font Face(float px, bool strong) {
        return new Font("Microsoft YaHei UI", px*scale, strong ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }
    void AddOption(CheckBox box, int x, string text)
    {
        box.Bounds = R(x,254,177,27);
        box.Text = text;
        box.Font = normal;
        box.ForeColor = Ink;
        box.BackColor = Paper;
        Controls.Add(box);
    }
    void ReadOptions()
    {
        try {
            bool enabled = Engine.GuardEnabled();
            login.Checked = enabled || Engine.AutoEnabled();
            guard.Checked = enabled;
        } catch { /* Leave both options off on first launch. */ }
        optionsEdited = false;
    }
    Choice Add(string label, Rectangle bounds, Action click, Func<bool> selected)
    {
        Choice c = new Choice { Bounds=bounds, Font=bold, Text=label, Active=selected,
                                 BackColor=bounds.Left<Px(274) ? Sage : Paper };
        c.Click += delegate { click(); };
        Controls.Add(c);
        options.Add(c);
        return c;
    }
    void Preview()
    {
        timer.Stop();
        if (anim != null) { anim.Dispose(); anim = null; }
        try {
            if (theme != "") anim = new Animation(FileOf(theme,size,role),size);
        } catch (Exception) { anim = null; }
        frame = 0;
        watch.Restart();
        if (anim != null) timer.Start();
        apply.Enabled = anim != null && !working;
        Invalidate(true);
    }
    void ReadStatus()
    {
        try {
            int n = Engine.LiveWidth();
            status = n > 0 ? "当前系统箭头   "+n+" 像素" : "暂时无法读取当前指针尺寸";
        } catch { status = "暂时无法读取当前指针尺寸"; }
    }
    void Run(bool undo)
    {
        if (working) return;
        if (undo && MessageBox.Show(this,
            "将恢复首次使用本工具前的指针设置，并关闭登录恢复和后台守护。继续吗？",
            "还原设置", MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        working = true;
        timer.Stop();
        Enabled = false;
        status = undo ? "正在还原指针设置…" : "正在应用 17 种指针…";
        Refresh();
        try {
            if (undo) Engine.Restore();
            else Engine.Apply(theme, size, login.Checked, guard.Checked);
            ReadOptions();
            ReadStatus();
            status = (undo ? "已还原" : "已应用"+NameOf(theme)) + "   ·   " + status;
        } catch (Exception ex) {
            Enabled = true;
            ReadStatus();
            MessageBox.Show(this,ex.Message, undo ? "还原未完成" : "应用未完成",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        } finally {
            Enabled = true;
            working = false;
            if (anim != null) timer.Start();
            Invalidate(true);
        }
    }

    static void Label(Graphics g, string s, Font f, Rectangle r, Color color, bool center)
    {
        TextRenderer.DrawText(g,s,f,r,color,TextFormatFlags.VerticalCenter |
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        GraphicsState state = g.Save();
        g.ScaleTransform(scale,scale);
        Scene(g);
        g.Restore(state);
        Label(g,"黍的动态光标",heading,R(305,20,278,42),Ink,false);
        Label(g,"v1.1.1",smaller,R(610,27,62,28),Muted,true);
        Label(g,"选择主题",bold,R(306,74,366,22),Ink,false);
        if (themes.Count == 0) Label(g,"请将安装包完整解压后再打开",normal,R(306,103,366,41),Ink,false);
        Label(g,"指针大小",bold,R(306,161,72,22),Ink,false);
        Label(g,"像素",smaller,R(382,162,54,22),Muted,false);
        string hint = guard.Checked ? "应用后持续校正尺寸，随登录启动。可在托盘退出或停用。" :
            login.Checked ? "每次登录后检查指针尺寸，完成后自动退出。" :
            "可选登录时短暂复查，或开启后台守护持续校正。";
        Label(g,hint,smaller,R(307,284,366,24),Muted,false);
        Label(g,status,smaller,R(306,393,366,26),Pine,true);
        Label(g,"动态预览",bold,R(0,18,274,30),Ink,true);
        if (anim == null) {
            Label(g,"未找到可用的动画",normal,R(0,126,274,48),Ink,true);
            Label(g,"请完整解压安装包",smaller,R(0,170,274,26),Muted,true);
            return;
        }
        Bitmap image = anim.Frames[frame];
        int edge = Px(162);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(image,new Rectangle(Px(137)-edge/2,Px(161)-edge/2,edge,edge),
                    0,0,size,size,GraphicsUnit.Pixel);
        g.DrawImageUnscaled(image, Px(86)-size/2,Px(318)-size/2);
        Label(g,"原尺寸  "+size+" px",normal,R(130,299,138,38),Ink,false);
    }
    // Layered paddy fields and gently bowed rice panicles frame the animated cursor.
    static void Scene(Graphics g)
    {
        g.SetClip(new Rectangle(0,0,274,H),CombineMode.Intersect);
        using (Brush b = new LinearGradientBrush(new Point(0,-1),new Point(0,H+1),
                    Color.FromArgb(234,240,217),Sage)) g.FillRectangle(b,0,0,274,H);
        using (Brush b = new SolidBrush(Sage)) g.FillRectangle(b,0,300,274,H-300);
        using (Brush b = new SolidBrush(Color.FromArgb(255,249,225))) g.FillEllipse(b,38,62,198,198);
        using (Pen p = new Pen(Color.FromArgb(184,173,114),1)) {
            g.DrawArc(p,31,55,212,212,202,132);
            g.DrawLine(p,62,33,89,33);
            g.DrawLine(p,185,33,212,33);
        }
        using (Brush b = new SolidBrush(Color.FromArgb(192,218,195)))
            g.FillClosedCurve(b,new Point[]{new Point(-80,230),new Point(80,240),new Point(215,280),
                             new Point(346,310),new Point(169,315),new Point(-70,291)});
        using (Brush b=new SolidBrush(Sage))
            g.FillClosedCurve(b,new Point[]{new Point(360,214),new Point(229,218),new Point(30,272),
                             new Point(-94,284),new Point(70,330),new Point(350,340)});
        Rice(g,5,306,1);
        Rice(g,277,271,-1);
    }
    static void Rice(Graphics g,int x,int y,int sign)
    {
        GraphicsState saved=g.Save();
        g.TranslateTransform(x,y);
        g.ScaleTransform(sign,1);
        using (Pen stalk=new Pen(Gold,1.65f))
        using (Brush grain=new SolidBrush(Color.FromArgb(214,163,63)))
        using (Brush leaf=new SolidBrush(Color.FromArgb(107,156,121))) {
            g.DrawBezier(stalk,-3,0,26,-67,-4,-159,51,-97);
            g.FillClosedCurve(leaf,new Point[]{new Point(10,-40),new Point(16,-62),new Point(40,-75),new Point(22,-59)});
            g.FillClosedCurve(leaf,new Point[]{new Point(8,-46),new Point(-12,-71),new Point(-6,-69),new Point(8,-57)});
            for (int k=0;k<7;k++) {
                int a=12+6*k, b=-114+(k-2)*(k-2);
                g.FillEllipse(grain,a,b,5,10);
                if (k<6) g.FillEllipse(grain,a+2,b-9,8,5);
            }
        }
        g.Restore(saved);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            timer.Dispose();
            if (anim != null) anim.Dispose();
            foreach (Font f in new[] {normal, heading, smaller, bold}) if (f != null) f.Dispose();
        }
        base.Dispose(disposing);
    }
    sealed class Choice : Button
    {
        public Func<bool> Active;
        public bool Primary;
        bool hover;
        public Choice() { DoubleBuffered=true; FlatStyle=FlatStyle.Flat; }
        protected override void OnMouseEnter(EventArgs e) { hover=true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover=false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            bool selected=Active!=null && Active();
            Color fill=Primary || selected ? Pine : hover ? Color.FromArgb(231,240,222) : Paper;
            if (!Enabled) fill=Sage;
            if (Enabled && hover && (Primary||selected)) fill=Ink;
            Color text=Enabled && (Primary||selected) ? Color.White : Ink;
            int d=Height/2, w=Width-2, h=Height-2;
            using (GraphicsPath path = new GraphicsPath())
            using (Brush bg = new SolidBrush(fill))
            using (Pen p = new Pen(Primary||selected||hover ? Pine : Color.FromArgb(170,192,173),1)) {
                path.AddArc(1,1,d,d,180,90); path.AddArc(w-d,1,d,d,270,90);
                path.AddArc(w-d,h-d,d,d,0,90); path.AddArc(1,h-d,d,d,90,90);
                path.CloseFigure();
                g.FillPath(bg,path); g.DrawPath(p,path);
            }
            Label(g,Text,Font,ClientRectangle,text,true);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-5),text,fill);
        }
    }

    // This reader accepts the packs' single-image 32-bit DIB cursors.
    // Respect the ANI sequence and timing, including repeated still frames.
    sealed class Animation : IDisposable
    {
        public readonly List<Bitmap> Frames = new List<Bitmap>();
        int[] steps, until;
        static int Int(byte[] b,int at) { return BitConverter.ToInt32(b,at); }
        static string Tag(byte[] b,int at) { return System.Text.Encoding.ASCII.GetString(b,at,4); }
        public Animation(string path,int n)
        {
            try {
                if (new FileInfo(path).Length > 4194304) throw new InvalidDataException();
                byte[] b = File.ReadAllBytes(path);
                if (Tag(b,0)!="RIFF" || Tag(b,8)!="ACON") throw new InvalidDataException();
                int count=0, delay=0, seq=-1, rate=-1;
                for (int p=12; p<=b.Length-8;) {
                    string tag=Tag(b,p);
                    int len=Int(b,p+4); p+=8;
                    if (len<0 || len>b.Length-p) throw new InvalidDataException();
                    if (tag=="anih") { count=Int(b,p+8); delay=Int(b,p+28); }
                    if (tag=="seq ") seq=p;
                    if (tag=="rate") rate=p;
                    if (tag=="LIST" && Tag(b,p)=="fram") {
                        for (int q=p+4; q<=p+len-8;) {
                            int m=Int(b,q+4);
                            if (m<62+n*n*4 || m>p+len-q-8 || Tag(b,q)!="icon" ||
                                b[q+14]!=n || b[q+15]!=n || Int(b,q+26)!=22)
                                throw new InvalidDataException();
                            Bitmap bmp=new Bitmap(n,n,PixelFormat.Format32bppArgb);
                            Frames.Add(bmp);
                            BitmapData bits=bmp.LockBits(new Rectangle(0,0,n,n),ImageLockMode.WriteOnly,
                                                        PixelFormat.Format32bppArgb);
                            try {
                                for (int y=0;y<n;++y)
                                    Marshal.Copy(b,q+70+4*n*(n-1-y),IntPtr.Add(bits.Scan0,y*bits.Stride),4*n);
                            } finally { bmp.UnlockBits(bits); }
                            q+=8+m+(m&1);
                        }
                    }
                    p+=len+(len&1);
                }
                if (count<1 || count>4096) throw new InvalidDataException();
                steps=new int[count];
                until=new int[count];
                int total=0;
                for (int i=0;i<count;i++) {
                    int ticks=rate<0 ? delay : Int(b,rate+4*i);
                    steps[i]=seq<0 ? i : Int(b,seq+4*i);
                    if (ticks<1 || ticks>3600 || steps[i]<0 || steps[i]>=Frames.Count)
                        throw new InvalidDataException();
                    until[i]=(total+=ticks);
                }
            } catch { Dispose(); throw; }
        }
        public int FrameAt(long ms) {
            int tick=(int)((ms*60/1000)%until[until.Length-1]);
            int i=0;
            while (tick>=until[i]) ++i;
            return steps[i];
        }
        public void Dispose() { foreach (Bitmap b in Frames) b.Dispose(); Frames.Clear(); }
    }
}
