# 灵符对弈 (`lingfuduiyi-client`) Unity 7000 全平台跨端客户端

采用 **3 大运行时底座 + 1 层 `IPlatformService` 平台适配接口**（覆盖 PC 桌面端、原生移动端/鸿蒙、WebGL/WASM 国内外小游戏与网页端，并预留主机手柄焦点导航抽象），完整接入 1–5 人弹性联机、WSS/HTTPS 桥接、UGUI `EventSystem`、安全区与 46 项春节 UI 九宫格自动导入。

## 快速上手（换电脑无缝接续）

1. 在主控仓根目录同步精选运行美术与小游戏 CDN 分包清单：
   ```powershell
   python ./tools/sync_art_to_unity.py
   python ./tools/build_cdn_bundles.py
   ```
2. 用 **Unity 7000.0.0a22** 打开本目录。
3. 在顶部菜单执行 **`灵符对弈 / 1. 扫描 Assets/Art 并生成联机主场景与自检`**，生成 `Assets/Resources/LingfuArtRegistry.asset` 与 `Assets/Scenes/LingfuMain.unity` 并产出校验报告 `IntegrationReports/unity_batch_verification.json`。
