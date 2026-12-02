using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace AEClone
{
    public class RItem
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public long Size { get; set; }
        public bool IsDir { get; set; }
        public DateTime ModTime { get; set; }
    }

    public static class Rclone
    {
        public static string Exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rclone.exe");

        public static string Run(string args, int timeoutMs = 0)
        {
            var psi = new ProcessStartInfo(Exe, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                if (timeoutMs > 0) { if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } } }
                else p.WaitForExit();
                return o + e;
            }
        }

        public static List<string> Remotes()
        {
            var res = new List<string>();
            try
            {
                foreach (var line in Run("listremotes").Split('\n'))
                {
                    var s = line.Trim();
                    if (s.EndsWith(":")) res.Add(s);
                }
            }
            catch { }
            return res;
        }

        public static List<RItem> Ls(string path)
        {
            var list = new List<RItem>();
            string json = Run("lsf " + Quote(path) + " --json --max-depth 1");
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (var raw in json.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = raw.Trim();
                if (!t.StartsWith("{")) continue;
                try
                {
                    var d = ser.Deserialize<Dictionary<string, object>>(t);
                    var it = new RItem();
                    it.Path = d.ContainsKey("Path") ? Convert.ToString(d["Path"]) : "";
                    it.Name = d.ContainsKey("Name") ? Convert.ToString(d["Name"]) : it.Path;
                    it.IsDir = d.ContainsKey("IsDir") && Convert.ToBoolean(d["IsDir"]);
                    long sz = 0; if (d.ContainsKey("Size")) long.TryParse(Convert.ToString(d["Size"]), out sz);
                    it.Size = sz;
                    if (d.ContainsKey("ModTime"))
                    {
                        DateTime dt;
                        if (DateTime.TryParse(Convert.ToString(d["ModTime"]), out dt)) it.ModTime = dt;
                    }
                    if (!string.IsNullOrEmpty(it.Name)) list.Add(it);
                }
                catch { }
            }
            list.Sort((a, b) => { if (a.IsDir != b.IsDir) return a.IsDir ? -1 : 1; return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return list;
        }

        public static string Quote(string s) { return "\"" + s.Replace("\"", "\\\"") + "\""; }
    }

    public class MainForm : Form
    {
        private SplitContainer split;
        private TreeView treeLocal;
        private ListView listLocal;
        private ListView listRemote;
        private ComboBox cboRemote;
        private TextBox txtRemotePath;
        private ListView queue;
        private TextBox log;
        private StatusStrip status;
        private ToolStripStatusLabel lblStatus;
        private string remotePath = "";
        private int running = 0;
        private readonly Queue<Action> pending = new Queue<Action>();
        private readonly object qLock = new object();

        public MainForm()
        {
            Text = "AEClone 1.0 - 双栏云盘管理器";
            Width = 1200; Height = 760;
            StartPosition = FormStartPosition.CenterScreen;
            BuildUi();
            Load += (s, e) => { InitLocal(); InitRemote(); };
        }

        private void BuildUi()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 46 };
            var lbl = new Label { Text = "远程:", Left = 8, Top = 14, Width = 40 };
            cboRemote = new ComboBox { Left = 52, Top = 10, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cboRemote.SelectedIndexChanged += (s, e) => { remotePath = ""; LoadRemote(); };
            txtRemotePath = new TextBox { Left = 260, Top = 10, Width = 640 };
            txtRemotePath.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { remotePath = NormalizeRemote(txtRemotePath.Text); LoadRemote(); } };
            var btnGo = new Button { Text = "转到", Left = 906, Top = 9, Width = 60 };
            btnGo.Click += (s, e) => { remotePath = NormalizeRemote(txtRemotePath.Text); LoadRemote(); };
            var btnRefresh = new Button { Text = "刷新", Left = 972, Top = 9, Width = 60 };
            btnRefresh.Click += (s, e) => { LoadRemote(); LoadLocal(listLocal.Tag as string); };
            var btnUpload = new Button { Text = "上传 →", Left = 1038, Top = 9, Width = 70 };
            btnUpload.Click += (s, e) => UploadSelection();
            var btnDownload = new Button { Text = "← 下载", Left = 1112, Top = 9, Width = 70 };
            btnDownload.Click += (s, e) => DownloadSelection();
            top.Controls.AddRange(new Control[] { lbl, cboRemote, txtRemotePath, btnGo, btnRefresh, btnUpload, btnDownload });

            split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 600 };
            treeLocal = new TreeView { Dock = DockStyle.Left, Width = 220 };
            treeLocal.AfterSelect += (s, e) => { var p = treeLocal.SelectedNode.Tag as string; if (p != null) { listLocal.Tag = p; LoadLocal(p); } };
            listLocal = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, AllowDrop = true };
            listLocal.Columns.Add("名称", 320); listLocal.Columns.Add("大小", 100); listLocal.Columns.Add("修改时间", 150);
            listLocal.DoubleClick += (s, e) => OpenLocal();
            listLocal.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            listLocal.DragDrop += (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f != null) UploadFiles(f); };

            var left = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 220 };
            left.Panel1.Controls.Add(treeLocal);
            left.Panel2.Controls.Add(listLocal);

            listRemote = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, AllowDrop = true };
            listRemote.Columns.Add("名称", 320); listRemote.Columns.Add("大小", 100); listRemote.Columns.Add("修改时间", 150);
            listRemote.DoubleClick += (s, e) => { var it = Sel(listRemote); if (it != null && it.IsDir) { remotePath = Join(remotePath, it.Name); LoadRemote(); } else if (it != null) DownloadItem(it); };
            listRemote.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            listRemote.DragDrop += (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f != null) UploadFiles(f); };
            listRemote.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) DeleteRemote(); };

            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(listRemote);

            var bottom = new SplitContainer { Dock = DockStyle.Bottom, Height = 220, Orientation = Orientation.Horizontal };
            queue = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            queue.Columns.Add("任务", 420); queue.Columns.Add("状态", 100); queue.Columns.Add("速度/进度", 220);
            log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BackColor = Color.FromArgb(30, 30, 30), ForeColor = Color.Gainsboro, Font = new Font("Consolas", 9) };
            bottom.Panel1.Controls.Add(queue);
            bottom.Panel2.Controls.Add(log);

            status = new StatusStrip();
            lblStatus = new ToolStripStatusLabel("就绪");
            status.Items.Add(lblStatus);

            Controls.Add(split);
            Controls.Add(top);
            Controls.Add(bottom);
            Controls.Add(status);
        }

        private static RItem Sel(ListView lv) { return lv.SelectedItems.Count > 0 ? lv.SelectedItems[0].Tag as RItem : null; }
        private static string Join(string a, string b) { if (string.IsNullOrEmpty(a)) return b; return a.TrimEnd('/') + "/" + b; }
        private string NormalizeRemote(string s) { return s == null ? "" : s.Trim().Trim('/'); }
        private void Log(string s) { if (log.InvokeRequired) { log.BeginInvoke(new Action(() => Log(s))); return; } log.AppendText(DateTime.Now.ToString("HH:mm:ss ") + s + Environment.NewLine); }

        private async void InitRemote()
        {
            var remotes = await Task.Run(() => Rclone.Remotes());
            cboRemote.Items.Clear();
            foreach (var r in remotes) cboRemote.Items.Add(r);
            if (!File.Exists(Rclone.Exe)) { Log("未找到 rclone.exe，请把 rclone.exe 放到本目录"); lblStatus.Text = "缺少 rclone.exe"; return; }
            if (cboRemote.Items.Count > 0) cboRemote.SelectedIndex = 0;
            else { lblStatus.Text = "没有配置任何远程账号（rclone config）"; Log("没有远程。执行: rclone config 添加账号"); }
        }

        private void InitLocal()
        {
            treeLocal.Nodes.Clear();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                try
                {
                    var n = new TreeNode(d.Name + (string.IsNullOrEmpty(d.VolumeLabel) ? "" : " (" + d.VolumeLabel + ")")) { Tag = d.RootDirectory.FullName };
                    n.Nodes.Add(new TreeNode("..."));
                    treeLocal.Nodes.Add(n);
                }
                catch { }
            }
            treeLocal.ExpandAll();
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            listLocal.Tag = home; LoadLocal(home);
        }

        private void LoadLocal(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            listLocal.BeginUpdate(); listLocal.Items.Clear();
            try
            {
                foreach (var d in Directory.GetDirectories(dir))
                {
                    var di = new DirectoryInfo(d);
                    var lvi = new ListViewItem(di.Name) { ImageIndex = 0 };
                    lvi.SubItems.Add(""); lvi.SubItems.Add(di.LastWriteTime.ToString("yyyy/MM/dd HH:mm"));
                    lvi.Tag = new RItem { Name = di.Name, Path = d, IsDir = true };
                    listLocal.Items.Add(lvi);
                }
                foreach (var f in Directory.GetFiles(dir))
                {
                    var fi = new FileInfo(f);
                    var lvi = new ListViewItem(fi.Name);
                    lvi.SubItems.Add(SizeText(fi.Length)); lvi.SubItems.Add(fi.LastWriteTime.ToString("yyyy/MM/dd HH:mm"));
                    lvi.Tag = new RItem { Name = fi.Name, Path = f, Size = fi.Length, IsDir = false };
                    listLocal.Items.Add(lvi);
                }
            }
            catch (Exception ex) { Log("列目录失败: " + ex.Message); }
            listLocal.EndUpdate();
        }

        private void OpenLocal()
        {
            var it = Sel(listLocal);
            if (it == null) return;
            if (it.IsDir) { listLocal.Tag = it.Path; LoadLocal(it.Path); }
            else try { Process.Start(it.Path); } catch { }
        }

        private async void LoadRemote()
        {
            if (cboRemote.SelectedItem == null) return;
            string full = cboRemote.SelectedItem.ToString().TrimEnd(':') + ":" + remotePath;
            txtRemotePath.Text = full;
            lblStatus.Text = "加载中...";
            var items = await Task.Run(() => Rclone.Ls(full));
            listRemote.BeginUpdate(); listRemote.Items.Clear();
            foreach (var it in items)
            {
                var lvi = new ListViewItem(it.Name);
                lvi.SubItems.Add(it.IsDir ? "" : SizeText(it.Size));
                lvi.SubItems.Add(it.ModTime == default(DateTime) ? "" : it.ModTime.ToString("yyyy/MM/dd HH:mm"));
                lvi.Tag = it;
                listRemote.Items.Add(lvi);
            }
            listRemote.EndUpdate();
            lblStatus.Text = "远程 " + full + " (" + items.Count + " 项)";
        }

        private static string SizeText(long n)
        {
            if (n <= 0) return "";
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            double v = n; int i = 0;
            while (v >= 1024 && i < 4) { v /= 1024; i++; }
            return v.ToString(i == 0 ? "0" : "0.##") + " " + u[i];
        }

        private void UploadSelection()
        {
            var it = Sel(listLocal);
            if (it == null) { Log("先选左侧文件"); return; }
            UploadFiles(new[] { it.Path });
        }

        private void UploadFiles(string[] files)
        {
            if (cboRemote.SelectedItem == null) { Log("先选远程"); return; }
            string dst = cboRemote.SelectedItem.ToString().TrimEnd(':') + ":" + remotePath;
            foreach (var f in files) { Log("上传 " + f + " → " + dst); string src = Path.GetDirectoryName(f); PushTask("上传 " + Path.GetFileName(f), "copy \"" + src + "\" \"" + dst + "\" --include \"" + Path.GetFileName(f) + "\" --progress"); }
            RunQueue();
        }

        private void DownloadSelection()
        {
            var it = Sel(listRemote);
            if (it == null) { Log("先选右侧文件"); return; }
            string src = cboRemote.SelectedItem.ToString().TrimEnd(':') + ":" + Join(remotePath, it.Name);
            string dst = listLocal.Tag as string ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Log("下载 " + src + " → " + dst);
            PushTask("下载 " + it.Name, "copy \"" + src + "\" \"" + dst + "\" --progress");
            RunQueue();
        }

        private void DownloadItem(RItem it)
        {
            string src = cboRemote.SelectedItem.ToString().TrimEnd(':') + ":" + Join(remotePath, it.Name);
            string dst = listLocal.Tag as string ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            PushTask("下载 " + it.Name, "copy \"" + src + "\" \"" + dst + "\" --progress");
            RunQueue();
        }

        private void DeleteRemote()
        {
            var it = Sel(listRemote);
            if (it == null) return;
            if (MessageBox.Show("删除 " + it.Name + " ?", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            string p = cboRemote.SelectedItem.ToString().TrimEnd(':') + ":" + Join(remotePath, it.Name);
            PushTask("删除 " + it.Name, "delete \"" + p + "\"");
            RunQueue();
        }

        private void PushTask(string name, string args)
        {
            var lvi = new ListViewItem(name);
            lvi.SubItems.Add("等待"); lvi.SubItems.Add("");
            lvi.Tag = args;
            queue.Items.Add(lvi);
        }

        private async void RunQueue()
        {
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0) return;
            while (true)
            {
                ListViewItem next = null;
                foreach (ListViewItem i in queue.Items) { if (i.SubItems[1].Text == "等待") { next = i; break; } }
                if (next == null) break;
                next.SubItems[1].Text = "运行中";
                string args = (string)next.Tag;
                Log("rclone " + args);
                var itm = next;
                await Task.Run(() =>
                {
                    var psi = new ProcessStartInfo(Rclone.Exe, args)
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };
                    using (var p = Process.Start(psi))
                    {
                        string line;
                        while ((line = p.StandardError.ReadLine()) != null)
                        {
                            var l = line;
                            if (l.Contains("Transferred:") || l.Contains("%"))
                            {
                                itm.ListView.BeginInvoke(new Action(() => { itm.SubItems[2].Text = Trim(l); }));
                            }
                        }
                        p.WaitForExit();
                        bool ok = p.ExitCode == 0;
                        itm.ListView.BeginInvoke(new Action(() => { itm.SubItems[1].Text = ok ? "完成" : "失败(" + p.ExitCode + ")"; }));
                    }
                });
                Log(next.Text + " → " + next.SubItems[1].Text);
            }
            Interlocked.Exchange(ref running, 0);
            LoadRemote();
        }

        private static string Trim(string s)
        {
            s = s.Replace("\r", "");
            if (s.Length > 60) s = s.Substring(0, 60);
            return s;
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
