using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CloudShuttle
{
    public partial class MainForm
    {
        // ---------- 剪贴板与右键菜单 ----------
        private static readonly List<string> clipRemote = new List<string>();
        private static readonly List<string> clipLocal = new List<string>();
        private ToolStripMenuItem miPaste;
        private static bool paused = false;

        private void TogglePause()
        {
            paused = !paused;
            Log(paused ? "队列已暂停（新任务排队，不启动）" : "队列已恢复");
            if (!paused) Pump(false);
        }

        private void AttachDragDrop()
        {
            listLocal.AllowDrop = true;
            listLocal.DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            listLocal.DragDrop += delegate (object s, DragEventArgs e)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) UploadFiles(files);
            };
        }

        private void AttachContextMenus()
        {
            var rm = new ContextMenuStrip();
            rm.Items.Add("下载到…", null, delegate { DownloadSelection(); });
            rm.Items.Add("下载到指定目录…", null, delegate
            {
                var fbd = new FolderBrowserDialog();
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                foreach (ListViewItem lvi in listRemote.SelectedItems)
                {
                    var it = lvi.Tag as RItem;
                    if (it == null) continue;
                    DownloadTo(remotePath.TrimEnd('/') + "/" + it.Name, Path.Combine(fbd.SelectedPath, it.Name), it.IsDir);
                }
            });
            rm.Items.Add(new ToolStripSeparator());
            rm.Items.Add("复制", null, delegate
            {
                clipRemote.Clear();
                foreach (ListViewItem lvi in listRemote.SelectedItems)
                {
                    var it = lvi.Tag as RItem;
                    if (it != null) clipRemote.Add(it.Path);
                }
                Log("已复制 " + clipRemote.Count + " 项");
            });
            miPaste = new ToolStripMenuItem("粘贴", null, delegate { PasteRemote(); });
            rm.Items.Add(miPaste);
            rm.Items.Add("重命名", null, delegate { RenameRemote(); });
            rm.Items.Add("删除", null, delegate { DeleteSelection(); });
            rm.Items.Add("新建文件夹", null, delegate { NewRemoteDir(); });
            rm.Items.Add(new ToolStripSeparator());
            rm.Items.Add("分享链接", null, delegate { ShareLink(); });
            rm.Items.Add("复制链接", null, delegate
            {
                var it = listRemote.FocusedItem == null ? null : listRemote.FocusedItem.Tag as RItem;
                if (it != null) Clipboard.SetText(it.Path);
            });
            rm.Items.Add("大小统计", null, delegate { ShowSize(); });
            rm.Items.Add("属性", null, delegate { ShowProps(); });
            listRemote.ContextMenuStrip = rm;
            listRemote.DoubleClick += delegate { DownloadSelection(); };

            var lm = new ContextMenuStrip();
            lm.Items.Add("上传到当前远程目录", null, delegate { UploadSelection(); });
            lm.Items.Add("复制", null, delegate
            {
                clipLocal.Clear();
                foreach (ListViewItem lvi in listLocal.SelectedItems)
                {
                    var it = lvi.Tag as RItem;
                    if (it != null) clipLocal.Add(it.Path);
                }
            });
            lm.Items.Add("粘贴上传", null, delegate
            {
                if (clipLocal.Count == 0) return;
                UploadFiles(clipLocal.ToArray());
            });
            lm.Items.Add("删除", null, delegate
            {
                if (MessageBox.Show("删除本地文件？", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                foreach (ListViewItem lvi in listLocal.SelectedItems)
                {
                    var it = lvi.Tag as RItem;
                    if (it == null) continue;
                    try { if (it.IsDir) Directory.Delete(it.Path, true); else File.Delete(it.Path); } catch (Exception ex) { Log("删除失败: " + ex.Message); }
                }
                LoadLocal(listLocal.Tag as string);
            });
            listLocal.ContextMenuStrip = lm;
        }

        private static bool WinFspInstalled()
        {
            return File.Exists(@"C:\Program Files (x86)\WinFsp\bin\winfsp-x64.dll")
                || File.Exists(@"C:\Program Files\WinFsp\bin\winfsp-x64.dll");
        }

        private bool EnsureWinFsp()
        {
            if (WinFspInstalled()) return true;
            string msi = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "winfsp-x64.msi");
            if (!File.Exists(msi))
            {
                Log("未装虚拟盘驱动，正在下载 WinFsp…");
                try
                {
                    using (var http = new System.Net.Http.HttpClient())
                    {
                        http.DefaultRequestHeaders.Add("User-Agent", "CloudShuttle");
                        string rel = http.GetStringAsync("https://api.github.com/repos/winfsp/winfsp/releases/latest").GetAwaiter().GetResult();
                        string url = null;
                        foreach (var piece in rel.Split(new char[] { (char)44, (char)10 }))
                        {
                            if (piece.IndexOf(".msi") < 0 || piece.IndexOf("http") < 0) continue;
                            int a = piece.IndexOf("http");
                            int b = piece.IndexOf((char)34, a);
                            if (b > a) { url = piece.Substring(a, b - a); break; }
                        }
                        if (url == null || url.Length == 0) { Log("找不到 WinFsp 安装包"); return false; }
                        var bytes = http.GetByteArrayAsync(url).GetAwaiter().GetResult();
                        File.WriteAllBytes(msi, bytes);
                        Log("下载完成 " + (bytes.Length / 1024 / 1024) + " MB");
                    }
                }
                catch (Exception ex) { Log("下载失败: " + ex.Message); return false; }
            }
            Log("安装虚拟盘驱动（会弹一次 UAC，点“是”）…");
            try
            {
                var psi = new ProcessStartInfo("msiexec.exe", "/i \"" + msi + "\" /qn /norestart")
                {
                    UseShellExecute = true, Verb = "runas"
                };
                using (var p = Process.Start(psi)) { p.WaitForExit(); Log("安装程序退出码 " + p.ExitCode); }
            }
            catch (Exception ex) { Log("安装被拒绝或失败: " + ex.Message); return false; }
            return WinFspInstalled();
        }

        private void SwitchLeft()
        {
            if (cboLeft == null || cboLeft.SelectedItem == null) return;
            string sel = cboLeft.SelectedItem.ToString();
            leftSource = sel == "本地磁盘" ? "" : sel;
            leftPath = "";
            LoadLeft();
        }

        private string LeftParent(string p)
        {
            if (leftSource.Length == 0)
            {
                try { var d = Directory.GetParent(p); return d == null ? p : d.FullName; } catch { return p; }
            }
            if (p.Length == 0) return "";
            int i = p.TrimEnd('/').LastIndexOf('/');
            return i <= 0 ? "" : p.Substring(0, i);
        }

        private string CurLeftFull()
        {
            return leftSource.Length == 0 ? (leftPath.Length == 0 ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : leftPath)
                                          : leftSource + ":" + leftPath;
        }

        private async void LoadLeft()
        {
            if (leftSource.Length == 0)
            {
                txtLeftPath.Text = CurLeftFull();
                LoadLocal(CurLeftFull());
                return;
            }
            txtLeftPath.Text = CurLeftFull();
            lblStatus.Text = "加载中 " + CurLeftFull();
            var items = await Task.Run(() => Rclone.Ls(CurLeftFull()));
            listLocal.BeginUpdate();
            listLocal.Items.Clear();
            foreach (var it in items)
            {
                var lvi = new ListViewItem(it.Name);
                lvi.SubItems.Add(it.IsDir ? "" : SizeText(it.Size));
                lvi.SubItems.Add(it.ModTime == default(DateTime) ? "" : it.ModTime.ToString("yyyy/MM/dd HH:mm"));
                lvi.Tag = it;
                listLocal.Items.Add(lvi);
            }
            listLocal.EndUpdate();
            lblStatus.Text = CurLeftFull() + "  (" + items.Count + " 项)";
        }

        private void MountAll()
        {
            var remotes = new List<string>();
            foreach (var it in cboRemote.Items) remotes.Add(it.ToString().TrimEnd((char)58));
            if (remotes.Count == 0) { Log("还没有账号"); return; }
            if (!EnsureWinFsp()) { Log("驱动装不上，无法批量挂载"); return; }
            var free = new List<string>();
            for (char c = (char)68; c <= (char)90; c++)
            {
                bool used = false;
                foreach (var d in DriveInfo.GetDrives()) if (d.Name.StartsWith(c + ":")) { used = true; break; }
                if (!used) free.Add(c + ":");
            }
            int i = 0;
            foreach (var r in remotes)
            {
                if (i >= free.Count) break;
                string drive = free[i++];
                Enqueue("挂载 " + drive + " ← " + r + ":", "mount " + Rclone.Quote(r + ":") + " " + Rclone.Quote(drive) + " --vfs-cache-mode writes --dir-cache-time 10s --volname " + Quote1(r), true, true);
            }
        }

        private static string Quote1(string s) { return "\"" + s + "\""; }

        private void PasteRemote()
        {
            if (clipRemote.Count == 0) { Log("剪贴板为空"); return; }
            foreach (var src in clipRemote)
            {
                string name = src.Substring(src.LastIndexOf('/') + 1);
                string dst = CurRemoteFull().TrimEnd('/') + "/" + name;
                Enqueue("云端复制 " + name,
                    "copy " + Rclone.Quote(src) + " " + Rclone.Quote(dst) + " --progress --stats 1s" + FastOpts.Flags(), true);
            }
        }

        private void DownloadTo(string remoteFile, string localFile, bool isDir)
        {
            string dir = Path.GetDirectoryName(localFile);
            if (isDir)
                Enqueue("下载目录 " + Path.GetFileName(localFile), "copy " + Rclone.Quote(remoteFile) + " " + Rclone.Quote(localFile) + " --progress --stats 1s" + FastOpts.Flags(), false);
            else
                Enqueue("下载 " + Path.GetFileName(localFile), "copy " + Rclone.Quote(remoteFile) + " " + Rclone.Quote(dir) + " --progress --stats 1s" + FastOpts.Flags(), false);
        }

        // ---------- 分享链接 ----------
        private void ShareLink()
        {
            var it = listRemote.FocusedItem == null ? null : listRemote.FocusedItem.Tag as RItem;
            if (it == null) { Log("先选一个文件"); return; }
            var psi = new ProcessStartInfo(Rclone.Exe, "link " + Rclone.Quote(it.Path))
            {
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                string url = o.Trim();
                if (url.Length == 0) { Log("生成失败: " + e.Trim()); return; }
                try { Clipboard.SetText(url); } catch { }
                Log("分享链接（已复制）: " + url);
                MessageBox.Show(url, "分享链接", MessageBoxButtons.OK);
            }
        }

        // ---------- 搜索 ----------
        private void DoSearch()
        {
            var f = new InputForm("搜索", "文件名关键字（支持通配 *）:");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            string kw = f.Value.Trim();
            if (kw.Length == 0) return;
            Log("搜索 " + CurRemoteFull() + " 中的 " + kw);
            Enqueue("搜索 " + kw,
                "lsf " + Rclone.Quote(CurRemoteFull()) + " --recursive --files-only --include " + Rclone.Quote("*" + kw + "*") + " --max-depth 8", true);
        }

        // ---------- 加密文件夹 ----------
        private void MakeCrypt()
        {
            var name = CurRemoteName();
            if (name == null) { Log("先选远程"); return; }
            var f = new InputForm("创建加密夹", "密码（自己记住，丢了打不开）:");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            string pass = f.Value;
            if (pass.Length < 6) { Log("密码至少 6 位"); return; }
            string obscured = Rclone.Run("obscure " + Rclone.Quote(pass), 20000).Trim();
            string obscured2 = Rclone.Run("obscure " + Rclone.Quote(pass), 20000).Trim();
            string cryptName = name + "crypt";
            string args = "config create " + cryptName + " crypt remote=" + Rclone.Quote(name + ":/AECloneEncrypted")
                + " filename_encryption=standard directory_name_encryption=true"
                + " password=" + Rclone.Quote(obscured) + " password2=" + Rclone.Quote(obscured2);
            Log(Rclone.Run(args, 30000).Trim());
            Log("加密盘已创建: " + cryptName + ":（目录 /AECloneEncrypted 下，文件名与内容都加密）");
            InitRemote();
        }

        // ---------- 从 URL 上传 ----------
        private void UploadUrl()
        {
            var f = new InputForm("从 URL 上传", "http/https 直链:");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            string url = f.Value.Trim();
            if (!url.StartsWith("http")) { Log("只支持 http/https"); return; }
            string fileName = url.Substring(url.LastIndexOf('/') + 1);
            if (fileName.IndexOf('?') >= 0) fileName = fileName.Substring(0, fileName.IndexOf('?'));
            if (fileName.Length == 0) fileName = "download.bin";
            var f2 = new InputForm("保存为", "远程文件名:", fileName);
            if (f2.ShowDialog(this) != DialogResult.OK) return;
            string target = CurRemoteFull().TrimEnd('/') + "/" + f2.Value.Trim();
            Enqueue("URL 上传 " + f2.Value.Trim(), "copyurl " + Rclone.Quote(url) + " " + Rclone.Quote(target) + " --auto-filename", true);
        }

        // ---------- 定时同步 ----------
        private void ScheduleSync()
        {
            var name = CurRemoteName();
            if (name == null) { Log("先选远程"); return; }
            var fbd = new FolderBrowserDialog { Description = "选择要定时同步的本地目录" };
            if (fbd.ShowDialog(this) != DialogResult.OK) return;
            string local = fbd.SelectedPath;
            var f = new InputForm("定时", "每天几点执行（0-23，多个用逗号）:", "3");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            string hours = f.Value.Trim();
            string taskName = "AECloneSync_" + name + "_" + Path.GetFileName(local);
            string src = CurRemoteFull();
            string batPath = Path.Combine(Path.GetTempPath(), taskName + ".bat");
            File.WriteAllText(batPath,
                "@echo off\r\n\"" + Rclone.Exe + "\" copy \"" + src + "\" \"" + local + "\" " + FastOpts.Flags() + " --log-file \"%TEMP%\\" + taskName + ".log\" --log-level INFO\r\n",
                Encoding.Default);
            var psi = new ProcessStartInfo("schtasks.exe",
                "/create /f /tn \"" + taskName + "\" /tr \"" + batPath + "\" /sc daily /st " + hours.PadLeft(2, '0') + ":00 /rl LIMITED")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                Log((p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd()).Trim());
                p.WaitForExit();
            }
            Log("定时任务已建: " + taskName + "（schtasks /query /tn \"" + taskName + "\" 可查，/delete 可删）");
        }

        // ---------- 大小统计与属性 ----------
        private void ShowSize()
        {
            var it = listRemote.FocusedItem == null ? null : listRemote.FocusedItem.Tag as RItem;
            if (it == null) return;
            Log("统计 " + it.Path);
            string o = Rclone.Run("size " + Rclone.Quote(it.Path), 120000).Trim();
            Log(o.Length > 400 ? o.Substring(o.Length - 400) : o);
        }

        private void ShowProps()
        {
            var it = listRemote.FocusedItem == null ? null : listRemote.FocusedItem.Tag as RItem;
            if (it == null) { Log("先选文件"); return; }
            string o = Rclone.Run("lsjson " + Rclone.Quote(it.Path) + " --stat", 30000).Trim();
            MessageBox.Show(o, it.Name + " 属性", MessageBoxButtons.OK);
        }

        private void RenameRemote()
        {
            var it = listRemote.FocusedItem == null ? null : listRemote.FocusedItem.Tag as RItem;
            if (it == null) return;
            var f = new InputForm("重命名", "新名称:", it.Name);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            string nn = f.Value.Trim();
            if (nn.Length == 0) return;
            string dst = it.Path.Substring(0, it.Path.LastIndexOf('/')) + "/" + nn;
            Enqueue("重命名 " + it.Name, "moveto " + Rclone.Quote(it.Path) + " " + Rclone.Quote(dst), true);
        }

        private void DeleteSelection()
        {
            var items = new List<RItem>();
            foreach (ListViewItem lvi in listRemote.SelectedItems)
            {
                var it = lvi.Tag as RItem;
                if (it != null) items.Add(it);
            }
            if (items.Count == 0) return;
            if (MessageBox.Show("删除云端 " + items.Count + " 项？", "确认", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            foreach (var it in items)
                Enqueue("删除 " + it.Name, "delete" + (it.IsDir ? "file" : "") + " " + Rclone.Quote(it.Path), true);
        }
    }
}
