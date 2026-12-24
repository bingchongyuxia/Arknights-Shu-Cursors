using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

// Optional current-session guard. Never selects a scheme or intercepts mouse input.
internal static partial class Engine
{
    public static int Watch()
    {
        if (!GuardEnabled()) return 0;
        using (Mutex one = new Mutex(false, @"Local\ShuCursors.v11.Guard")) {
            try { if (!one.WaitOne(0)) return 0; } catch (AbandonedMutexException) {}
            try {
                using (TrayGuard context = new TrayGuard()) Application.Run(context);
                return 0;
            } finally { one.ReleaseMutex(); }
        }
    }

    sealed class TrayGuard : ApplicationContext
    {
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly ToolStripMenuItem status = new ToolStripMenuItem("正在读取指针…");
        readonly Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        readonly NotifyIcon tray = new NotifyIcon();
        Pack pack;
        Shape[] reference;
        bool checking;
        int corrections;

        public TrayGuard()
        {
            status.Enabled = false;
            menu.Items.Add(status);
            menu.Items.Add("立即检查尺寸", null, delegate { Check(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("本次退出，下次登录继续", null, delegate { Quit(); });
            menu.Items.Add("关闭守护和登录恢复", null, delegate {
                try {
                    Locked(delegate { if (GuardEnabled()) ConfigureAuto(false); });
                    Quit();
                } catch (Exception e) {
                    MessageBox.Show(e.Message,"黍的光标守护",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            });
            tray.Icon = icon ?? SystemIcons.Application;
            tray.ContextMenuStrip = menu;
            tray.Text = "黍的光标守护";
            tray.DoubleClick += delegate { Check(); };
            tray.Visible = true;
            timer.Tick += delegate { Check(); };
            timer.Interval = 350;
            timer.Start();
        }

        void ShowStatus(string message)
        {
            if (message == status.Text) return;
            status.Text = message;
            tray.Text = "黍的光标守护 · " + message;
        }

        void Quit()
        {
            timer.Stop();
            tray.Visible = false;
            ExitThread();
        }

        bool Mismatch()
        {
            for (int i=0; i<Ids.Length; ++i) if (!reference[i].Same(Live(i))) return true;
            return false;
        }

        void Check()
        {
            if (checking) return;
            checking = true;
            timer.Interval = 2000;
            try {
                if (!GuardEnabled()) { Quit(); return; }
                if (pack == null || !pack.Selected()) {
                    pack = SelectedPack();
                    reference = null;
                }
                if (pack == null) {
                    ShowStatus("当前是其他方案或自定义指针，已暂停");
                    return;
                }
                // Cache the file metadata. A healthy desktop needs no file reads or cursor writes.
                if (reference == null)
                    using (Set expected = new Set(pack,false)) reference = expected.Reference();
                if (Mismatch()) {
                    Locked(delegate {
                        if (!GuardEnabled() || !pack.Selected() || !Mismatch()) return;
                        using (Set fix = new Set(pack,false)) {
                            reference = fix.Reference();
                            if (fix.Install(pack,true,false,true)) corrections++;
                        }
                    });
                    if (!pack.Selected()) { pack=null; reference=null; return; }
                    if (Mismatch()) {
                        ShowStatus("等待 Windows 完成指针切换");
                        timer.Interval = 5000;
                        return;
                    }
                }
                ShowStatus((pack.Scheme.Contains("Paopao") ? "黍泡泡 " : "稻穗摇摇 ") +
                    pack.Size + " 像素 · 本次已修复 " + corrections + " 次");
            } catch {
                // A desktop transition or missing pack must not loop on failed work.
                pack = null;
                reference = null;
                ShowStatus("暂时无法检查，请确认光标文件完整");
                timer.Interval = 6000;
            } finally { checking = false; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                timer.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                if (icon != null) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
