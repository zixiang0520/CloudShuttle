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
using System.Text.Json;

namespace CloudShuttle
{
    public class RItem
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public long Size { get; set; }
        public bool IsDir { get; set; }
        public DateTime ModTime { get; set; }
    }

    public class Task2
    {
        public string Title;
        public string Args;
        public string State = "等待";
        public string Detail = "";
        public Process Proc;
        public ListViewItem Row;
        public bool Cancel;
    }

    public static class Rclone
    {
        public static string Exe = FindExe();

        private static string FindExe()
        {
            var local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rclone.exe");
            if (File.Exists(local)) return local;
            var d = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var p2 = Path.Combine(d, "rclone.exe");
            if (File.Exists(p2)) return p2;
            return "rclone.exe";
        }

        public static void StartBackground(string args)
        {
            var psi = new ProcessStartInfo(Exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };
            Process.Start(psi);
        }

        public static string Run(string args, int timeoutMs = 120000)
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
                foreach (var line in Run("listremotes", 20000).Split('\n'))
                {
                    var s = line.Trim();
                    if (s.EndsWith(":") && s.Length > 1) res.Add(s.TrimEnd(':'));
                }
            }
            catch { }
            return res;
        }

        public static List<string> RemoteDirs(string path)
        {
            var res = new List<string>();
            try
            {
                foreach (var line in Run("lsd " + Quote(path) + " --max-depth 1", 30000).Split('\n'))
                {
                    var s = line.Trim();
                    if (s.Length > 0) res.Add(s);
                }
            }
            catch { }
            return res;
        }

        public static List<RItem> Ls(string path)
        {
            var list = new List<RItem>();
            string json = Run("lsf " + Quote(path) + " --json --max-depth 1", 60000);
            foreach (var raw in json.Split(new[] { (char)10 }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = raw.Trim();
                if (!t.StartsWith("{")) continue;
                try
                {
                    using (var doc = JsonDocument.Parse(t))
                    {
                        var r = doc.RootElement;
                        var it = new RItem();
                        JsonElement v;
                        if (r.TryGetProperty("Path", out v)) it.Path = v.GetString();
                        if (r.TryGetProperty("Name", out v)) it.Name = v.GetString();
                        if (it.Name == null || it.Name.Length == 0) it.Name = it.Path;
                        if (r.TryGetProperty("IsDir", out v) && v.ValueKind == JsonValueKind.True) it.IsDir = true;
                        if (r.TryGetProperty("Size", out v)) { long sz; if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out sz)) it.Size = sz; }
                        if (r.TryGetProperty("ModTime", out v) && v.ValueKind == JsonValueKind.String)
                        {
                            DateTime dt;
                            if (DateTime.TryParse(v.GetString(), out dt)) it.ModTime = dt;
                        }
                        if (it.Name != null && it.Name.Length > 0) list.Add(it);
                    }
                }
                catch { }
            }
            list.Sort(delegate (RItem a, RItem b) { if (a.IsDir != b.IsDir) return a.IsDir ? -1 : 1; return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return list;
        }

        public static string Obscure(string pw)
        {
            var r = Run("obscure " + Quote(pw), 20000).Trim();
            return r.Contains(" ") || r.Length == 0 ? pw : r;
        }

        public static string Quote(string s) { return "\"" + (s == null ? "" : s.Replace("\"", "\\\"")) + "\""; }
    }

    public class AccountForm : Form
    {
        private TextBox txtName;
        private ComboBox cboType;
        private TableLayoutPanel grid;
        private Dictionary<string, TextBox> fields = new Dictionary<string, TextBox>();
        private Label lblHint;

        private static readonly string[] Types = { "webdav", "s3", "ftp", "sftp", "onedrive", "drive", "dropbox", "smb", "local" };

        public string ResultName = null;
        public string ResultType = null;
        public Dictionary<string, string> ResultValues = new Dictionary<string, string>();

        public AccountForm()
        {
            Text = "新建账号";
            Width = 520; Height = 470;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            var l1 = new Label { Text = "名称", Left = 16, Top = 18, Width = 60 };
            txtName = new TextBox { Left = 80, Top = 15, Width = 200 };
            var l2 = new Label { Text = "类型", Left = 16, Top = 50, Width = 60 };
            cboType = new ComboBox { Left = 80, Top = 47, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cboType.Items.AddRange(Types);
            cboType.SelectedIndex = 0;
            cboType.SelectedIndexChanged += delegate { Rebuild(); };

            grid = new TableLayoutPanel { Left = 16, Top = 82, Width = 470, Height = 300, ColumnCount = 2, AutoScroll = true };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));

            lblHint = new Label { Left = 16, Top = 388, Width = 470, Height = 40, ForeColor = Color.DimGray };

            var ok = new Button { Text = "保存", Left = 320, Top = 430, Width = 80, DialogResult = DialogResult.None };
            ok.Click += delegate { Save(); };
            var cancel = new Button { Text = "取消", Left = 406, Top = 430, Width = 80, DialogResult = DialogResult.Cancel };

            Controls.AddRange(new Control[] { l1, txtName, l2, cboType, grid, lblHint, ok, cancel });
            Rebuild();
        }

        private void Add(string label, string key, string def, bool pw)
        {
            var l = new Label { Text = label, Width = 105, Height = 22, TextAlign = ContentAlignment.MiddleLeft };
            var t = new TextBox { Width = 320, Text = def ?? "" };
            if (pw) t.UseSystemPasswordChar = true;
            fields[key] = t;
            grid.Controls.Add(l);
            grid.Controls.Add(t);
        }

        private void Rebuild()
        {
            grid.Controls.Clear();
            fields.Clear();
            string type = Convert.ToString(cboType.SelectedItem);
            if (type == "webdav")
            {
                Add("地址 URL", "url", "https://", false);
                Add("用户名", "user", "", false);
                Add("密码", "pass", "", true);
                Add("供应商", "vendor", "other", false);
                lblHint.Text = "支持 Nextcloud / ownCloud / 群晖 / 坚果云 等，地址写完整 https:// 前缀。";
            }
            else if (type == "s3")
            {
                Add("供应商", "provider", "AWS", false);
                Add("Access Key", "access_key_id", "", false);
                Add("Secret Key", "secret_access_key", "", true);
                Add("区域 Region", "region", "us-east-1", false);
                Add("端点 Endpoint", "endpoint", "", false);
                lblHint.Text = "阿里云/腾讯云/七牛 等填 provider=Other 并写 Endpoint。";
            }
            else if (type == "ftp")
            {
                Add("主机 Host", "host", "", false);
                Add("端口", "port", "21", false);
                Add("用户名", "user", "", false);
                Add("密码", "pass", "", true);
                lblHint.Text = "FTP 明文传输，建议只在局域网用。";
            }
            else if (type == "sftp")
            {
                Add("主机 Host", "host", "", false);
                Add("端口", "port", "22", false);
                Add("用户名", "user", "", false);
                Add("密码", "pass", "", true);
                Add("私钥文件", "key_file", "", false);
                lblHint.Text = "密码与私钥二选一，私钥填完整路径。";
            }
            else if (type == "smb")
            {
                Add("主机 Host", "host", "", false);
                Add("用户名", "user", "", false);
                Add("密码", "pass", "", true);
                lblHint.Text = "SMB/CIFS 共享目录。";
            }
            else if (type == "local")
            {
                Add("根目录", "path", "C:\\", false);
                lblHint.Text = "把本地目录当成一个远程来用，方便左右对拷。";
            }
            else
            {
                lblHint.Text = "OAuth 类型（OneDrive / Google Drive / Dropbox）需要浏览器授权，保存后会打开终端跑 rclone config，按提示完成即可。";
            }
        }

        private void Save()
        {
            string name = txtName.Text.Trim();
            if (name.Length == 0) { MessageBox.Show("名称不能为空"); return; }
            if (name.IndexOf(' ') >= 0) { MessageBox.Show("名称不能带空格"); return; }
            string type = Convert.ToString(cboType.SelectedItem);
            ResultName = name; ResultType = type;
            ResultValues.Clear();
            foreach (var kv in fields) ResultValues[kv.Key] = kv.Value.Text.Trim();
            if (ResultValues.ContainsKey("pass") && ResultValues["pass"].Length > 0)
                ResultValues["pass"] = Rclone.Obscure(ResultValues["pass"]);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class SyncForm : Form
    {
        public string LocalDir;
        public string RemoteDir;
        public string Direction = "local2remote";
        public bool DryRun = true;
        public int Transfers = 4;

        private ComboBox cboDir;
        private CheckBox chkDry;
        private NumericUpDown numParallel;
        private TextBox txtLocal;
        private TextBox txtRemote;

        public SyncForm(string local, string remote, string remoteName)
        {
            Text = "同步";
            Width = 520; Height = 330;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            Controls.Add(new Label { Text = "本地目录", Left = 16, Top = 18, Width = 70 });
            txtLocal = new TextBox { Left = 92, Top = 15, Width = 400, Text = local };
            Controls.Add(txtLocal);
            Controls.Add(new Label { Text = "远程目录", Left = 16, Top = 52, Width = 70 });
            txtRemote = new TextBox { Left = 92, Top = 49, Width = 400, Text = remoteName + ":" + remote };
            Controls.Add(txtRemote);

            Controls.Add(new Label { Text = "方向", Left = 16, Top = 92, Width = 70 });
            cboDir = new ComboBox { Left = 92, Top = 89, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            cboDir.Items.AddRange(new object[] { "本地 → 远程（覆盖）", "远程 → 本地（覆盖）", "双向同步（bisync）" });
            cboDir.SelectedIndex = 0;
            Controls.Add(cboDir);

            chkDry = new CheckBox { Left = 92, Top = 124, Width = 260, Text = "只预演（dry-run，不实际改动）", Checked = true };
            Controls.Add(chkDry);

            Controls.Add(new Label { Text = "并发数", Left = 16, Top = 156, Width = 70 });
            numParallel = new NumericUpDown { Left = 92, Top = 153, Width = 80, Minimum = 1, Maximum = 16, Value = 4 };
            Controls.Add(numParallel);

            var ok = new Button { Text = "开始", Left = 320, Top = 246, Width = 80 };
            ok.Click += delegate
            {
                LocalDir = txtLocal.Text.Trim();
                RemoteDir = txtRemote.Text.Trim();
                Direction = cboDir.SelectedIndex == 0 ? "local2remote" : (cboDir.SelectedIndex == 1 ? "remote2local" : "bisync");
                DryRun = chkDry.Checked;
                Transfers = (int)numParallel.Value;
                DialogResult = DialogResult.OK;
                Close();
            };
            var no = new Button { Text = "取消", Left = 406, Top = 246, Width = 80, DialogResult = DialogResult.Cancel };
            Controls.Add(ok); Controls.Add(no);
        }
    }

    public partial class MainForm : Form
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
        private ToolStripProgressBar bar;
        private string remotePath = "";
        private ComboBox cboLeft;
        private TextBox txtLeftPath;
        private string leftSource = "";
        private string leftPath = "";
        private readonly List<Task2> tasks = new List<Task2>();
        private readonly object tLock = new object();
        private int active = 0;
        private const int MaxParallel = 3;

        public MainForm()
        {
            Text = "云梭 CloudShuttle 2.0 - 双栏云盘管理器";
            Width = 1240; Height = 780;
            StartPosition = FormStartPosition.CenterScreen;
            BuildUi();
            Load += delegate { InitLocal(); InitRemote(); };
        }

        private Button Btn(string text, int left, int width, EventHandler h)
        {
            var b = new Button { Text = text, Left = left, Top = 9, Width = width, Height = 26 };
            b.Click += h;
            return b;
        }

        private void BuildUi()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 46 };
            var lbl = new Label { Text = "远程:", Left = 8, Top = 15, Width = 40 };
            cboRemote = new ComboBox { Left = 52, Top = 10, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            cboRemote.SelectedIndexChanged += delegate { remotePath = ""; LoadRemote(); };
            txtRemotePath = new TextBox { Left = 240, Top = 10, Width = 520 };
            txtRemotePath.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { remotePath = NormalizeRemote(txtRemotePath.Text); LoadRemote(); } };

            top.Controls.AddRange(new Control[] {
                lbl, cboRemote, txtRemotePath,
                Btn("↑上级", 766, 56, delegate { GoUp(); }),
                Btn("刷新", 826, 56, delegate { LoadRemote(); LoadLocal(listLocal.Tag as string); }),
                Btn("上传→", 886, 62, delegate { UploadSelection(); }),
                Btn("←下载", 952, 62, delegate { DownloadSelection(); }),
                Btn("新建夹", 1018, 62, delegate { NewRemoteDir(); }),
                Btn("同步", 1084, 56, delegate { DoSync(); }),
                Btn("挂载", 1144, 56, delegate { DoMount(); }),
                Btn("全部挂载", 1264, 66, delegate { MountAll(); }),
                Btn("加速", 1204, 56, delegate { var ff = new FastForm(); ff.ShowDialog(this); Log(FastOpts.Summary()); }),
                Btn("分享", 1264, 56, delegate { ShareLink(); }),
                Btn("搜索", 1324, 56, delegate { DoSearch(); }),
                Btn("加密夹", 1382, 56, delegate { MakeCrypt(); }),
                Btn("URL上传", 1444, 62, delegate { UploadUrl(); }),
                Btn("定时", 1510, 50, delegate { ScheduleSync(); }),
                Btn("属性", 1564, 50, delegate { ShowProps(); }),
                Btn("暂停队列", 1620, 66, delegate { TogglePause(); })
            });

            split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 600 };
            treeLocal = new TreeView { Dock = DockStyle.Left, Width = 220 };
            treeLocal.AfterSelect += delegate
            {
                var p = treeLocal.SelectedNode == null ? null : treeLocal.SelectedNode.Tag as string;
                if (p != null) { listLocal.Tag = p; LoadLocal(p); }
            };
            treeLocal.BeforeExpand += delegate (object s, TreeViewCancelEventArgs e)
            {
                var node = e.Node;
                if (node.Nodes.Count == 1 && Convert.ToString(node.Nodes[0].Tag) == "lazy")
                {
                    node.Nodes.Clear();
                    FillTree(node, node.Tag as string);
                }
            };

            listLocal = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, AllowDrop = true, MultiSelect = true };
            listLocal.DoubleClick += delegate
            {
                var it = Sel(listLocal);
                if (it == null || !it.IsDir) return;
                if (leftSource.Length == 0) { leftPath = it.Path; LoadLeft(); }
                else { leftPath = leftPath.Length == 0 ? it.Name : leftPath.TrimEnd('/') + "/" + it.Name; LoadLeft(); }
            };
            listLocal.Columns.Add("名称", 300); listLocal.Columns.Add("大小", 90); listLocal.Columns.Add("修改时间", 140);
            listLocal.DoubleClick += delegate { OpenLocal(); };
            listLocal.DragEnter += delegate (object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            listLocal.DragDrop += delegate (object s, DragEventArgs e)
            {
                var f = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (f != null) UploadFiles(f);
            };
            listLocal.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) DeleteLocal(); };

            var left = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 220 };
            left.Panel1.Controls.Add(treeLocal);
            left.Panel2.Controls.Add(listLocal);

            listRemote = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, AllowDrop = true, MultiSelect = true };
            listRemote.Columns.Add("名称", 300); listRemote.Columns.Add("大小", 90); listRemote.Columns.Add("修改时间", 140);
            listRemote.DoubleClick += delegate
            {
                var it = Sel(listRemote);
                if (it == null) return;
                if (it.IsDir) { remotePath = Join(remotePath, it.Name); LoadRemote(); }
                else DownloadItem(it);
            };
            listRemote.DragEnter += delegate (object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            listRemote.DragDrop += delegate (object s, DragEventArgs e)
            {
                var f = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (f != null) UploadFiles(f);
            };
            listRemote.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) DeleteRemote(); };

            var leftTop = new Panel { Dock = DockStyle.Top, Height = 32 };
            cboLeft = new ComboBox { Left = 6, Top = 4, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cboLeft.SelectedIndexChanged += delegate { SwitchLeft(); };
            txtLeftPath = new TextBox { Left = 162, Top = 4, Width = 330 };
            txtLeftPath.KeyDown += delegate (object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { leftPath = txtLeftPath.Text.Trim(); LoadLeft(); } };
            var btnLeftUp = new Button { Text = "↑", Left = 498, Top = 3, Width = 28 };
            btnLeftUp.Click += delegate { leftPath = LeftParent(leftPath); LoadLeft(); };
            leftTop.Controls.AddRange(new Control[] { cboLeft, txtLeftPath, btnLeftUp });

            split.Panel1.Controls.Add(left);
            split.Panel1.Controls.Add(leftTop);
            split.Panel2.Controls.Add(listRemote);

            var bottom = new SplitContainer { Dock = DockStyle.Bottom, Height = 230, Orientation = Orientation.Horizontal };
            queue = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            queue.Columns.Add("任务", 380); queue.Columns.Add("状态", 80); queue.Columns.Add("进度", 420);
            queue.DoubleClick += delegate { CancelSelected(); };
            log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BackColor = Color.FromArgb(28, 28, 30), ForeColor = Color.Gainsboro, Font = new Font("Consolas", 9) };
            bottom.Panel1.Controls.Add(queue);
            bottom.Panel2.Controls.Add(log);

            status = new StatusStrip();
            lblStatus = new ToolStripStatusLabel("就绪");
            bar = new ToolStripProgressBar { Width = 180, Visible = false };
            var btnNew = new ToolStripButton("新建账号");
            btnNew.Click += delegate { NewAccount(); };
            var btnDel = new ToolStripButton("删除账号");
            btnDel.Click += delegate { DeleteAccount(); };
            status.Items.AddRange(new ToolStripItem[] { lblStatus, bar, btnNew, btnDel });

            Controls.Add(split);
            AttachContextMenus();
            AttachDragDrop();
            Controls.Add(top);
            Controls.Add(bottom);
            Controls.Add(status);
        }

        private void FillTree(TreeNode node, string dir)
        {
            try
            {
                foreach (var d in Directory.GetDirectories(dir))
                {
                    var di = new DirectoryInfo(d);
                    if ((di.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden) continue;
                    var child = new TreeNode(di.Name) { Tag = d };
                    child.Nodes.Add(new TreeNode("...") { Tag = "lazy" });
                    node.Nodes.Add(child);
                }
            }
            catch { }
        }

        private static RItem Sel(ListView lv) { return lv.SelectedItems.Count > 0 ? lv.SelectedItems[0].Tag as RItem : null; }
        private static string Join(string a, string b) { if (string.IsNullOrEmpty(a)) return b; return a.TrimEnd('/') + "/" + b; }
        private string NormalizeRemote(string s) { return s == null ? "" : s.Trim(); }
        private string CurRemoteName() { return cboRemote.SelectedItem == null ? null : cboRemote.SelectedItem.ToString(); }
        private string CurRemoteFull()
        {
            var n = CurRemoteName();
            if (n == null) return null;
            if (remotePath.Length == 0) return n + ":";
            if (remotePath.IndexOf(':') >= 0) return remotePath;
            return n + ":" + remotePath.TrimStart('/');
        }

        private void Log(string s)
        {
            if (log.InvokeRequired) { log.BeginInvoke(new Action<string>(Log), new object[] { s }); return; }
            log.AppendText(DateTime.Now.ToString("HH:mm:ss ") + s + Environment.NewLine);
            log.SelectionStart = log.TextLength;
            log.ScrollToCaret();
        }

        private void SetStatus(string s)
        {
            if (lblStatus.GetCurrentParent() != null && lblStatus.Owner != null)
                lblStatus.Text = s;
        }

        private async void InitRemote()
        {
            var remotes = await Task.Run(() => Rclone.Remotes());
            cboRemote.Items.Clear();
            foreach (var r in remotes) cboRemote.Items.Add(r + ":");
            if (!File.Exists(Rclone.Exe))
            {
                Log("未找到 rclone.exe，把它放在 CloudShuttle.exe 同目录");
                lblStatus.Text = "缺少 rclone.exe";
                return;
            }
            if (cboRemote.Items.Count > 0) cboRemote.SelectedIndex = 0;
            if (cboLeft != null)
            {
                string cur = cboLeft.SelectedItem == null ? "本地" : cboLeft.SelectedItem.ToString();
                cboLeft.Items.Clear();
                cboLeft.Items.Add("本地磁盘");
                foreach (var r in remotes) cboLeft.Items.Add(r + ":");
                int idx = cboLeft.Items.IndexOf(cur);
                cboLeft.SelectedIndex = idx >= 0 ? idx : 0;
            }
            else { lblStatus.Text = "还没有账号，点状态栏「新建账号」"; Log("无远程账号，点击状态栏「新建账号」添加 WebDAV/S3/FTP/SFTP"); }
        }

        private void InitLocal()
        {
            treeLocal.Nodes.Clear();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                try
                {
                    var name = d.Name + (string.IsNullOrEmpty(d.VolumeLabel) ? "" : " (" + d.VolumeLabel + ")");
                    var n = new TreeNode(name) { Tag = d.RootDirectory.FullName };
                    n.Nodes.Add(new TreeNode("...") { Tag = "lazy" });
                    treeLocal.Nodes.Add(n);
                }
                catch { }
            }
            treeLocal.ExpandAll();
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            listLocal.Tag = home;
            LoadLocal(home);
        }

        private void LoadLocal(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            var dirs = new List<DirectoryInfo>();
            var files = new List<FileInfo>();
            try
            {
                foreach (var d in Directory.GetDirectories(dir)) dirs.Add(new DirectoryInfo(d));
                foreach (var f in Directory.GetFiles(dir)) files.Add(new FileInfo(f));
            }
            catch (Exception ex) { Log("列目录失败: " + ex.Message); return; }

            listLocal.BeginUpdate();
            listLocal.Items.Clear();
            foreach (var di in dirs)
            {
                var lvi = new ListViewItem(di.Name);
                lvi.SubItems.Add("");
                lvi.SubItems.Add(di.LastWriteTime.ToString("yyyy/MM/dd HH:mm"));
                lvi.Tag = new RItem { Name = di.Name, Path = di.FullName, IsDir = true, ModTime = di.LastWriteTime };
                listLocal.Items.Add(lvi);
            }
            foreach (var fi in files)
            {
                var lvi = new ListViewItem(fi.Name);
                lvi.SubItems.Add(SizeText(fi.Length));
                lvi.SubItems.Add(fi.LastWriteTime.ToString("yyyy/MM/dd HH:mm"));
                lvi.Tag = new RItem { Name = fi.Name, Path = fi.FullName, Size = fi.Length, ModTime = fi.LastWriteTime };
                listLocal.Items.Add(lvi);
            }
            listLocal.EndUpdate();
            lblStatus.Text = dir;
        }

        private void OpenLocal()
        {
            var it = Sel(listLocal);
            if (it == null) return;
            if (it.IsDir) { listLocal.Tag = it.Path; LoadLocal(it.Path); }
            else try { Process.Start(it.Path); } catch { }
        }

        private void GoUp()
        {
            if (remotePath.Length > 0)
            {
                int i = remotePath.TrimEnd('/').LastIndexOf('/');
                remotePath = i > 0 ? remotePath.Substring(0, i) : "";
                LoadRemote();
                return;
            }
            var dir = listLocal.Tag as string;
            if (string.IsNullOrEmpty(dir)) return;
            var parent = Directory.GetParent(dir);
            if (parent != null) { listLocal.Tag = parent.FullName; LoadLocal(parent.FullName); }
        }

        private async void LoadRemote()
        {
            if (cboRemote.SelectedItem == null) return;
            string full = CurRemoteFull();
            txtRemotePath.Text = full;
            lblStatus.Text = "加载中 " + full;
            var items = await Task.Run(() => Rclone.Ls(full));
            listRemote.BeginUpdate();
            listRemote.Items.Clear();
            foreach (var it in items)
            {
                var lvi = new ListViewItem(it.Name);
                lvi.SubItems.Add(it.IsDir ? "" : SizeText(it.Size));
                lvi.SubItems.Add(it.ModTime == default(DateTime) ? "" : it.ModTime.ToString("yyyy/MM/dd HH:mm"));
                lvi.Tag = it;
                listRemote.Items.Add(lvi);
            }
            listRemote.EndUpdate();
            lblStatus.Text = full + "  (" + items.Count + " 项)";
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
            if (listLocal.SelectedItems.Count == 0) { Log("先选左侧文件"); return; }
            var files = new List<string>();
            foreach (ListViewItem lvi in listLocal.SelectedItems)
            {
                var it = lvi.Tag as RItem;
                if (it != null) files.Add(it.Path);
            }
            UploadFiles(files.ToArray());
        }

        private void UploadFiles(string[] files)
        {
            var name = CurRemoteName();
            if (name == null) { Log("右边先选远程"); return; }
            string dst = CurRemoteFull();
            if (leftSource.Length > 0 && files.Length == 1 && files[0].StartsWith(leftSource))
            {
                string src = files[0];
                string baseName = src.Substring(src.LastIndexOf('/') + 1);
                Enqueue("云到云 " + baseName,
                    "copy " + Rclone.Quote(src) + " " + Rclone.Quote(dst.TrimEnd('/') + "/" + baseName)
                    + " --progress --stats 1s" + FastOpts.Flags(), true);
                return;
            }
            foreach (var f in files)
            {
                if (Directory.Exists(f))
                {
                    string baseName = Path.GetFileName(f.TrimEnd((char)92, (char)47));
                    Enqueue("上传目录 " + baseName, Rclone.Quote(f) + " " + Rclone.Quote(dst.TrimEnd((char)58) + ":" + joinRemote(remotePath, baseName)) + " --progress --stats 1s" + FastOpts.Flags(), true);
                }
                else if (File.Exists(f))
                {
                    string srcDir = Path.GetDirectoryName(f);
                    Enqueue("上传 " + Path.GetFileName(f), Rclone.Quote(srcDir) + " " + Rclone.Quote(dst) + " --include " + Rclone.Quote(Path.GetFileName(f)) + " --progress --stats 1s" + FastOpts.Flags(), true);
                }
            }
        }

        private static string joinRemote(string root, string name)
        {
            if (string.IsNullOrEmpty(root)) return "/" + name;
            return root.TrimEnd('/') + "/" + name;
        }

        private void DownloadSelection()
        {
            var it = Sel(listRemote);
            if (it == null) { Log("先选右侧文件"); return; }
            if (listRemote.SelectedItems.Count > 1)
            {
                string dstDir = leftSource.Length == 0
                    ? (listLocal.Tag as string ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
                    : CurLeftFull();
                string src = CurRemoteFull();
                Enqueue("下载 " + listRemote.SelectedItems.Count + " 项", Rclone.Quote(src) + " " + Rclone.Quote(dstDir) + " --progress --stats 1s" + FastOpts.Flags(), false);
                return;
            }
            DownloadItem(it);
        }

        private void DownloadItem(RItem it)
        {
            string src = CurRemoteFull();
            string dst = listLocal.Tag as string ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!it.IsDir) src = (src.EndsWith(":") ? src : src) + "/" + it.Name;
            if (it.IsDir) src = (src.EndsWith(":") ? src : src.TrimEnd('/'));
            Enqueue("下载 " + it.Name, Rclone.Quote(src) + " " + Rclone.Quote(dst) + " --progress --stats 1s" + FastOpts.Flags(), false);
        }

        private void NewRemoteDir()
        {
            if (CurRemoteName() == null) { Log("先选远程"); return; }
            var f = new InputForm("新建文件夹", "名称");
            if (f.ShowDialog() != DialogResult.OK || f.Value.Trim().Length == 0) return;
            string p = CurRemoteFull();
            string target = (p.EndsWith(":") ? p : p.TrimEnd('/')) + "/" + f.Value.Trim();
            Enqueue("新建 " + f.Value.Trim(), "mkdir " + Rclone.Quote(target), true);
        }

        private void DeleteRemote()
        {
            foreach (ListViewItem lvi in listRemote.SelectedItems)
            {
                var it = lvi.Tag as RItem;
                if (it == null) continue;
                if (MessageBox.Show("删除远程 " + it.Name + " ?", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                string p = CurRemoteFull();
                if (!p.EndsWith(":")) p = p.TrimEnd('/');
                Enqueue("删除 " + it.Name, "delete " + Rclone.Quote(p + "/" + it.Name), true);
            }
        }

        private void DeleteLocal()
        {
            foreach (ListViewItem lvi in listLocal.SelectedItems)
            {
                var it = lvi.Tag as RItem;
                if (it == null) continue;
                if (MessageBox.Show("删除本地 " + it.Name + " ?", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                try
                {
                    if (it.IsDir) Directory.Delete(it.Path, true);
                    else File.Delete(it.Path);
                }
                catch (Exception ex) { Log("删除失败: " + ex.Message); }
            }
            LoadLocal(listLocal.Tag as string);
        }

        private void DoSync()
        {
            var name = CurRemoteName();
            if (name == null) { Log("先选远程"); return; }
            string local = listLocal.Tag as string ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var dlg = new SyncForm(local, remotePath, name);
            if (dlg.ShowDialog() != DialogResult.OK) return;
            string args;
            if (dlg.Direction == "bisync")
                args = "bisync " + Rclone.Quote(dlg.LocalDir) + " " + Rclone.Quote(dlg.RemoteDir) + " --resync --progress --stats 1s";
            else if (dlg.Direction == "local2remote")
                args = "sync " + Rclone.Quote(dlg.LocalDir) + " " + Rclone.Quote(dlg.RemoteDir) + " --progress --stats 1s --transfers " + dlg.Transfers;
            else
                args = "sync " + Rclone.Quote(dlg.RemoteDir) + " " + Rclone.Quote(dlg.LocalDir) + " --progress --stats 1s --transfers " + dlg.Transfers;
            if (dlg.DryRun) args += " --dry-run";
            Enqueue("同步 " + (dlg.DryRun ? "(预演) " : "") + Path.GetFileName(dlg.LocalDir.TrimEnd('\\')), args, true);
        }

        private void DoMount()
        {
            var name = CurRemoteName();
            if (name == null) { Log("先选远程"); return; }
            var mf = new MountForm(name, remotePath);
            if (mf.ShowDialog(this) != DialogResult.OK) return;
            var p = mf.Plan;
            if (p.Mode == "auto")
            {
                p.Mode = EnsureWinFsp() ? "winfsp" : "webdav";
                if (p.Mode == "webdav") Log("驱动装不上，改用 WebDAV 网络驱动器：" + p.Drive);
            }
            if (p.Mode == "winfsp")
            {
                string a = "mount " + Rclone.Quote(p.Src) + " " + Rclone.Quote(p.Drive)
                    + " --vfs-cache-mode " + p.Cache + " --dir-cache-time 10s --volname CloudShuttle --buffer-size 32M --vfs-read-chunk-size 32M";
                if (p.ReadOnly) a += " --read-only";
                Enqueue("挂载 " + p.Drive + " ← " + p.Src, a, true, true);
            }
            else if (p.Mode == "webdav")
            {
                string serve = "serve webdav " + Rclone.Quote(p.Src) + " --addr 127.0.0.1:" + p.Port
                    + " --user " + p.User + " --pass " + p.Pass + (p.ReadOnly ? " --read-only" : "");
                Rclone.StartBackground(serve);
                Thread.Sleep(1500);
                string net = "net use " + p.Drive + " http://127.0.0.1:" + p.Port + " /user:" + p.User + " " + p.Pass + " /persistent:yes";
                var psi = new ProcessStartInfo("cmd.exe", "/c " + net) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var pr = Process.Start(psi))
                {
                    Log((pr.StandardOutput.ReadToEnd() + pr.StandardError.ReadToEnd()).Trim());
                    pr.WaitForExit();
                }
                Log("WebDAV 已挂到 " + p.Drive);
            }
            else if (p.Mode == "http")
            {
                Rclone.StartBackground("serve http " + Rclone.Quote(p.Src) + " --addr 127.0.0.1:" + p.Port);
                Log("只读 HTTP 服务: http://127.0.0.1:" + p.Port);
            }
            else if (p.Mode == "ftp")
            {
                Rclone.StartBackground("serve ftp " + Rclone.Quote(p.Src) + " --addr 127.0.0.1:" + p.Port
                    + " --user " + p.User + " --pass " + p.Pass);
                Log("FTP 服务: ftp://127.0.0.1:" + p.Port);
            }
            else if (p.Mode == "sftp")
            {
                Rclone.StartBackground("serve sftp " + Rclone.Quote(p.Src) + " --addr 127.0.0.1:" + p.Port
                    + " --user " + p.User + " --pass " + p.Pass);
                Log("SFTP 服务: sftp://127.0.0.1:" + p.Port);
            }
            if (p.AutoStart) WriteAutoStart(p);
        }

        private void WriteAutoStart(MountPlan p)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Microsoft", "Windows", "Start Menu", "Programs", "Startup");
                string bat = Path.Combine(dir, "CloudShuttle_" + p.Mode + "_" + p.Drive.Replace(":", "") + ".bat");
                var sb = new StringBuilder();
                sb.AppendLine("@echo off");
                if (p.Mode == "winfsp")
                    sb.AppendLine("start \"\" " + Rclone.Quote(Rclone.Exe) + " mount " + Rclone.Quote(p.Src) + " " + Rclone.Quote(p.Drive) + " --vfs-cache-mode " + p.Cache + " --dir-cache-time 10s");
                else if (p.Mode == "webdav")
                {
                    sb.AppendLine("start \"\" " + Rclone.Quote(Rclone.Exe) + " serve webdav " + Rclone.Quote(p.Src) + " --addr 127.0.0.1:" + p.Port + " --user " + p.User + " --pass " + p.Pass);
                    sb.AppendLine("timeout /t 3 >nul");
                    sb.AppendLine("net use " + p.Drive + " http://127.0.0.1:" + p.Port + " /user:" + p.User + " " + p.Pass + " /persistent:yes");
                }
                else
                    sb.AppendLine("start \"\" " + Rclone.Quote(Rclone.Exe) + " serve " + p.Mode + " " + Rclone.Quote(p.Src) + " --addr 127.0.0.1:" + p.Port);
                File.WriteAllText(bat, sb.ToString(), Encoding.Default);
                Log("开机自启已写入: " + bat);
            }
            catch (Exception ex) { Log("写自启失败: " + ex.Message); }
        }

        private void NewAccount()
        {
            var df = new DriverForm();
            if (df.ShowDialog(this) != DialogResult.OK || df.Selected == null) return;
            var drv = df.Selected;

            // OAuth 且没有必填字段：点一下就弹浏览器，和 Air Explorer 一样
            if (drv.OAuth && drv.Fields.Count == 0)
            {
                string autoName = drv.Id + DateTime.Now.ToString("HHmm");
                var of0 = new OAuthForm(drv, autoName);
                if (of0.ShowDialog(this) != DialogResult.OK) return;
                CreateRemote(drv, autoName, new Dictionary<string, string>(), of0.TokenJson);
                return;
            }

            var cf = new CredForm(drv, drv.Id + DateTime.Now.ToString("HHmm"));
            if (cf.ShowDialog(this) != DialogResult.OK) return;

            var vals = new Dictionary<string, string>(cf.Values);
            string token = null;
            if (drv.OAuth)
            {
                var of = new OAuthForm(drv, cf.RemoteName);
                if (of.ShowDialog(this) != DialogResult.OK) return;
                token = of.TokenJson;
            }
            CreateRemote(drv, cf.RemoteName, vals, token);
        }

        private void CreateRemote(Driver drv, string name, Dictionary<string, string> vals, string token)
        {
            if (token != null) vals["token"] = token;
            foreach (var kv in drv.Extra) if (!vals.ContainsKey(kv.Key)) vals[kv.Key] = kv.Value;

            Log(Rclone.Run(BuildCreate(name, drv, vals), 60000).Trim());

            // 企业版账号用 personal 会 401/404，自动换 business 重试一次
            if (drv.Type == "onedrive" || drv.Type == "drive")
            {
                string about = Rclone.Run("about " + name + ":", 30000);
                if (about.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0
                    && vals.ContainsKey("drive_type") && vals["drive_type"] == "personal")
                {
                    Log("个人版接入失败，按企业版重试…");
                    vals["drive_type"] = "business";
                    Rclone.Run("config delete " + name, 20000);
                    Log(Rclone.Run(BuildCreate(name, drv, vals), 60000).Trim());
                }
            }
            InitRemote();
            if (cboRemote.Items.Count > 0) cboRemote.SelectedIndex = 0;
        }

        private string BuildCreate(string name, Driver drv, Dictionary<string, string> vals)
        {
            var sb = new StringBuilder();
            sb.Append("config create ").Append(name).Append(" ").Append(drv.Type);
            foreach (var kv in vals)
            {
                if (kv.Value == null || kv.Value.Length == 0) continue;
                sb.Append(" ").Append(kv.Key).Append("=").Append(Rclone.Quote(kv.Value));
            }
            return sb.ToString();
        }

        private void StartConfig(string name)
        {
            try
            {
                var psi = new ProcessStartInfo(Rclone.Exe, "config reconnect " + name + ":")
                {
                    UseShellExecute = true,
                    CreateNoWindow = false
                };
                Process.Start(psi);
            }
            catch (Exception ex) { Log("打开授权失败: " + ex.Message); }
        }

        private void DeleteAccount()
        {
            var name = CurRemoteName();
            if (name == null) return;
            if (MessageBox.Show("删除账号 " + name + " ?", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            Log(Rclone.Run("config delete " + name, 30000).Trim());
            InitRemote();
        }

        private void Enqueue(string title, string args, bool refreshAfter)
        {
            Enqueue(title, args, refreshAfter, false);
        }

        private void Enqueue(string title, string args, bool refreshAfter, bool longRunning)
        {
            var t = new Task2 { Title = title, Args = args };
            var lvi = new ListViewItem(title);
            lvi.SubItems.Add("等待");
            lvi.SubItems.Add("");
            t.Row = lvi;
            lvi.Tag = t;
            queue.Items.Add(lvi);
            lock (tLock) tasks.Add(t);
            Log("rclone " + args);
            Pump(refreshAfter);
        }

        private async void Pump(bool refreshAfter)
        {
            if (paused) return;
            Task2 job = null;
            lock (tLock)
            {
                if (active >= MaxParallel) return;
                foreach (var t in tasks)
                {
                    if (t.State == "等待") { job = t; t.State = "运行中"; break; }
                }
            }
            if (job == null) return;
            Interlocked.Increment(ref active);
            var j = job;
            j.Row.SubItems[1].Text = "运行中";
            await Task.Run(() => Execute(j));
            Interlocked.Decrement(ref active);
            if (refreshAfter) LoadRemote();
            Pump(false);
        }

        private void Execute(Task2 j)
        {
            var psi = new ProcessStartInfo(Rclone.Exe, j.Args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            try
            {
                using (var p = Process.Start(psi))
                {
                    j.Proc = p;
                    var errTask = Task.Run(() =>
                    {
                        string line;
                        while ((line = p.StandardError.ReadLine()) != null)
                        {
                            var l = line.Replace("\r", "");
                            if (l.IndexOf("Transferred:") >= 0 || l.IndexOf("ETA") >= 0 || l.IndexOf("%") >= 0)
                                SetRow(j, l);
                        }
                    });
                    string so;
                    while ((so = p.StandardOutput.ReadLine()) != null)
                    {
                        var l = so.Replace("\r", "");
                        if (l.Trim().Length > 0) Log("  " + l);
                    }
                    errTask.Wait(2000);
                    p.WaitForExit();
                    bool ok = p.ExitCode == 0;
                    j.State = ok ? "完成" : (j.Cancel ? "已取消" : "失败");
                    SetRow(j, ok ? "" : ("exit " + p.ExitCode));
                    if (!ok && !j.Cancel)
                    {
                        // 失败时把 stderr 尾部写进日志，便于排查
                    }
                }
            }
            catch (Exception ex)
            {
                j.State = "失败";
                SetRow(j, ex.Message);
                Log("执行失败: " + ex.Message);
            }
        }

        private void SetRow(Task2 j, string detail)
        {
            j.Detail = detail;
            try
            {
                if (j.Row.ListView != null)
                {
                    j.Row.ListView.BeginInvoke(new Action(() =>
                    {
                        j.Row.SubItems[1].Text = j.State;
                        j.Row.SubItems[2].Text = Trim(detail, 90);
                    }));
                }
            }
            catch { }
        }

        private void SetRow(Task2 j, string detail, bool stateOnly) { SetRow(j, detail); }

        private void CancelSelected()
        {
            if (queue.SelectedItems.Count == 0) return;
            var t = queue.SelectedItems[0].Tag as Task2;
            if (t == null) return;
            t.Cancel = true;
            if (t.Proc != null && !t.Proc.HasExited)
            {
                try { t.Proc.Kill(); } catch { }
                t.State = "已取消";
                SetRow(t, "");
            }
        }

        private static string Trim(string s, int max)
        {
            s = s.Replace("\r", "").Replace("\t", " ");
            if (s.Length > max) s = s.Substring(0, max) + "…";
            return s;
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate (object s, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(e.Exception.ToString(), "云梭 错误");
            };
            Application.Run(new MainForm());
        }
    }

    public class InputForm : Form
    {
        public string Value;
        private TextBox txt;

        public InputForm(string title, string label)
        {
            Init(title, label, "");
        }

        public InputForm(string title, string label, string def)
        {
            Init(title, label, def);
        }

        private void Init(string title, string label, string def)
        {
            Text = title;
            Width = 380; Height = 160;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Controls.Add(new Label { Text = label, Left = 16, Top = 20, Width = 320 });
            txt = new TextBox { Left = 16, Top = 48, Width = 330, Text = def ?? "" };
            var ok = new Button { Text = "确定", Left = 180, Top = 84, Width = 78, DialogResult = DialogResult.OK };
            var no = new Button { Text = "取消", Left = 266, Top = 84, Width = 78, DialogResult = DialogResult.Cancel };
            ok.Click += delegate { Value = txt.Text; };
            Controls.AddRange(new Control[] { txt, ok, no });
            AcceptButton = ok;
            CancelButton = no;
        }
    }
}
