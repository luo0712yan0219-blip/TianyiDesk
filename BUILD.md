# 构建说明（源码预览）

基于 Mate Engine Legacy 6d805151，编辑器版本为 Unity 6000.2.6f2。使用 Unity Hub 添加本仓库根目录，打开 Assets/MATE ENGINE - Scenes/Mate Engine Main.unity。

现有 Windows 预编译版本通过 C# 编译与程序集注入构建；相关实现脚本位于 build-tools/，需要上游对应版本的公开运行库、.NET SDK 与 Mono.Cecil，并按照脚本要求组织工作副本目录（Mate-Engine-Lite、_换肤等）。依赖版本与包设置可见 Packages/manifest.json 和 Packages/packages-lock.json。

当前尚未完成干净环境重新构建与发行件验收，不把源码预览宣称为已测试的安装包。用户须自行获取授权角色模型，本仓库不附带角色文件、个人 API Key、登录凭据或第三方歌曲。

授权与上游出处见 LICENSE.md、NOTICE.txt 和 UPSTREAM-README.md。
