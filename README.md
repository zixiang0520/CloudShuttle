# AEClone

> 双栏云盘管理器，Air Explorer 风格。WinForms + rclone 引擎，单文件编译，零第三方 DLL 依赖。

![status](https://img.shields.io/badge/status-v0.1%20alpha-orange) ![platform](https://img.shields.io/badge/platform-Windows%207%2B-blue) ![net](https://img.shields.io/badge/.NET-Framework%204.8-purple)

## 它是什么

一个**左本地 / 右云端**的双栏文件管理器。界面层 100% 自写 C#（WinForms），传输层调用 [rclone](https://rclone.org/)，因此原生支持 **70+ 云存储**：

WebDAV · FTP · SFTP · S3 / 兼容 S3（阿里云 OSS、腾讯 COS、MinIO、Wasabi、B2）· OneDrive · Google Drive · Dropbox · MEGA · pCloud · Box · Azure Blob · Google Cloud Storage · 115 / 阿里云盘 / 百度网盘 · SMB · HDFS · OpenStack Swift …

## 功能状态

| 模块 | 状态 |
|---|---|
| 双栏浏览（本地盘符树 + 远程列表） | ✅ v0.1 |
| 上传 / 下载（队列 + 进度） | ✅ v0.1 |
| 删除 / 刷新 / 路径跳转 | ✅ v0.1 |
| 拖拽上传 | ✅ v0.1 |
| 账号管理对话框（写 rclone.conf） | 🚧 v0.2 |
| 同步（单向镜像 / 双向合并 / 定时） | 🚧 v0.2 |
| 挂载成盘符（rclone mount + WinFsp） | 🚧 v0.3 |
| 加密上传（crypt，AES-256 + 文件名混淆） | 🚧 v0.3 |
| ZIP 上传 / 在线解压 | 🚧 v0.3 |
| 跨云搜索 | 🚧 v0.4 |
| 分享链接 | 🚧 v0.4 |
| 文件比较 / 任务日志导出 | 🚧 v0.4 |

## 快速开始

### 1. 准备 rclone

把 `rclone.exe` 放到 `AEClone.exe` 同目录（或加入 `PATH`）：

```powershell
# 国内可用 gh-proxy 镜像
Invoke-WebRequest "https://gh-proxy.com/https://github.com/rclone/rclone/releases/download/v1.71.1/rclone-v1.71.1-windows-amd64.zip" -OutFile rclone.zip
Expand-Archive rclone.zip -DestinationPath .
Copy-Item .\rclone-*\rclone.exe .
```

### 2. 编译

```powershell
powershell -ExecutionPolicy Bypass -File build\build.ps1
# 产物: dist\AEClone.exe
```

### 3. 配置账号

```powershell
.\rclone.exe config
```

或等 v0.2 的图形化账号管理。

### 4. 运行

```
dist\AEClone.exe
```

## 架构

```
src/AEClone.cs          单文件 UI + 引擎封装
  ├─ Rclone.cs          进程封装 / lsf --json 解析 / 路径规则
  └─ MainForm           双栏 + 队列 + 日志
build/build.ps1         Add-Type 编译（无需 Visual Studio）
build/publish.ps1       下载 rclone + 编译 + 打包 zip
docs/FEATURES.md        与 Air Explorer 的功能对照表
```

界面与引擎解耦：`Rclone.Ls()` 返回结构化的 `RItem`，换任何后端（自写 WebDAV/S3 客户端、命令行工具）都不影响 UI。

## 为什么用 rclone 做引擎

Air Explorer 的核心价值是「一个界面挂所有云」，协议适配本身没有技术护城河。rclone 已经把 70+ 协议的鉴权、分块上传、断点续传、限流全部做完了，自己重写一遍只会更差。AEClone 做的是它缺的那一半：**好用的 Windows 双栏界面**。

## 开发

```powershell
# 改完 src/AEClone.cs 直接重编
powershell -ExecutionPolicy Bypass -File build\build.ps1
```

无需 Visual Studio / MSBuild，只用系统自带的 .NET Framework 编译器。

## License

MIT
