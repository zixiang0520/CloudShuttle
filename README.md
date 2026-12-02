# 云梭 CloudShuttle

双栏云盘管理器：一个窗口里同时看本地磁盘和 30+ 种网盘，拖来拖去就传完了。

## 下载

[CloudShuttle.exe (v2.0.0, 单文件, 63MB)](https://github.com/zixiang0520/CloudShuttle/releases/download/v2.0.0/CloudShuttle.exe)

再下载一个 [rclone.exe](https://rclone.org/downloads/)（Windows 64-bit），和 `CloudShuttle.exe` 放同一目录，双击即可。

## 功能

| 类别 | 内容 |
| --- | --- |
| 驱动 | OneDrive、Google Drive、Dropbox、Box、pCloud、MEGA、Yandex Disk、SharePoint、Amazon S3、阿里云 OSS、腾讯云 COS、七牛 Kodo、Backblaze B2、Azure Blob、WebDAV、FTP、SFTP、SMB、本地目录 |
| 挂载 | WinFsp 虚拟盘（真盘符）、WebDAV 网络驱动器（免驱动，`net use` 映射）、只读 HTTP、FTP 服务、SFTP 服务；支持开机自动挂载 |
| 传输 | 8 并发 + 8 分片线程 + 64M 分片阈值 + 32M 缓冲；可调限速；队列暂停/继续/取消 |
| 操作 | 双栏、拖放上传、复制粘贴、右键菜单、批量选中、重命名、删除、新建文件夹、属性、大小统计 |
| 云端 | 分享链接（rclone link）、搜索、加密文件夹（crypt，文件名与内容都加密）、从 URL 上传 |
| 自动化 | 定时同步（Windows 计划任务）、目录同步、双向 bisync、预演模式 |

## 从源码构建

需要 .NET 8 SDK，在 Linux 上也能交叉编译出 Windows EXE：

```bash
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet publish src/CloudShuttle.csproj \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
```

## 说明

界面与交互参照 Air Explorer 的布局自行实现，底层全部通过 rclone 的 CLI 完成，所以 rclone 支持的 70+ 种后端都能接进来。

MIT License.
