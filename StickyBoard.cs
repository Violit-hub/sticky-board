using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace StickyBoard
{
    internal static class Native
    {
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    }

    internal sealed class TaskItem
    {
        public string Text;
        public bool Done;
        public TaskItem(string text, bool done) { Text = text; Done = done; }
        public override string ToString() { return Text; }
    }

    internal sealed class BoardForm : Form
    {
        internal static float S = 1f;

        const int WM_NCHITTEST = 0x84;
        const int WM_HOTKEY = 0x312;
        const int WM_NCLBUTTONDOWN = 0xA1;
        const int WM_SYSCOMMAND = 0x112;
        const int SC_MINIMIZE = 0xF020;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int HTCAPTION = 2;
        const int HTCLIENT = 1;
        const int EM_SETCUEBANNER = 0x1501;
        const uint MOD_ALT = 0x1;
        const uint MOD_CONTROL = 0x2;
        const int HOTKEY_ID = 1;

        static readonly Color CBg = Color.FromArgb(26, 26, 31);
        static readonly Color CHeader = Color.FromArgb(36, 36, 44);
        static readonly Color CText = Color.FromArgb(233, 233, 239);
        static readonly Color CDim = Color.FromArgb(124, 124, 138);
        static readonly Color CAccent = Color.FromArgb(124, 160, 245);
        static readonly Color CLine = Color.FromArgb(54, 54, 64);
        static readonly Color CInput = Color.FromArgb(36, 36, 43);
        static readonly Color CSel = Color.FromArgb(46, 46, 58);

        Panel body;
        Panel header;
        Panel inputWrap;
        Label titleLbl;
        Label btnPin;
        Label btnGear;
        Label btnMin;
        Label btnClose;
        ListBox list;
        Label emptyHint;
        TextBox input;
        NotifyIcon tray;
        ContextMenuStrip menu;
        ToolStripMenuItem miTop;
        ToolStripMenuItem miStartup;
        Timer saveTimer;
        Timer testTimer;

        Font fontText;
        Font fontStrike;
        Font fontTitle;
        Font fontGlyph;
        Font fontIcon;
        Font fontSmall;

        string tasksFile;
        string settingsFile;
        bool topMost = true;
        float opacity = 1f;
        bool exiting = false;

        public BoardForm(bool selfTest, bool seedDemo)
        {
            string dir = ResolveDataDir();
            tasksFile = Path.Combine(dir, "tasks.txt");
            settingsFile = Path.Combine(dir, "settings.ini");

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = CBg;
            Padding = new Padding(4);
            MinimumSize = new Size((int)(248 * S), (int)(200 * S));
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = "便签";

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            fontText = new Font("Microsoft YaHei UI", 10f * S);
            fontStrike = new Font("Microsoft YaHei UI", 10f * S, FontStyle.Strikeout);
            fontTitle = new Font("Microsoft YaHei UI", 9f * S, FontStyle.Bold);
            fontGlyph = new Font("Segoe MDL2 Assets", 10f * S);
            fontIcon = new Font("Segoe MDL2 Assets", 7.5f * S, FontStyle.Bold);
            fontSmall = new Font("Microsoft YaHei UI", 8.5f * S);

            saveTimer = new Timer();
            saveTimer.Interval = 900;
            saveTimer.Tick += delegate { saveTimer.Stop(); SaveSettings(); };

            BuildUi();
            BuildMenu();
            LoadSettings();
            LoadTasks();

            if (selfTest && seedDemo && list.Items.Count == 0)
            {
                list.Items.Add(new TaskItem("把窗口拖到顺手的位置", false));
                list.Items.Add(new TaskItem("点左边的方框标记完成", false));
                list.Items.Add(new TaskItem("按 Ctrl+Alt+N 隐藏 / 显示", true));
            }

            BuildTray();
            UpdateTitle();
            Opacity = opacity;
            TopMost = topMost;
            UpdatePinColor();

            if (selfTest)
            {
                testTimer = new Timer();
                testTimer.Interval = 6000;
                testTimer.Tick += delegate { testTimer.Stop(); ExitApp(); };
                testTimer.Start();
            }
        }

        // ================= UI =================

        void BuildUi()
        {
            body = new Panel();
            body.BackColor = CBg;
            body.Dock = DockStyle.Fill;
            Controls.Add(body);
            body.Resize += delegate { LayoutBody(); };

            inputWrap = new Panel();
            inputWrap.BackColor = CBg;
            inputWrap.Paint += PaintInputWrap;
            body.Controls.Add(inputWrap);

            input = new TextBox();
            input.BorderStyle = BorderStyle.None;
            input.BackColor = CInput;
            input.ForeColor = CText;
            input.Font = fontText;
            input.HandleCreated += delegate
            {
                Native.SendMessage(input.Handle, EM_SETCUEBANNER, (IntPtr)1, "添加一件事，回车确认");
            };
            input.KeyDown += InputKeyDown;
            inputWrap.Controls.Add(input);

            list = new ListBox();
            list.BackColor = CBg;
            list.ForeColor = CText;
            list.BorderStyle = BorderStyle.None;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = (int)(31 * S);
            list.IntegralHeight = false;
            list.HorizontalScrollbar = false;
            list.SelectionMode = SelectionMode.One;
            list.Font = fontText;
            list.DrawItem += ListDraw;
            list.MouseDown += ListMouseDown;
            list.MouseDoubleClick += ListDoubleClick;
            list.KeyDown += ListKeyDown;
            body.Controls.Add(list);

            emptyHint = new Label();
            emptyHint.Text = "今天还没安排\n在下面输入点东西";
            emptyHint.TextAlign = ContentAlignment.MiddleCenter;
            emptyHint.ForeColor = CDim;
            emptyHint.BackColor = CBg;
            emptyHint.Font = fontSmall;
            emptyHint.Cursor = Cursors.IBeam;
            emptyHint.Click += delegate { input.Focus(); };
            body.Controls.Add(emptyHint);
            emptyHint.BringToFront();

            header = new Panel();
            header.BackColor = CHeader;
            header.Paint += PaintHeader;
            header.MouseDown += DragMove;
            body.Controls.Add(header);

            titleLbl = new Label();
            titleLbl.AutoEllipsis = true;
            titleLbl.BackColor = Color.Transparent;
            titleLbl.ForeColor = CText;
            titleLbl.Font = fontTitle;
            titleLbl.TextAlign = ContentAlignment.MiddleLeft;
            titleLbl.MouseDown += DragMove;
            header.Controls.Add(titleLbl);

            btnPin = MakeGlyph("\uE718");
            btnGear = MakeGlyph("\uE713");
            btnMin = MakeGlyph("\uE921");
            btnClose = MakeGlyph("\uE8BB");

            btnPin.Click += delegate { SetTopMost(!topMost); };
            btnGear.Click += delegate { ShowMenu(btnGear); };
            btnMin.Click += delegate { HideToTray(); };
            btnClose.Click += delegate { HideToTray(); };

            btnPin.MouseEnter += delegate { btnPin.ForeColor = CText; };
            btnPin.MouseLeave += delegate { UpdatePinColor(); };
            btnGear.MouseEnter += delegate { btnGear.ForeColor = CText; };
            btnGear.MouseLeave += delegate { btnGear.ForeColor = CDim; };
            btnMin.MouseEnter += delegate { btnMin.ForeColor = CText; };
            btnMin.MouseLeave += delegate { btnMin.ForeColor = CDim; };
            btnClose.MouseEnter += delegate { btnClose.ForeColor = Color.FromArgb(255, 120, 120); };
            btnClose.MouseLeave += delegate { btnClose.ForeColor = CDim; };

            header.Controls.Add(btnPin);
            header.Controls.Add(btnGear);
            header.Controls.Add(btnMin);
            header.Controls.Add(btnClose);
        }

        Label MakeGlyph(string glyph)
        {
            Label l = new Label();
            l.Text = glyph;
            l.Font = fontGlyph;
            l.ForeColor = CDim;
            l.BackColor = Color.Transparent;
            l.AutoSize = false;
            l.TextAlign = ContentAlignment.MiddleCenter;
            l.Cursor = Cursors.Hand;
            return l;
        }

        void LayoutBody()
        {
            if (body == null || body.Width <= 0) return;
            int hh = (int)(36 * S);
            int ih = (int)(50 * S);
            header.Bounds = new Rectangle(0, 0, body.Width, hh);
            int iy = Math.Max(hh, body.Height - ih);
            inputWrap.Bounds = new Rectangle(0, iy, body.Width, Math.Max(0, body.Height - iy));
            list.Bounds = new Rectangle(0, hh, body.Width, Math.Max(0, iy - hh));
            emptyHint.Bounds = list.Bounds;

            int pad = (int)(12 * S);
            int boxH = (int)(32 * S);
            int by = (inputWrap.Height - boxH) / 2;
            input.Bounds = new Rectangle(pad + (int)(11 * S), by + (boxH - input.PreferredHeight) / 2,
                Math.Max(10, body.Width - pad * 2 - (int)(22 * S)), input.PreferredHeight);

            LayoutHeader();
        }

        void LayoutHeader()
        {
            if (header == null || header.Width <= 0) return;
            int bw = (int)(26 * S);
            int by = (header.Height - bw) / 2;
            int gap = Math.Max(0, (int)(2 * S));
            int x = header.Width - bw - (int)(10 * S);
            btnClose.Bounds = new Rectangle(x, by, bw, bw);
            x -= bw + gap;
            btnMin.Bounds = new Rectangle(x, by, bw, bw);
            x -= bw + gap;
            btnGear.Bounds = new Rectangle(x, by, bw, bw);
            x -= bw + gap;
            btnPin.Bounds = new Rectangle(x, by, bw, bw);
            titleLbl.Bounds = new Rectangle((int)(14 * S), 0, Math.Max(10, x - (int)(20 * S)), header.Height);
        }

        void PaintHeader(object s, PaintEventArgs e)
        {
            using (Pen p = new Pen(Color.FromArgb(46, 46, 56)))
                e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
        }

        void PaintInputWrap(object s, PaintEventArgs e)
        {
            int pad = (int)(12 * S);
            int boxH = (int)(32 * S);
            int y = (inputWrap.Height - boxH) / 2;
            Rectangle box = new Rectangle(pad, y, Math.Max(10, inputWrap.Width - pad * 2), boxH);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(box, (int)(7 * S)))
            using (SolidBrush b = new SolidBrush(CInput))
                e.Graphics.FillPath(b, p);
            using (Pen pen = new Pen(CLine))
                e.Graphics.DrawLine(pen, 0, 0, inputWrap.Width, 0);
        }

        // ================= list =================

        int BoxLeft() { return (int)(10 * S); }
        int BoxSize() { return (int)(16 * S); }

        void ListDraw(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            TaskItem it = list.Items[e.Index] as TaskItem;
            if (it == null) return;

            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool done = it.Done;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush b = new SolidBrush(sel ? CSel : CBg))
                e.Graphics.FillRectangle(b, e.Bounds);

            int box = BoxSize();
            Rectangle r = new Rectangle(e.Bounds.X + BoxLeft(), e.Bounds.Y + (e.Bounds.Height - box) / 2, box, box);

            using (GraphicsPath p = Round(r, (int)(4 * S)))
            {
                if (done)
                {
                    using (SolidBrush b = new SolidBrush(CAccent)) e.Graphics.FillPath(b, p);
                }
                else
                {
                    using (Pen pen = new Pen(Color.FromArgb(104, 104, 120), Math.Max(1f, 1.2f * S)))
                        e.Graphics.DrawPath(pen, p);
                }
            }

            if (done)
            {
                TextRenderer.DrawText(e.Graphics, "\uE73E", fontIcon, r, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            int textLeft = r.Right + (int)(11 * S);
            Rectangle tr = new Rectangle(textLeft, e.Bounds.Y,
                Math.Max(10, e.Bounds.Right - textLeft - (int)(12 * S)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, it.Text, done ? fontStrike : fontText, tr,
                done ? Color.FromArgb(116, 116, 128) : CText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        void ListMouseDown(object s, MouseEventArgs e)
        {
            int i = list.IndexFromPoint(e.Location);
            if (i < 0) return;
            int left = BoxLeft() - (int)(5 * S);
            int right = BoxLeft() + BoxSize() + (int)(5 * S);
            if (e.X >= left && e.X <= right) ToggleAt(i);
            else list.SelectedIndex = i;
        }

        void ListDoubleClick(object s, MouseEventArgs e)
        {
            int i = list.IndexFromPoint(e.Location);
            if (i >= 0) ToggleAt(i);
        }

        void ToggleAt(int index)
        {
            TaskItem it = list.Items[index] as TaskItem;
            if (it == null) return;
            it.Done = !it.Done;
            list.Invalidate();
            SaveTasks();
            UpdateTitle();
        }

        void ListKeyDown(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                DeleteSelected();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space)
            {
                if (list.SelectedIndex >= 0) ToggleAt(list.SelectedIndex);
                e.Handled = true;
            }
        }

        void InputKeyDown(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddTask();
            }
        }

        void AddTask()
        {
            string t = input.Text.Trim();
            if (t.Length == 0) return;
            list.Items.Add(new TaskItem(t, false));
            input.Clear();
            SaveTasks();
            UpdateTitle();
            if (list.Items.Count > 0) list.TopIndex = list.Items.Count - 1;
        }

        void DeleteSelected()
        {
            int i = list.SelectedIndex;
            if (i < 0) return;
            list.Items.RemoveAt(i);
            SaveTasks();
            UpdateTitle();
        }

        void UpdateTitle()
        {
            int n = 0;
            int total = list.Items.Count;
            for (int i = 0; i < total; i++)
            {
                TaskItem it = list.Items[i] as TaskItem;
                if (it != null && !it.Done) n++;
            }
            string head = DateTime.Now.ToString("M月d日");
            if (total == 0) titleLbl.Text = head + "  ·  还没安排";
            else if (n == 0) titleLbl.Text = head + "  ·  全部完成";
            else titleLbl.Text = head + "  ·  " + n + " 件待办";
            if (emptyHint != null) emptyHint.Visible = (total == 0);
        }

        // ================= persistence =================

        static string ResolveDataDir()
        {
            try
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrEmpty(root)) return Application.StartupPath;
                string dir = Path.Combine(root, "StickyBoard");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
            catch
            {
                return Application.StartupPath;
            }
        }

        void LoadTasks()
        {
            try
            {
                if (File.Exists(tasksFile))
                {
                    foreach (string line in File.ReadAllLines(tasksFile, Encoding.UTF8))
                    {
                        if (line.Length < 3) continue;
                        bool done = line[0] == '1';
                        string txt = line.Substring(2);
                        if (txt.Trim().Length == 0) continue;
                        list.Items.Add(new TaskItem(txt, done));
                    }
                }
            }
            catch { }
        }

        void SaveTasks()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < list.Items.Count; i++)
                {
                    TaskItem it = list.Items[i] as TaskItem;
                    if (it == null) continue;
                    string txt = it.Text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
                    sb.Append(it.Done ? '1' : '0').Append('\t').Append(txt).Append('\n');
                }
                File.WriteAllText(tasksFile, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        void LoadSettings()
        {
            int x = int.MinValue, y = int.MinValue;
            int w = (int)(320 * S), h = (int)(430 * S);
            float op = 1f;
            bool tm = true;

            try
            {
                if (File.Exists(settingsFile))
                {
                    foreach (string raw in File.ReadAllLines(settingsFile, Encoding.UTF8))
                    {
                        int i = raw.IndexOf('=');
                        if (i <= 0) continue;
                        string k = raw.Substring(0, i).Trim();
                        string v = raw.Substring(i + 1).Trim();
                        if (k == "X") x = IntOr(v, x);
                        else if (k == "Y") y = IntOr(v, y);
                        else if (k == "W") w = IntOr(v, w);
                        else if (k == "H") h = IntOr(v, h);
                        else if (k == "Opacity") float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out op);
                        else if (k == "TopMost") tm = v == "1";
                    }
                }
            }
            catch { }

            if (w < MinimumSize.Width) w = MinimumSize.Width;
            if (h < MinimumSize.Height) h = MinimumSize.Height;

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            bool ok = x != int.MinValue && y != int.MinValue;
            if (ok)
            {
                Rectangle want = new Rectangle(x, y, w, h);
                if (!wa.IntersectsWith(want)) ok = false;
            }
            if (!ok)
            {
                x = wa.Right - w - (int)(36 * S);
                y = wa.Top + (int)(90 * S);
            }

            Size = new Size(w, h);
            Location = new Point(x, y);
            opacity = op;
            topMost = tm;
        }

        static int IntOr(string v, int def)
        {
            int r;
            return int.TryParse(v, out r) ? r : def;
        }

        void ScheduleSave()
        {
            if (saveTimer == null) return;
            saveTimer.Stop();
            saveTimer.Start();
        }

        void SaveSettings()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("X=").Append(Location.X).Append('\n');
                sb.Append("Y=").Append(Location.Y).Append('\n');
                sb.Append("W=").Append(Width).Append('\n');
                sb.Append("H=").Append(Height).Append('\n');
                sb.Append("Opacity=").Append(opacity.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
                sb.Append("TopMost=").Append(topMost ? "1" : "0").Append('\n');
                File.WriteAllText(settingsFile, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        // ================= tray / menu =================

        void BuildTray()
        {
            tray = new NotifyIcon();
            Icon ic = null;
            try { ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }
            tray.Icon = ic != null ? ic : SystemIcons.Application;
            tray.Text = "便签";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.DoubleClick += delegate { ToggleVisible(); };
        }

        void BuildMenu()
        {
            menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;

            ToolStripMenuItem show = new ToolStripMenuItem("显示 / 隐藏    Ctrl+Alt+N");
            show.Click += delegate { ToggleVisible(); };
            menu.Items.Add(show);
            menu.Items.Add(new ToolStripSeparator());

            miTop = new ToolStripMenuItem("始终置顶");
            miTop.CheckOnClick = true;
            miTop.Checked = true;
            miTop.Click += delegate { SetTopMost(miTop.Checked); };
            menu.Items.Add(miTop);

            ToolStripMenuItem op = new ToolStripMenuItem("透明度");
            float[] vals = new float[] { 1f, 0.94f, 0.86f, 0.76f };
            string[] names = new string[] { "100%", "94%（半透明）", "86%", "76%" };
            for (int i = 0; i < vals.Length; i++)
            {
                float v = vals[i];
                ToolStripMenuItem mi = new ToolStripMenuItem(names[i]);
                mi.Click += delegate { SetOpacity(v); };
                op.DropDownItems.Add(mi);
            }
            menu.Items.Add(op);

            miStartup = new ToolStripMenuItem("开机启动");
            miStartup.CheckOnClick = true;
            miStartup.Click += delegate { SetStartup(miStartup.Checked); };
            menu.Items.Add(miStartup);

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem openData = new ToolStripMenuItem("打开数据文件夹");
            openData.Click += delegate
            {
                try { Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(tasksFile) + "\""); }
                catch { }
            };
            menu.Items.Add(openData);

            ToolStripMenuItem about = new ToolStripMenuItem("关于");
            about.Click += delegate
            {
                MessageBox.Show(this, "便签 v1.0\n\n数据目录：" + Path.GetDirectoryName(tasksFile) +
                    "\n快捷键 Ctrl+Alt+N 显示 / 隐藏",
                    "关于", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            menu.Items.Add(about);

            ToolStripMenuItem exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { ExitApp(); };
            menu.Items.Add(exit);
        }

        void ShowMenu(Control anchor)
        {
            miTop.Checked = topMost;
            miStartup.Checked = IsStartupEnabled();
            menu.Show(anchor, new Point(0, anchor.Height + 2));
        }

        const string RUNKEY = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RUNNAME = "StickyBoard";

        static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUNKEY))
                {
                    if (k == null) return false;
                    return k.GetValue(RUNNAME) != null;
                }
            }
            catch { return false; }
        }

        void SetStartup(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUNKEY, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue(RUNNAME, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(RUNNAME, false);
                }
            }
            catch { }
            miStartup.Checked = IsStartupEnabled();
        }

        // ================= actions =================

        void SetTopMost(bool on)
        {
            topMost = on;
            TopMost = on;
            if (miTop != null) miTop.Checked = on;
            UpdatePinColor();
            ScheduleSave();
        }

        void UpdatePinColor()
        {
            if (btnPin != null) btnPin.ForeColor = topMost ? CAccent : CDim;
        }

        void SetOpacity(float v)
        {
            opacity = v;
            Opacity = v;
            ScheduleSave();
        }

        void ToggleVisible()
        {
            if (Visible)
            {
                HideToTray();
            }
            else
            {
                Show();
                Activate();
                BringToFront();
            }
        }

        void HideToTray()
        {
            Hide();
            ScheduleSave();
        }

        void ExitApp()
        {
            exiting = true;
            saveTimer.Stop();
            SaveSettings();
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Close();
        }

        // ================= window plumbing =================

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // 工具窗口：不进任务栏和 Alt+Tab，也不被「显示桌面」当成普通窗口最小化
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RegisterHotKey(Handle, HOTKEY_ID, MOD_CONTROL | MOD_ALT, (uint)Keys.N);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Native.UnregisterHotKey(Handle, HOTKEY_ID);
            base.OnHandleDestroyed(e);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            LayoutBody();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            // 兜底：任何途径（显示桌面 / Win+D / 系统命令）把便签最小化后，立刻弹回来
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
                return;
            }

            if (Width > 0 && Height > 0)
            {
                using (GraphicsPath p = Round(new Rectangle(0, 0, Width, Height), (int)(11 * S)))
                    Region = new Region(p);
            }
            ScheduleSave();
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            ScheduleSave();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(new Rectangle(0, 0, Width - 1, Height - 1), (int)(11 * S)))
            using (Pen pen = new Pen(CLine))
                e.Graphics.DrawPath(pen, p);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) HideToTray();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if ((int)m.Result == HTCLIENT)
                {
                    int lp = m.LParam.ToInt32();
                    int sx = unchecked((short)(lp & 0xFFFF));
                    int sy = unchecked((short)((lp >> 16) & 0xFFFF));
                    Point p = PointToClient(new Point(sx, sy));
                    int b = (int)(5 * S);
                    bool left = p.X <= b;
                    bool right = p.X >= ClientSize.Width - b;
                    bool top = p.Y <= b;
                    bool bottom = p.Y >= ClientSize.Height - b;
                    if (top && left) m.Result = (IntPtr)13;
                    else if (top && right) m.Result = (IntPtr)14;
                    else if (bottom && left) m.Result = (IntPtr)16;
                    else if (bottom && right) m.Result = (IntPtr)17;
                    else if (left) m.Result = (IntPtr)10;
                    else if (right) m.Result = (IntPtr)11;
                    else if (top) m.Result = (IntPtr)12;
                    else if (bottom) m.Result = (IntPtr)15;
                }
                return;
            }

            if (m.Msg == WM_HOTKEY)
            {
                if (m.WParam.ToInt32() == HOTKEY_ID) ToggleVisible();
                return;
            }

            if (m.Msg == WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == SC_MINIMIZE)
            {
                // 便签不参与最小化：Alt+Tab 之外的所有「最小化」请求一律忽略
                return;
            }

            base.WndProc(ref m);
        }

        void DragMove(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0 || d > r.Width || d > r.Height)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); }
            catch { }

            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    BoardForm.S = Math.Min(3f, Math.Max(1f, g.DpiX / 96f));
            }
            catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string mode = (args != null && args.Length > 0) ? args[0] : "";
            bool selfTest = mode == "--selftest" || mode == "--selftest-empty";
            bool seedDemo = mode == "--selftest";
            Application.Run(new BoardForm(selfTest, seedDemo));
        }
    }
}
