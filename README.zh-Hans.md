<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/intro-dark.png">
  <img src="docs/images/intro.png" width="100%" alt="Chatlet for Everywhere，系着薄荷绿领巾的小猫伸手轻触海边漂浮的对话气泡">
</picture>

# 浮语 · Chatlet

作者 [Posyra](https://github.com/Posyra)　·　[English](README.md)　·　简体中文　·　适用于 macOS、Windows 与 Linux

**读到哪儿，就在哪儿问。** 划选一句话，从 Everywhere 的划词工具栏提问。答案在原文旁边展开。想接着看书？点减号收成胶囊，等「回复就绪」再点开。需要查看整段对话时，点右上角的斜向双箭头，连没发出去的半句话也会跟着过去。草稿没变时，光标和选区也会保留。

<a href="https://everywhere.sylinko.com/mods/install/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://everywhere.sylinko.com/badges/mod.svg?theme=dark&amp;lang=zh" />
    <img alt="一键安装至 Everywhere" src="https://everywhere.sylinko.com/badges/mod.svg?theme=light&amp;lang=zh" height="42" />
  </picture>
</a>
<a href="https://everywhere.sylinko.com/mods/add-source?url=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json&amp;id=posyra.mods">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://everywhere.sylinko.com/badges/source.svg?theme=dark&amp;lang=zh" />
    <img alt="订阅 Posyra 模组源" src="https://everywhere.sylinko.com/badges/source.svg?theme=light&amp;lang=zh" height="42" />
  </picture>
</a>

[在客户端查看详情](https://everywhere.sylinko.com/mods/open/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json)　·　[查看签名索引](https://raw.githubusercontent.com/Posyra/chatlet/mod-source/index.json)　·　[从官方源安装](https://everywhere.sylinko.com/mods/install/posyra.chatlet)（收录后可用）

以上徽章通过 Everywhere 官方中转页打开客户端。安装和订阅使用 Posyra 的独立签名源 `posyra.mods`，请核对来源后确认。若客户端不支持一键操作，可直接导入下方的 ZIP。

[**下载模组**](https://github.com/Posyra/chatlet/releases/latest)　·　[版本记录](CHANGELOG.md)　·　[验证构建](https://github.com/Posyra/chatlet/actions/workflows/release.yml)　·　[校验下载](docs/releasing.md#verify-a-download)　·　[美术与配图](docs/artwork.md)

[观看 26 秒操作演示](docs/examples/walkthrough.zh-Hans.mp4)　·　划词、追问、折叠、拖动，再带着草稿回到完整聊天。

[![在原文旁读懂英文短语，在气泡底部准备追问](docs/images/selection.zh-Hans.png)](docs/images/selection.zh-Hans.png)

## 从一行输入开始

打开 Everywhere 侧栏的 **浮语 → 打开气泡**。空白对话只占一行。拖动左侧的小图标换位置，点 `+` 附上截图或文件。发送后，气泡随回答长高，到设定的高度后在内部滚动。

[![一行输入、附件与展开按钮](docs/examples/quick.zh-Hans.png)](docs/examples/quick.zh-Hans.png)

| 想做什么 | 操作 |
| --- | --- |
| 在完整聊天和气泡间切换 | 点完整聊天标题栏的彩色气泡，或点气泡中的斜向双箭头。也可按 `Ctrl+Shift+B`，Mac 按 `⌘⇧B`。 |
| 暂时让出屏幕 | 点减号、双击标题栏或按 `Esc` 收成胶囊。点胶囊展开，右键回完整聊天。`Ctrl+Shift+M` 或 `⌘⇧M` 也能收起和展开。 |
| 把回答放到旁边 | 拖动标题栏，靠近边缘松手即可吸附。在「位置与停靠」里选「靠边 → 收起」，拖到边缘就会折叠。右下角可调大小。 |
| 读长回复 | 向上滚动暂停跟随，点「最新」回到底部。最近的文字回答可重新生成，用左右箭头比较版本。 |
| 接着问 | 点引号把回答追加到草稿，或点闪电选一条快捷追问。检查后再发送。`+` 菜单也可以直接调用 Everywhere 的截图和元素拾取。 |
| 隐藏和找回 | 胶囊中再按 `Esc`，或浮窗中按 `Ctrl+W` / `⌘W` 隐藏。侧栏的「找回位置」会把浮窗放回屏幕中央。 |

## 安装

1. 使用 [Everywhere 桌面版](https://github.com/Sylinko/Everywhere) `>=1.0.0-canary.20261214.40` 且 `<2.0.0`。请先在 Everywhere 里配置好可用的助手。
2. 从 [Releases](https://github.com/Posyra/chatlet/releases/latest) 的 **Assets** 下载 `posyra.chatlet-X.Y.Z.zip`。三个桌面平台使用同一份安装包。`.sha256` 用于校验，GitHub 的 `Source code` 是项目源码。
3. 在 **模组 → 更多操作 (…) → 导入模组包 (.zip)** 里直接选择 ZIP，启用浮语。升级时核对标识 `posyra.chatlet`，导入新版本即可。
4. 在 **浮语** 侧栏调整常用项，或通过 **模组 → 浮语 → 设置** 打开全部选项。未绑定全局快捷键也能使用所有入口。

## 一段对话，三种视图

点图片可看原图。下图来自隔离的 Everywhere 宿主，使用演示助手、合成对话、阅读页和桌面插画。安装后，**模组 → 浮语 → 概览** 也能离线翻看这六张图。

| [![灯塔散步路线和追问草稿](docs/images/bubble.zh-Hans.png)](docs/images/bubble.zh-Hans.png) | [![海边桌面上的回复就绪胶囊](docs/images/capsule.zh-Hans.png)](docs/images/capsule.zh-Hans.png) |
| --- | --- |
| **气泡** · 阅读 Markdown，复制或引用，换个助手继续问。 | **胶囊** · [生成时显示动态波点](docs/examples/responding.zh-Hans.png)，完成后亮起提示。 |
| [![完整聊天与上下文洞察抽屉](docs/images/full.zh-Hans.png)](docs/images/full.zh-Hans.png) | [![场景、颜色、位置与模组联动](docs/images/home.zh-Hans.png)](docs/images/home.zh-Hans.png) |
| **完整聊天** · 查看全部历史、工具详情和上下文用量。 | **工作台** · 每个入口单独选视图，改配色、停靠和动效。 |
| [![从划词工具栏发起的英文释义对话](docs/images/selection.zh-Hans.png)](docs/images/selection.zh-Hans.png) | [![帧贴将海湾图片和裁切问题交给 Everywhere](docs/images/vision.zh-Hans.png)](docs/images/vision.zh-Hans.png) |
| **划词** · 对照原文读解释，准备下一句。 | **图片** · 在同一轮对话里核对帧贴送来的图片和问题。 |

## 按自己的习惯打开

**11 种场景** 都能选择气泡、胶囊、完整聊天或上次手动选择的视图。先试「推荐」，再改其中一行。预设只修改场景，弯箭头可撤销最近一次预设。暂停「自动切换」会保留已选规则。

| 入口 | 默认视图 | 何时生效 |
| --- | --- | --- |
| 划词提问 | 气泡 | 从划词工具栏发起提问。只划选就预览需要开启 Everywhere 的自动附加选区和浮语的「仅划词时也预览气泡」。预览不会发送。 |
| 截图、拾取控件 | 各自使用气泡 | Everywhere 将成功选择的内容加入草稿后。取消会返回先前视图。 |
| 帧贴提问、帧贴草稿 | 各自使用气泡 | 帧贴确认发送或交给草稿后。两项可分别设置。 |
| 其他图片、文件或文本 | 各自使用完整聊天 | 带着新附件打开聊天。在已经打开的完整聊天里也要切换时，请开启「在完整聊天中添加图片或文件时也切换」。 |
| 快捷键、托盘与主页 | 完整聊天 | 这些入口共用显示规则。托盘唤回保留原对话，发起聊天时遵循宿主的新对话偏好。 |
| 其他临时对话、已有对话、新对话 | 完整、上次、完整 | 没有更具体的入口时，依次按临时性和是否有历史判断。 |

**外观与行为**　默认紧凑布局，宽 386、最高 432 个逻辑像素。可选 6 种配色、明暗主题、两档间距、字号、圆角、透明度、阴影和消息动效。手动缩放后切为固定高度，重新开启「内容少时自动缩短」可恢复自适应。Mac 和 Windows 可跟随系统减少动态效果，也可选轻柔淡入淡出或全部关闭。

**固定和置顶**　图钉让气泡保持展开，避免失焦或空闲时自动收起。「置于其他窗口上方」单独控制窗口层级。「锁定位置」防止拖动和缩放。自动打开与手动打开可选择不同位置。

**键盘**　默认跟随 Everywhere 的发送方式。合成文字时，回车和 Esc 优先交给输入法。气泡内 `Ctrl/⌘+N` 新建对话，`Ctrl/⌘+H` 查看历史，`Ctrl/⌘+D` 固定展开，`Ctrl/⌘+Alt+方向键` 微调位置，`Shift+F10` 打开更多选项。全局唤起默认关闭，设置组合键后可在工作台查看注册状态。

## 与另外两个模组一起用

- [**帧贴 Framelet**](https://github.com/Posyra/framelet) `>=1.0.0` 且 `<2.0.0`。在帧贴里框选、标注，确认将图片交给助手或放入草稿。浮语接着展示这一轮对话，不会替你再发一遍。气泡里的 `+` 菜单可打开帧贴工作台。
- [**上下文洞察 Context Insight**](https://github.com/Posyra/context-insight) `>=1.1.2` 且 `<2.0.0`。点气泡标题左侧的图标或按 `Ctrl/⌘+Shift+I` 打开洞察。启用洞察的本地命令后，`/context timeline` 等由它在本机处理。没有挂载处理器时，匹配的草稿会留在完整聊天供检查。

两者都可选。若工作台还未显示连接，请先确认版本兼容且已启用，再停用并重新启用浮语，让宿主重新解析可选依赖。

## 权限与隐私

浮语读取当前会话、草稿和已附加的内容，复用 Everywhere 的发送、停止、排队和授权流程。它没有独立的模型服务或聊天数据库。复制只在你点击时执行。截图、划词和模型调用仍由 Everywhere 或相应模组处理，其权限、保存与发送设置继续生效。

胶囊默认只显示状态。悬停预览需手动开启，临时对话不会在胶囊中显示标题或正文。开启位置记忆会保存屏幕坐标与相对位置。自定义追问保存在本机设置中，请勿填入密钥。屏幕共享前请隐藏浮窗。

编辑历史消息、搜索、只读记录、模态对话框和工具确认优先使用完整窗口。气泡默认展示最近 4 轮，可调整至 1–15 轮。Wayland 合成器可能限制读取全局指针、指定位置、置顶和全局快捷键，可以从侧栏打开并拖动标题栏。

## 开发与验证

使用 .NET 11、Python 3.10+ 与 `Everywhere.Modding.Sdk 1.0.0-beta.4`。复制 `Everywhere.local.props.example` 为 `Everywhere.local.props`，macOS 填写 `.app` 路径，Windows 和 Linux 填写包含 `mod-host.json` 的目录。Windows 也可在 Git Bash 中运行脚本。

```sh
./build.sh Release -t:EverywherePack -warnaserror
./proof.sh --integration --bundle
./proof.sh --companions
./proof.sh --examples
python3 -m unittest discover -s tests/automation -v
python3 -m build.ci
```

联测和示例命令会下载并校验固定版本的两个可选模组，在临时配置中运行。回复来自离线测试助手。构建产物位于 `bin/Release/net11.0/`，本地检查图在 `proof-out/`。[发布流程](docs/releasing.md)包含平台窗口检查、升级验证和来源证明。[配图记录](docs/artwork.md)包含插画提示词和演示录制方法。

独立社区模组，采用 [Apache-2.0](LICENSE) 许可。相关作品见 [NOTICE](NOTICE)。
