# 构建 TianyiDesk Windows 预览版

1. 使用 Unity Hub 安装 Unity 6000.2.6f2 与 Windows Build Support (Mono)。
2. 获取 `tianyidesk` 分支，将仓库根目录作为 Unity 项目打开，等待依赖导入。
3. 主场景为 `Assets/MATE ENGINE - Scenes/Mate Engine Main.unity`。
4. 在 PowerShell 设定 `$env:TIANYIDESK_BUILD_DIR` 指向输出目录，然后用对应 Unity 编辑器运行：

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.2.6f2\Editor\Unity.exe" -batchmode -nographics -projectPath "<本仓库的目录>" -buildTarget Win64 -executeMethod TianyiDeskReleaseBuild.BuildWindows -quit -logFile "<构建日志>"
```

5. 构建成功后，将获授权的 `LuoTianyi-V4-VRM.vrm` 及其原始模型授权说明放入输出目录 `Models/`。复制原始 LICENSE.md、NOTICE.txt、UPSTREAM-README.md 和相关第三方许可。

`Assets/Editor/TianyiDeskReleaseBuild.cs` 明确加载保存过的主场景以兼容 lilToon 构建预处理，生成 Windows x64 Mono player。发行包不包含默认角色、私密设置、密钥、证书、调试符号或缓存。

之前用于实验的 `build-tools/` 为历史辅助工具；本发行版从 Unity 源码直接构建，而不是修改上游二进制文件。
