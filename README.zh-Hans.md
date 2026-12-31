<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/intro-dark.png">
  <img src="docs/images/intro.png" width="100%" alt="Chatlet for Everywhere，系着薄荷绿领巾的小猫伸手轻触海边漂浮的对话气泡">
</picture>

# 浮语 · Chatlet

作者 [Posyra](https://github.com/Posyra)　·　[English](README.md)　·　简体中文　·　适用于 macOS、Windows 与 Linux

**读到哪儿，就在哪儿问。** 划选一句话，或截一小块屏幕。答案在旁边展开。点回原文，气泡缩成胶囊，回复继续生成。想接着问，点一下胶囊。要展开整段记录，点右上角的双箭头，没写完的半句话也会跟过去。

<a href="https://everywhere.sylinko.com/mods/install/posyra.chatlet">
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

[官方源详情](https://everywhere.sylinko.com/mods/open/posyra.chatlet)　·　[从作者源安装](https://everywhere.sylinko.com/mods/install/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json)　·　[作者源详情](https://everywhere.sylinko.com/mods/open/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json)　·　[签名索引](https://raw.githubusercontent.com/Posyra/chatlet/mod-source/index.json)

安装徽章打开 Everywhere 官方源。订阅徽章可选，它会添加作者签名源 `posyra.mods`。请在客户端核对模组和来源后确认。旧版客户端也可手动导入 ZIP。

[**下载模组**](https://github.com/Posyra/chatlet/releases/latest)　·　[版本记录](CHANGELOG.md)　·　[验证构建](https://github.com/Posyra/chatlet/actions/workflows/release.yml)　·　[校验下载](docs/releasing.md#verify-a-download)　·　[美术与配图](docs/artwork.md)

[观看 29 秒操作演示](docs/examples/walkthrough.zh-Hans.mp4)　·　划词、追问、点回原文、拖动胶囊、看用量，再带着草稿放大和缩小。

[![在原文旁读懂英文短语，在气泡底部准备追问](docs/images/selection.zh-Hans.png)](docs/images/selection.zh-Hans.png)

## 从一行输入开始

从 Everywhere 侧栏打开 **浮语 → 打开气泡**。新对话只占一行。拖动左边的小猫，放到不挡住原文的位置。点准星拾取控件，或从 `+` 附上图片、文件和剪贴板内容。回答变长时，气泡会长到设定的高度，然后在内部滚动。

[![一行输入、附件、拾取和展开按钮](docs/examples/quick.zh-Hans.png)](docs/examples/quick.zh-Hans.png)

| 想做什么 | 操作 |
| --- | --- |
| 在原文和回答间来回 | 默认点击外部就收成胶囊，单击或右键胶囊回到气泡。点图钉可保持展开。移开鼠标不会收起。 |
| 临时或持久 | 点顶部「临时／持久」或按 `Ctrl/⌘+G`。空白草稿原地切换，临时对话可连同消息一起保存。已有记录的持久会话会另开临时会话，原记录与草稿保留。 |
| 隐藏浮语 | 点右上角的 × 或按 `Ctrl/⌘+W`。隐藏不会取消正在生成的回答。 |
| 放大或缩小 | 点气泡右上角的向外双箭头，点完整聊天标题栏的向内双箭头返回。也可按 `Ctrl+Shift+B`，Mac 按 `⌘⇧B`。 |
| 收起、展开或隐藏 | `Ctrl+Shift+M` 或 `⌘⇧M`。默认双击标题栏或按 `Esc` 也能收起。在胶囊中再按 `Esc`，或按 `Ctrl/⌘+W` 隐藏。 |
| 移位与调大小 | 拖动标题栏或胶囊，靠边松手吸附。拖右下角调大小。在「位置与停靠」中可把靠边行为改成收起。位置跑偏可点「移回屏幕中央」。 |
| 读长回复 | 上滚暂停跟随，点「最新」回到底部。可复制或引用正文，在支持的文字回复下重新生成，点左右箭头比较版本。 |
| 追问与排队 | 回复期间可继续输入，展开队列可撤回到草稿、移除或改成引导。助手提供任务清单时，点开查看各项进度。 |
| 附件预览 | 点图片或带预览的屏幕元素可放大查看。草稿中点 × 或用鼠标中键移除单个附件。已发送的消息先显示三个附件，点 `+N` 查看其余内容。 |

## 选好内容，再点闪电

点「帮我解决这个问题」「总结」「这是什么？」等指令，或用翻译、解释一类与选区相关的操作。**点名称先编辑，点右侧箭头直接发送。** 只有附件、草稿没有文字且对话空闲时才会出现发送箭头。切换助手、改动附件或写入文字后，之前的发送按钮会失效。可以隐藏箭头，或改成点指令名称即发送。三条自定义快捷追问始终只填入草稿。

[![浮语快捷指令，名称用于编辑，箭头直接提问](docs/examples/quick-actions.zh-Hans.png)](docs/examples/quick-actions.zh-Hans.png)

点助手名切换模型。在已有对话里切换助手，Everywhere 会为这段对话记住选择。回到这段对话时，助手和草稿一起恢复。空白对话里的选择会成为新对话的默认助手。原助手被删除后，浮语会改用当前默认助手。

点脑形图标选思考等级。选项来自当前模型。只支持开启和关闭的模型会显示开关，未提供思考选项时隐藏入口。右上角的「更多」也能找到模型、思考等级、用量和位置控制。用方向键选择，`Esc` 返回。

[![深色气泡和分组的更多菜单，含当前模型、思考等级和用量](docs/examples/options.zh-Hans.png)](docs/examples/options.zh-Hans.png)

| [![展开助手公开的思考、工具调用和返回内容](docs/examples/activity.zh-Hans.png)](docs/examples/activity.zh-Hans.png) | [![在气泡中回答助手的问题](docs/examples/question.zh-Hans.png)](docs/examples/question.zh-Hans.png) |
| --- | --- |
| **查看过程** · 沿用 Everywhere 的活动卡片。仅显示模型和宿主提供的内容，可展开工具明细。 | **等待确认** · 问题和权限请求在气泡内处理。收成胶囊后只提示待处理，不会替你决定。 |

## 在回复过程中补充要求

回复还在生成时，展开队列，点「立即引导」补充要求。消息会移到当前回复下方。在显示「等待引导」时，可点「改回排队」、点铅笔把文字和附件撤回到草稿，或点 × 移除。队列暂停时，点「继续」恢复。

[![浮语气泡中的潮汐预报子助手与待处理引导](docs/examples/steering.zh-Hans.png)](docs/examples/steering.zh-Hans.png)

展开回复过程，点子助手名称，可在完整聊天的右侧栏查看它的对话。同一子助手的多次调用会在这里连起来。也可从气泡内的上下文洞察「编队」页点「打开子代理对话」。原对话、分支和草稿都会保留。

## 安装

三款模组可独立使用。若需联动，在 Canary 46 上推荐搭配上下文洞察 1.6.0、帧贴 1.8.0 和浮语 1.4.0。

1. 使用 [Everywhere 桌面版](https://github.com/Sylinko/Everywhere) `>=1.0.0-canary.20261231.46` 且 `<2.0.0`。请启用随客户端提供的 `everywhere.api` 1.2 或更高的 1.x 版本，配置一个可用的助手。使用 Canary 40 或 41 时，请保留 [1.1.2](https://github.com/Posyra/chatlet/releases/tag/v1.1.2)，升级客户端后再更新浮语。Canary 42 或 43 请保留 [1.2.0](https://github.com/Posyra/chatlet/releases/tag/v1.2.0)。Canary 44 或 45 请保留 [1.3.0](https://github.com/Posyra/chatlet/releases/tag/v1.3.0)。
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

**外观与行为**　85 个选项分为 7 组。新安装默认紧凑布局，宽 428、最高 496 个逻辑像素。胶囊默认宽 194，可选标题与状态、仅状态或圆球。默认实时跟随 Everywhere 的明暗与强调色。也可以固定明暗、改用 6 种预设配色，调整间距、字号、圆角、透明度和阴影。手动调大小会固定高度，开启「内容少时自动缩短」可恢复。旧版的默认组合「跟随明暗＋薄荷青」会迁移为跟随客户端。可重新选择薄荷青，后续升级会保留。

**动画与停靠**　默认缩放时长 275 毫秒，可在 100–550 毫秒间调节。选择「跟随 Everywhere」时，宿主调整动效后会立即生效。单独选择「轻柔淡入淡出」或「关闭」可保留浮语自己的设置。跨屏或原窗口过大时采用较轻的过渡。自动、手动可分别选择跟随指针、上次位置、聊天旁、角落或居中。

**收起与固定**　点外部收起与其他失焦操作分开设置。点击后立即开始过渡。胶囊展开后，收起会回到原处。若先打开气泡，首次收起会落在气泡左上角。拖动胶囊可重新定位，单独移动气泡不会改变胶囊位置。可以配置空闲收起，或改成隐藏。固定展开、置顶和锁定位置是三个独立开关。使用菜单、选择文件、拖动或输入法选词时会暂缓收起。

**键盘**　发送键默认跟随 Everywhere。输入时 `Ctrl/⌘+K` 打开快捷指令，`Ctrl/⌘+O` 选文件，`Ctrl/⌘+Shift+O` 选图片。`Ctrl/⌘+N` 新建，`Ctrl/⌘+H` 看历史，`Ctrl/⌘+D` 固定展开，`Ctrl/⌘+Alt+方向键` 微调位置，`Shift+F10` 打开更多。全局唤起默认未绑定。

## 标题栏、聊天扩展与双侧栏

在完整聊天的右侧栏点 `+`，选择 **浮语**。可直接调整划词、截图和帧贴等入口的打开方式，或暂停「自动切换」。点「打开气泡」或「胶囊」才会切换视图，当前草稿随对话保留。

[![在聊天右侧的浮语标签中调整自动切换和各个场景](docs/examples/sidebar.zh-Hans.png)](docs/examples/sidebar.zh-Hans.png)

「切换至浮语气泡」默认固定在聊天标题栏。取消固定后，仍可从 Everywhere 的扩展菜单打开。允许在浮窗中显示的输入工具和提示会出现在气泡输入框上方。用「在气泡中显示聊天扩展」单独控制这一区域。工具多时可以滚动，用量环另有开关。

在气泡按 `Ctrl/⌘+H` 打开完整聊天左侧的历史。查看洞察详情时，点右上角向外的双箭头会在右侧打开洞察，保留左侧历史的开合状态。已关闭的洞察标签也能从这里恢复。使用窄窗浮层时，按 `Ctrl+Shift+B`（Mac 用 `⌘⇧B`）即可返回气泡，或先收起右侧栏再点标题栏的向内双箭头。

## 在气泡里使用模组附件

打开 `+` 菜单，用帧贴 1.6 的 **从剪贴板历史附加** 选择文字、色值或图片。也可以点用量环，进入上下文洞察 1.5 的「概览」，把用量快照附加到草稿。两种操作都会保留原有文字，等待你确认发送。

浮语与完整聊天使用同一个附件。草稿中点 `×` 可移除，已发送的附件只读。提供附件的模组停用后显示备用标签，重新启用后恢复原有卡片。已附加的内容由 Everywhere 随草稿或对话保存。

固定高度的空白气泡可显示兼容的开场操作。输入文字后这些操作会收起，清空草稿后恢复。使用自动高度时，空白气泡仍保留单行输入。

## 与另外两个模组一起用

[**帧贴 Framelet 1.5+**](https://github.com/Posyra/framelet)　按 `F2` 框选、标注，提问后直接在气泡看回答。也能选择放入草稿。帧贴可跟随浮语的两条规则，或统一指定视图。在 [`+` 菜单](docs/examples/framelet-actions.zh-Hans.png)中选择「截图标注后附加」或「滚动长截图后附加」，确认后加入当前草稿，原有内容保留。独立标注、截图提问、编辑剪贴板、重截上次区域等入口仍可用。点回答下方的图钉，只将最终正文贴到桌面，剪贴板保持原样。

在气泡内输入时按 `Ctrl+Shift+V`（Mac 用 `⌘⇧V`）调出帧贴历史。气泡保持展开。点文字会替换原选区。将指针停在图片上可看大图，点图片会把它作为附件加入草稿，保留原文和选区。通过 `+` 附加历史记录后可以接着输入。若已切换输入框、会话或更改草稿，浮语不会抢回焦点。若输入位置已经改变，自动粘贴会停止。

[**上下文洞察 Context Insight 1.4+**](https://github.com/Posyra/context-insight)　点输入框右下角的占用环或按 `Ctrl/⌘+Shift+I`，在原位查看概览、时间线、浏览、活动、编队和诊断。点「返回聊天」继续。开启洞察的本地指令后，`/context timeline` 等可直接打开对应页面。帧贴也启用时，点图钉可贴出用量快照。

[![气泡里的上下文洞察，显示用量构成和距离压缩线的余量](docs/examples/insights.zh-Hans.png)](docs/examples/insights.zh-Hans.png)

两个模组均为可选。兼容范围内的旧版帧贴（1.0 起）与上下文洞察（1.1.2 起）保留基础入口。新联动建议使用上述版本，当前均支持至 `<2.0.0`。若工作台未显示连接，请核对版本和启用状态，再重新启用浮语。

## 权限与隐私

- **聊天与附件**　浮语使用当前会话、草稿和已附加内容。选取、拖入和粘贴会读取相应文件或剪贴板。划词和截图由 Everywhere 或帧贴处理。发送时由宿主按原有权限调用你配置的模型及工具。浮语无遥测、独立网络服务或聊天数据库。
- **桌面交互**　定位和外部点击收起使用指针坐标、鼠标按键状态和宿主提供的浮窗事件。浮语不记录按键内容或操作轨迹。全局快捷键需主动配置。缩放时可在内存中短暂渲染聊天控件，过渡后释放，不截取整个桌面。位置记忆会保存屏幕坐标。自定义快捷追问存于本机设置，请勿填入密钥。
- **屏幕共享**　普通对话默认可在胶囊显示标题，悬停预览默认关闭。临时聊天隐藏标题和正文预览。共享前建议选仅显示状态或隐藏浮窗。
- **适用范围**　气泡默认展示已载入的最近 4 轮，可调为 1–15 轮。搜索、编辑旧消息、归档和模态对话框交给完整窗口。无法嵌入的请求会在气泡里等你点开，收起不代表同意。气泡内发起的截图和拾取会留在原草稿中。Wayland 可能限制定位、置顶、全局输入和快捷键。系统无法提供外部点击时，自动收起依赖窗口失焦。

## 开发与验证

使用 .NET 11、Python 3.10+ 与 `Everywhere.Modding.Sdk 1.0.0-beta.5`。复制 `Everywhere.local.props.example` 为 `Everywhere.local.props`，macOS 填写 `.app` 路径，Windows 和 Linux 填写包含 `mod-host.json` 的目录。Windows 也可在 Git Bash 中运行脚本。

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
