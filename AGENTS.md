# 浮语协作规范

本仓库维护 Everywhere 桌面模组 `posyra.chatlet`，作者为 [Posyra](https://github.com/Posyra)。开始前核对 `git status --short --branch`、当前宿主契约、相关代码和验证。保留其他协作者的改动，用户的具体指示优先。

## 开发与提交

- 每个独立可验证的模块通过检查后立即按路径暂存，核对 `git diff --check`、`git diff --cached --check` 与 `git diff --cached`，自动创建一次本地提交。使用 `emoji type(英文小写模块): 中文变更说明`，例如 `✨ feat(bubble): 收起时保留原会话的生成状态`。不改写公开历史。
- 使用 .NET 11、Everywhere Modding SDK 和宿主已有的依赖。本机路径放在忽略的 `Everywhere.local.props`。根命名空间 `Posyra.Chatlet`。`Core` 维护场景、几何和对话投影，`Services` 维护设置、宿主事件和会话，`Views`、`Ui` 管理窗口和交互，`Mod` 负责挂载与反向清理。
- 复用宿主会话、草稿、附件和发送命令。场景规则只决定展示方式，不能自行发送消息、变更工具审批、改写原窗口几何或替代其他模组。不得把对话、选区、截图、凭证或本机路径放入宿主日志、测试素材或仓库。测试和配图仅使用隔离宿主与合成数据。
- 使用公开接口、可撤销的控件挂载和设置。UI 操作在 Avalonia 线程完成，退出时不等已停止的 UI 线程。卸载前停止计时器，解除订阅、临时状态和注册，关闭浮窗，恢复完整聊天。英文注释，中英文文案同步，检查深浅色、缩放、窄窗、键盘、输入法和减少动态效果。

## 验证与发布

`./build.sh Release -t:EverywherePack -warnaserror` 打包，`./proof.sh --integration --bundle` 检查隔离宿主、安装包和卸载，`./proof.sh --examples` 更新双语示例，检查 `proof-out/`。涉及窗口的修改另跑 `./proof.sh --native-window`。运行 `python3 -m unittest discover -s tests/automation -v` 和 `python3 -m build.ci` 验证发布流程。

更新版本时核对 main、远端及标签，用 `python3 -m build.version bump patch` 或指定目标版本，审阅 `CHANGELOG.md` 并验证。仅提交 `Chatlet.csproj` 与更新日志，标题为 `🚀 deploy(release): 发布浮语 vX.Y.Z`。按用户要求推送到 `origin/main`，跟进 GitHub Actions、三平台验证、来源证明、标签、通用 ZIP 与 SHA-256。不要覆盖公开的版本。
