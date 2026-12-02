using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CloudShuttle
{
    public class DriverField
    {
        public string Key;
        public string Label;
        public string Default;
        public bool Secret;
        public string Hint;

        public DriverField(string key, string label, string def, bool secret, string hint)
        {
            Key = key; Label = label; Default = def ?? ""; Secret = secret; Hint = hint;
        }
    }

    public class Driver
    {
        public string Id;
        public string Title;
        public string Type;          // rclone backend name
        public string Category;      // 网盘 / 对象存储 / 协议 / 局域网
        public string Color;         // 卡片主色
        public string Short;         // 卡片上的两个字母
        public string Hint;
        public bool OAuth;
        public Dictionary<string, string> Extra = new Dictionary<string, string>(); // 固定参数
        public List<DriverField> Fields = new List<DriverField>();
    }

    public static class DriverCatalog
    {
        public static readonly List<Driver> All = new List<Driver>();

        static DriverCatalog()
        {
            // ---------- 网盘 ----------
            var od = new Driver
            {
                Id = "onedrive", Title = "OneDrive", Type = "onedrive", Category = "网盘",
                Color = "#0078D4", Short = "OD", OAuth = true,
                Hint = "微软 OneDrive，支持个人版与企业/学校版。授权时会弹出浏览器登录。"
            };
            od.Fields.Add(new DriverField("drive_type", "账号类型 personal / business", "personal", false,
                "个人版填 personal，企业或学校账号填 business；教育版填 business"));
            od.Fields.Add(new DriverField("region", "区域 global / cn", "global", false, "世纪互联版填 cn"));
            All.Add(od);

            var gd = new Driver
            {
                Id = "drive", Title = "Google Drive", Type = "drive", Category = "网盘",
                Color = "#1FA463", Short = "GD", OAuth = true,
                Hint = "谷歌云端硬盘，需要能访问 Google 的网络环境。"
            };
            All.Add(gd);

            var dbx = new Driver
            {
                Id = "dropbox", Title = "Dropbox", Type = "dropbox", Category = "网盘",
                Color = "#0061FF", Short = "DB", OAuth = true,
                Hint = "Dropbox，授权时浏览器登录。"
            };
            All.Add(dbx);

            var box = new Driver
            {
                Id = "box", Title = "Box", Type = "box", Category = "网盘",
                Color = "#0061D5", Short = "BX", OAuth = true,
                Hint = "Box 企业网盘。"
            };
            All.Add(box);

            var pcl = new Driver
            {
                Id = "pcloud", Title = "pCloud", Type = "pcloud", Category = "网盘",
                Color = "#21B9C7", Short = "PC",
                Hint = "pCloud，用账号密码直接登录，无需浏览器。"
            };
            pcl.Fields.Add(new DriverField("user", "邮箱", "", false, ""));
            pcl.Fields.Add(new DriverField("pass", "密码", "", true, ""));
            All.Add(pcl);

            var mega = new Driver
            {
                Id = "mega", Title = "MEGA", Type = "mega", Category = "网盘",
                Color = "#D9272E", Short = "MG",
                Hint = "MEGA，账号密码登录。"
            };
            mega.Fields.Add(new DriverField("user", "邮箱", "", false, ""));
            mega.Fields.Add(new DriverField("pass", "密码", "", true, ""));
            All.Add(mega);

            var yd = new Driver
            {
                Id = "yandex", Title = "Yandex Disk", Type = "yandex", Category = "网盘",
                Color = "#FC3F1D", Short = "YD", OAuth = true,
                Hint = "Yandex 云盘。"
            };
            All.Add(yd);

            var sf = new Driver
            {
                Id = "sharepoint", Title = "SharePoint", Type = "sharepoint", Category = "网盘",
                Color = "#038387", Short = "SP", OAuth = true,
                Hint = "SharePoint 文档库，需填站点地址。"
            };
            sf.Fields.Add(new DriverField("url", "站点地址 https://xxx.sharepoint.com", "", false, ""));
            All.Add(sf);

            // ---------- 对象存储 ----------
            var s3 = new Driver
            {
                Id = "s3", Title = "Amazon S3", Type = "s3", Category = "对象存储",
                Color = "#FF9900", Short = "S3",
                Hint = "AWS S3，也可用于任何 S3 兼容存储。"
            };
            s3.Extra["provider"] = "AWS";
            s3.Fields.Add(new DriverField("access_key_id", "Access Key", "", false, ""));
            s3.Fields.Add(new DriverField("secret_access_key", "Secret Key", "", true, ""));
            s3.Fields.Add(new DriverField("region", "区域", "us-east-1", false, ""));
            All.Add(s3);

            var ali = new Driver
            {
                Id = "alioss", Title = "阿里云 OSS", Type = "s3", Category = "对象存储",
                Color = "#FF6A00", Short = "AL",
                Hint = "阿里云对象存储，Endpoint 形如 oss-cn-hangzhou.aliyuncs.com。"
            };
            ali.Extra["provider"] = "Alibaba";
            ali.Fields.Add(new DriverField("access_key_id", "AccessKey ID", "", false, ""));
            ali.Fields.Add(new DriverField("secret_access_key", "AccessKey Secret", "", true, ""));
            ali.Fields.Add(new DriverField("endpoint", "Endpoint", "oss-cn-hangzhou.aliyuncs.com", false, ""));
            All.Add(ali);

            var cos = new Driver
            {
                Id = "tencentcos", Title = "腾讯云 COS", Type = "s3", Category = "对象存储",
                Color = "#0052D9", Short = "TC",
                Hint = "腾讯云对象存储，Endpoint 形如 cos.ap-guangzhou.myqcloud.com。"
            };
            cos.Extra["provider"] = "TencentCOS";
            cos.Fields.Add(new DriverField("access_key_id", "SecretId", "", false, ""));
            cos.Fields.Add(new DriverField("secret_access_key", "SecretKey", "", true, ""));
            cos.Fields.Add(new DriverField("endpoint", "Endpoint", "cos.ap-guangzhou.myqcloud.com", false, ""));
            All.Add(cos);

            var qn = new Driver
            {
                Id = "qiniu", Title = "七牛云", Type = "s3", Category = "对象存储",
                Color = "#00AAE7", Short = "QN",
                Hint = "七牛 Kodo，Endpoint 形如 s3-cn-east-1.qiniucs.com。"
            };
            qn.Extra["provider"] = "Qiniu";
            qn.Fields.Add(new DriverField("access_key_id", "AccessKey", "", false, ""));
            qn.Fields.Add(new DriverField("secret_access_key", "SecretKey", "", true, ""));
            qn.Fields.Add(new DriverField("endpoint", "Endpoint", "s3-cn-east-1.qiniucs.com", false, ""));
            All.Add(qn);

            var b2 = new Driver
            {
                Id = "b2", Title = "Backblaze B2", Type = "b2", Category = "对象存储",
                Color = "#E21E29", Short = "B2",
                Hint = "Backblaze B2 云存储。"
            };
            b2.Fields.Add(new DriverField("account", "Account ID", "", false, ""));
            b2.Fields.Add(new DriverField("key", "Application Key", "", true, ""));
            All.Add(b2);

            var az = new Driver
            {
                Id = "azureblob", Title = "Azure Blob", Type = "azureblob", Category = "对象存储",
                Color = "#0078D4", Short = "AZ",
                Hint = "Azure 存储账户。"
            };
            az.Fields.Add(new DriverField("account", "存储账户名", "", false, ""));
            az.Fields.Add(new DriverField("key", "访问密钥", "", true, ""));
            All.Add(az);

            // ---------- 协议 ----------
            var wd = new Driver
            {
                Id = "webdav", Title = "WebDAV", Type = "webdav", Category = "协议",
                Color = "#6B4FBB", Short = "WD",
                Hint = "通用 WebDAV：Nextcloud、ownCloud、群晖、坚果云、InfiniCLOUD 都能用。"
            };
            wd.Fields.Add(new DriverField("url", "地址 https://", "https://", false, ""));
            wd.Fields.Add(new DriverField("vendor", "供应商", "other", false, "owncloud / nextcloud / sharepoint / other"));
            wd.Fields.Add(new DriverField("user", "用户名", "", false, ""));
            wd.Fields.Add(new DriverField("pass", "密码", "", true, ""));
            All.Add(wd);

            var ftp = new Driver
            {
                Id = "ftp", Title = "FTP", Type = "ftp", Category = "协议",
                Color = "#8A8A8A", Short = "FT",
                Hint = "FTP 明文传输，仅建议局域网或可信网络使用。"
            };
            ftp.Fields.Add(new DriverField("host", "主机", "", false, ""));
            ftp.Fields.Add(new DriverField("port", "端口", "21", false, ""));
            ftp.Fields.Add(new DriverField("user", "用户名", "", false, ""));
            ftp.Fields.Add(new DriverField("pass", "密码", "", true, ""));
            All.Add(ftp);

            var sftp = new Driver
            {
                Id = "sftp", Title = "SFTP", Type = "sftp", Category = "协议",
                Color = "#4B8BBE", Short = "SF",
                Hint = "SFTP 走 SSH，密码与私钥二选一。"
            };
            sftp.Fields.Add(new DriverField("host", "主机", "", false, ""));
            sftp.Fields.Add(new DriverField("port", "端口", "22", false, ""));
            sftp.Fields.Add(new DriverField("user", "用户名", "", false, ""));
            sftp.Fields.Add(new DriverField("pass", "密码", "", true, ""));
            sftp.Fields.Add(new DriverField("key_file", "私钥路径", "", false, "留空则用密码"));
            All.Add(sftp);

            var smb = new Driver
            {
                Id = "smb", Title = "SMB / 共享", Type = "smb", Category = "局域网",
                Color = "#00A4EF", Short = "SM",
                Hint = "Windows 共享目录，填主机名或 IP。"
            };
            smb.Fields.Add(new DriverField("host", "主机", "", false, ""));
            smb.Fields.Add(new DriverField("user", "用户名", "", false, ""));
            smb.Fields.Add(new DriverField("pass", "密码", "", true, ""));
            All.Add(smb);

            var loc = new Driver
            {
                Id = "local", Title = "本地目录", Type = "local", Category = "局域网",
                Color = "#5C5C5C", Short = "LC",
                Hint = "把本地任意目录当远程用，方便左右对照。"
            };
            loc.Fields.Add(new DriverField("path", "根目录", "C:\\", false, ""));
            All.Add(loc);
        }

        public static Driver Get(string id)
        {
            foreach (var d in All) if (d.Id == id) return d;
            return null;
        }
    }

    public class DriverForm : Form
    {
        public Driver Selected;

        public DriverForm()
        {
            Text = "添加网盘";
            Width = 720; Height = 620;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            var head = new Label
            {
                Text = "选择一个网盘或存储类型，下一步填参数",
                Left = 16, Top = 12, Width = 400, Height = 24,
                Font = new Font("Microsoft YaHei", 10f, FontStyle.Bold)
            };

            var flow = new FlowLayoutPanel
            {
                Left = 12, Top = 44, Width = 690, Height = 520,
                AutoScroll = true, FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true, Padding = new Padding(4)
            };

            foreach (var d in DriverCatalog.All)
            {
                var card = new Button
                {
                    Width = 158, Height = 84, Margin = new Padding(6),
                    Text = d.Short + "\n" + d.Title,
                    TextAlign = ContentAlignment.MiddleCenter,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    Font = new Font("Microsoft YaHei", 9f),
                    Tag = d
                };
                card.Paint += DrawCard;
                card.Click += delegate (object s, EventArgs e)
                {
                    Selected = ((Button)s).Tag as Driver;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                flow.Controls.Add(card);
            }

            var lblCat = new Label
            {
                Left = 16, Top = 570, Width = 660, Height = 20,
                ForeColor = Color.DimGray,
                Text = "网盘 / 对象存储 / 协议 / 局域网 共 " + DriverCatalog.All.Count + " 种；带 OAuth 的会在浏览器里登录授权。"
            };

            Controls.Add(head);
            Controls.Add(flow);
            Controls.Add(lblCat);
        }

        private void DrawCard(object sender, PaintEventArgs e)
        {
            var b = (Button)sender;
            var d = b.Tag as Driver;
            if (d == null) return;
            Color c;
            try { c = ColorTranslator.FromHtml(d.Color); } catch { c = Color.SteelBlue; }
            var r = new Rectangle(0, 0, 8, b.Height);
            using (var br = new SolidBrush(c)) e.Graphics.FillRectangle(br, r);
            using (var br2 = new SolidBrush(c))
            {
                var badge = new Rectangle(18, 14, 34, 34);
                e.Graphics.FillEllipse(br2, badge);
                using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
                using (var wb = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString(d.Short, f, wb, badge, sf);
                }
            }
        }
    }

    public class CredForm : Form
    {
        public string RemoteName;
        public Dictionary<string, string> Values = new Dictionary<string, string>();

        private TextBox txtName;
        private TableLayoutPanel grid;
        private readonly Dictionary<string, TextBox> boxes = new Dictionary<string, TextBox>();
        private readonly Driver drv;

        public CredForm(Driver d, string suggestName)
        {
            drv = d;
            Text = "添加 " + d.Title;
            Width = 540; Height = 200 + Math.Min(300, (d.Fields.Count + 1) * 40 + 60);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            var l0 = new Label { Text = "名称", Left = 16, Top = 18, Width = 90, Height = 22 };
            txtName = new TextBox { Left = 110, Top = 15, Width = 260, Text = suggestName };

            grid = new TableLayoutPanel
            {
                Left = 16, Top = 50, Width = 500, Height = Math.Max(80, (d.Fields.Count) * 34 + 40),
                ColumnCount = 2, AutoScroll = true
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));

            foreach (var f in d.Fields)
            {
                var l = new Label { Text = f.Label, Width = 145, Height = 22, TextAlign = ContentAlignment.MiddleLeft };
                var t = new TextBox { Width = 330, Text = f.Default };
                if (f.Secret) t.UseSystemPasswordChar = true;
                boxes[f.Key] = t;
                grid.Controls.Add(l);
                grid.Controls.Add(t);
            }

            int y = 50 + grid.Height + 8;
            var hint = new Label
            {
                Left = 16, Top = y, Width = 500, Height = 44,
                ForeColor = Color.DimGray, Text = d.Hint
            };

            var ok = new Button { Text = "确定", Left = 340, Top = y + 52, Width = 80 };
            ok.Click += delegate
            {
                string n = txtName.Text.Trim();
                if (n.Length == 0) { MessageBox.Show("名称不能为空"); return; }
                if (n.IndexOf(' ') >= 0) { MessageBox.Show("名称不能包含空格"); return; }
                RemoteName = n;
                Values.Clear();
                foreach (var kv in boxes)
                {
                    string v = kv.Value.Text.Trim();
                    if (v.Length == 0) continue;
                    foreach (var f in drv.Fields)
                        if (f.Key == kv.Key && f.Secret) v = Rclone.Obscure(v);
                    Values[kv.Key] = v;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            var cancel = new Button { Text = "取消", Left = 426, Top = y + 52, Width = 80, DialogResult = DialogResult.Cancel };

            Controls.AddRange(new Control[] { l0, txtName, grid, hint, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    public class OAuthForm : Form
    {
        public string TokenJson;

        private TextBox log;
        private Button btnCancel;
        private string name;
        private Driver drv;

        public OAuthForm(Driver d, string remoteName)
        {
            drv = d; name = remoteName;
            Text = "授权 " + d.Title;
            Width = 640; Height = 420;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false;

            var lbl = new Label
            {
                Left = 16, Top = 12, Width = 600, Height = 44,
                Text = "浏览器会自动打开，请登录并点「允许」。如果浏览器没弹出，复制下面日志里的链接手动打开。"
            };
            log = new TextBox
            {
                Left = 16, Top = 60, Width = 600, Height = 280,
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(28, 28, 30), ForeColor = Color.Gainsboro,
                Font = new Font("Consolas", 9)
            };
            btnCancel = new Button { Text = "取消授权", Left = 536, Top = 348, Width = 80 };
            btnCancel.Click += delegate { Close(); };

            Controls.Add(lbl); Controls.Add(log); Controls.Add(btnCancel);
            Shown += delegate { Start(); };
        }

        private void Append(string s)
        {
            if (log.InvokeRequired) { log.BeginInvoke(new Action<string>(Append), new object[] { s }); return; }
            log.AppendText(s + Environment.NewLine);
            log.SelectionStart = log.TextLength;
            log.ScrollToCaret();
        }

        private async void Start()
        {
            Append("rclone authorize " + drv.Type);
            string extraJson = BuildExtraJson();
            string args = "authorize " + Rclone.Quote(drv.Type) + (extraJson.Length > 0 ? " " + Rclone.Quote(extraJson) : "");
            var psi = new ProcessStartInfo(Rclone.Exe, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            string output = "";
            await Task.Run(() =>
            {
                using (var p = Process.Start(psi))
                {
                    var sb = new StringBuilder();
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        sb.AppendLine(line);
                        Append(line);
                        if (line.IndexOf("http://127.0.0.1") >= 0 || line.IndexOf("https://login") >= 0 || line.IndexOf("Expected") >= 0)
                            Append("  ↑ 复制上面这个链接到浏览器");
                    }
                    p.WaitForExit();
                    output = sb.ToString();
                }
            });
            var m = Regex.Match(output, "\\{\"access_token\".*\\}");
            if (m.Success)
            {
                TokenJson = m.Value;
                Append("");
                Append("授权成功，正在写入配置…");
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                Append("");
                Append("没有拿到 token。可能超时或浏览器未完成登录。");
                btnCancel.Text = "关闭";
            }
        }

        private string BuildExtraJson()
        {
            var parts = new List<string>();
            foreach (var kv in drv.Extra)
                parts.Add("\\\"" + kv.Key + "\\\":\\\"" + kv.Value + "\\\"");
            foreach (var f in drv.Fields)
            {
                if (!f.Secret) continue;
                // 授权阶段通常不需要密码，跳过
            }
            foreach (var f in drv.Fields)
            {
                if (f.Key == "drive_type" || f.Key == "region")
                {
                    // 由 CredForm 的值决定，这里留空由外层拼接
                }
            }
            if (parts.Count == 0) return "";
            return "{" + string.Join(",", parts.ToArray()) + "}";
        }
    }
}

namespace CloudShuttle
{
    public class MountPlan
    {
        public string Mode;      // winfsp / webdav / http / ftp / sftp
        public string Drive;     // X:
        public string Src;       // remote:path
        public string Cache;     // off/minimal/writes/full
        public bool ReadOnly;
        public bool AutoStart;
        public int Port;
        public string User = "ae";
        public string Pass = "ae123";
    }

    public class MountForm : Form
    {
        public MountPlan Plan = new MountPlan();

        private ComboBox cboMode, cboDrive, cboCache;
        private CheckBox chkRo, chkAuto;
        private TextBox txtSrc, txtPort;

        public MountForm(string remoteName, string remotePath)
        {
            Text = "挂载云盘";
            Width = 560; Height = 400;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            int y = 16;
            Controls.Add(new Label { Text = "远程路径", Left = 16, Top = y + 3, Width = 80 });
            txtSrc = new TextBox { Left = 100, Top = y, Width = 420, Text = remoteName + ":" + (remotePath ?? "") };
            Controls.Add(txtSrc);
            y += 36;

            Controls.Add(new Label { Text = "挂载方式", Left = 16, Top = y + 3, Width = 80 });
            cboMode = new ComboBox { Left = 100, Top = y, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };
            cboMode.Items.AddRange(new object[] {
                "WinFsp 虚拟盘（真正的盘符，需装 WinFsp 驱动）",
                "WebDAV 网络驱动器（系统原生，net use 映射）",
                "只读 HTTP 服务（浏览器/播放器直接访问）",
                "FTP 服务（给其他软件当 FTP 用）",
                "SFTP 服务（给其他软件当 SFTP 用）"
            });
            cboMode.SelectedIndex = 0;
            Controls.Add(cboMode);
            y += 36;

            Controls.Add(new Label { Text = "盘符", Left = 16, Top = y + 3, Width = 80 });
            cboDrive = new ComboBox { Left = 100, Top = y, Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
            for (char c = 'D'; c <= 'Z'; c++) cboDrive.Items.Add(c + ":");
            cboDrive.SelectedIndex = 3;
            Controls.Add(cboDrive);

            Controls.Add(new Label { Text = "缓存", Left = 220, Top = y + 3, Width = 40 });
            cboCache = new ComboBox { Left = 262, Top = y, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            cboCache.Items.AddRange(new object[] { "off", "minimal", "writes", "full" });
            cboCache.SelectedIndex = 2;
            Controls.Add(cboCache);
            y += 36;

            Controls.Add(new Label { Text = "端口", Left = 16, Top = y + 3, Width = 80 });
            txtPort = new TextBox { Left = 100, Top = y, Width = 80, Text = "18080" };
            Controls.Add(txtPort);
            y += 40;

            chkRo = new CheckBox { Text = "只读挂载", Left = 100, Top = y, Width = 160 };
            chkAuto = new CheckBox { Text = "开机自动挂载", Left = 270, Top = y, Width = 160 };
            chkAuto.Checked = true;
            Controls.Add(chkRo); Controls.Add(chkAuto);
            y += 40;

            var hint = new Label
            {
                Left = 16, Top = y, Width = 510, Height = 44, ForeColor = Color.DimGray,
                Text = "WinFsp 方式需要先装 WinFsp（github.com/winfsp/winfsp/releases 的 msi）。WebDAV 方式不需要任何驱动，Windows 原生支持。"
            };
            Controls.Add(hint);

            var ok = new Button { Text = "开始挂载", Left = 330, Top = y + 56, Width = 90 };
            ok.Click += delegate
            {
                Plan.Src = txtSrc.Text.Trim();
                Plan.Mode = new string[] { "winfsp", "webdav", "http", "ftp", "sftp" }[cboMode.SelectedIndex];
                Plan.Drive = cboDrive.Text;
                Plan.Cache = cboCache.Text;
                Plan.ReadOnly = chkRo.Checked;
                Plan.AutoStart = chkAuto.Checked;
                int p; if (!int.TryParse(txtPort.Text.Trim(), out p)) p = 18080;
                Plan.Port = p;
                if (Plan.Src.Length == 0) { MessageBox.Show("远程路径不能为空"); return; }
                DialogResult = DialogResult.OK;
                Close();
            };
            var cancel = new Button { Text = "取消", Left = 426, Top = y + 56, Width = 90, DialogResult = DialogResult.Cancel };
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
        }
    }
}

namespace CloudShuttle
{
    public static class FastOpts
    {
        public static int Transfers = 8;
        public static int Streams = 8;
        public static string Cutoff = "64M";
        public static string Buffer = "32M";
        public static string Chunk = "64M";
        public static int UploadConcurrency = 8;
        public static string BwLimit = "";

        public static string Flags()
        {
            return " --transfers " + Transfers
                 + " --checkers 16"
                 + " --buffer-size " + Buffer
                 + " --multi-thread-streams " + Streams
                 + " --multi-thread-cutoff " + Cutoff
                 + " --s3-chunk-size " + Chunk
                 + " --s3-upload-concurrency " + UploadConcurrency
                 + " --drive-chunk-size " + Chunk
                 + " --onedrive-chunk-size " + Chunk
                 + " --low-level-retries 10 --retries 3";
        }

        public static string Summary()
        {
            return "并发 " + Transfers + " · 分片线程 " + Streams + " · 分片 " + Cutoff
                 + " · 缓冲 " + Buffer + " · 上传块 " + Chunk;
        }
    }

    public class FastForm : Form
    {
        public FastForm()
        {
            Text = "传输加速";
            Width = 460; Height = 340;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            int y = 16;
            Func<string, NumericUpDown, Label> row = delegate (string label, NumericUpDown num)
            {
                Controls.Add(new Label { Text = label, Left = 16, Top = y + 3, Width = 180 });
                num.Left = 200; num.Top = y; num.Width = 90;
                Controls.Add(num);
                y += 34;
                return null;
            };

            var nT = new NumericUpDown { Minimum = 1, Maximum = 32, Value = FastOpts.Transfers };
            var nS = new NumericUpDown { Minimum = 1, Maximum = 32, Value = FastOpts.Streams };
            var nU = new NumericUpDown { Minimum = 1, Maximum = 32, Value = FastOpts.UploadConcurrency };
            Controls.Add(new Label { Text = "同时传输文件数", Left = 16, Top = y + 3, Width = 180 }); nT.Left = 200; nT.Top = y; nT.Width = 90; Controls.Add(nT); y += 34;
            Controls.Add(new Label { Text = "大文件分片线程数", Left = 16, Top = y + 3, Width = 180 }); nS.Left = 200; nS.Top = y; nS.Width = 90; Controls.Add(nS); y += 34;
            Controls.Add(new Label { Text = "上传块并发数", Left = 16, Top = y + 3, Width = 180 }); nU.Left = 200; nU.Top = y; nU.Width = 90; Controls.Add(nU); y += 34;

            var cbCut = new ComboBox { Left = 200, Top = y, Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
            cbCut.Items.AddRange(new object[] { "16M", "32M", "64M", "128M" });
            cbCut.SelectedItem = FastOpts.Cutoff;
            Controls.Add(new Label { Text = "分片阈值", Left = 16, Top = y + 3, Width = 180 });
            Controls.Add(cbCut);
            y += 34;

            var cbBw = new TextBox { Left = 200, Top = y, Width = 90, Text = FastOpts.BwLimit };
            Controls.Add(new Label { Text = "限速（如 10M，空=不限）", Left = 16, Top = y + 3, Width = 180 });
            Controls.Add(cbBw);
            y += 34;
            var cbBuf = new ComboBox { Left = 200, Top = y, Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
            cbBuf.Items.AddRange(new object[] { "16M", "32M", "64M", "128M" });
            cbBuf.SelectedItem = FastOpts.Buffer;
            Controls.Add(new Label { Text = "内存缓冲", Left = 16, Top = y + 3, Width = 180 });
            Controls.Add(cbBuf);
            y += 40;

            var hint = new Label
            {
                Left = 16, Top = y, Width = 420, Height = 40, ForeColor = Color.DimGray,
                Text = "阈值以上的文件会切成多片并行下载/上传；并发越高越快，也越吃带宽和内存。"
            };
            Controls.Add(hint);

            var ok = new Button { Text = "确定", Left = 240, Top = y + 48, Width = 80 };
            ok.Click += delegate
            {
                FastOpts.Transfers = (int)nT.Value;
                FastOpts.Streams = (int)nS.Value;
                FastOpts.UploadConcurrency = (int)nU.Value;
                FastOpts.Cutoff = cbCut.Text;
                FastOpts.Buffer = cbBuf.Text;
                FastOpts.Chunk = cbCut.Text;
                FastOpts.BwLimit = cbBw.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };
            var no = new Button { Text = "取消", Left = 330, Top = y + 48, Width = 80, DialogResult = DialogResult.Cancel };
            Controls.Add(ok); Controls.Add(no);
            AcceptButton = ok; CancelButton = no;
        }
    }
}
