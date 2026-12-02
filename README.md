# AEClone

Air Explorer 风格的双栏云盘管理器（Windows / WinForms / .NET 8），底层用 rclone 做传输引擎。

## 功能

| 模块 | 状态 |
|---|---|
| 双栏界面（左本地盘符树 + 右远程列表） | ✅ |
| 账号管理对话框（WebDAV / S3 / FTP / SFTP / SMB / local / OAuth） | ✅ |
| 上传 / 下载 / 多选批量 / 拖拽上传 | ✅ |
| 远程目录导航、新建文件夹、删除 | ✅ |
| 任务队列（3 并发）、进度刷新、单任务取消 | ✅ |
| 同步（本地→远程 / 远程→本地 / 双向 bisync + dry-run） | ✅ |
| 挂载为盘符（rclone mount + VFS 缓存） | ✅ |
| 加密远程（crypt，AES-256 + 文件名混淆） | 🚧 |
| 在线 ZIP 打包上传 / 解压 | 🚧 |
| 文件搜索、共享链接 | 🚧 |

## 快速开始

### 方式一：直接跑单文件 EXE

下载 `AEClone.exe`（约 63 MB，自包含 .NET 运行时，无需安装任何东西），放到任意目录。

1. 从 https://rclone.org/downloads/ 下载 `rclone.exe`，放在与 `AEClone.exe` 同一目录；
2. 双击 `AEClone.exe`；
3. 点状态栏「新建账号」，选 WebDAV / S3 / FTP / SFTP 填参数，保存；
4. 左栏选本地目录，右栏选远程目录，点「上传→」或直接拖文件进去。

### 方式二：源码编译

```powershell
# 需要 .NET 8 SDK
cd src
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o ..\dist
```

产物：`dist\AEClone.exe`。

## 目录结构

```
src/AEClone.cs        主程序（单文件，约 960 行）
src/AEClone.csproj    .NET 8 WinForms 项目
build/                PowerShell 构建脚本（旧，Add-Type 方式）
docs/FEATURES.md      与 Air Explorer 的功能对照
scripts/push.ps1      建仓库并推送
```

## 依赖

- Windows 10/11 x64
- `rclone.exe`（不进仓库，体积 68 MB，自行下载）
- 单文件 EXE 自带 .NET 8 运行时；源码编译需要 .NET 8 SDK

## 许可

MIT
