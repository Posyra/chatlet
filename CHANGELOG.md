# 更新日志 / Changelog

## [1.4.0] - 2027-01-01

### 在气泡中引导回复，从侧栏调整浮语

- 在聊天右侧栏点 `+`，选择 **浮语**，即可查看和调整场景与视图。窄窗口也能看清入口和标签，调整设置不会切走当前对话。
- 回复生成期间，排队消息留在队列里。点 **立即引导** 后，消息会进入对话。尚未处理的引导可改回排队、撤回到草稿或移除。折叠过程不再藏起引导消息。
- 气泡与完整聊天共用当前会话的助手选择和推理选项。点开子助手活动或上下文洞察 1.6.0 的编队卡片，可在原生侧栏查看多轮记录。目标已失效时保留气泡和草稿。
- 与帧贴 1.8.0 搭配时，从历史粘贴或添加附件后可在原选区继续输入。图片只添加一次。切换窗口、移动焦点或修改草稿后不会抢回输入位置。动画实时跟随宿主偏好。
- **升级**　需要 Everywhere `1.0.0-canary.20261231.46` 或更新的 1.x 版本，并启用内置 `everywhere.api` 1.2 或更新的 1.x 版本。Canary 44、45 请保留 v1.3.0。帧贴与上下文洞察均为可选联动。

### Steer replies in the bubble and manage Chatlet from the sidebar

- Select `+` in the chat sidebar, then **Chatlet**. Adjust scenes and views without switching conversations. Controls and titles remain accessible in narrow windows.
- Queued messages stay in the tray. **Steer now** moves a message into the conversation, where it stays visible even when activity is collapsed. Pending instructions can return to the queue, move back to the draft or be removed.
- The bubble follows the assistant and reasoning options for this chat. Open a subagent’s conversation from activity or the Agents view in Context Insight 1.6.0. A stale link leaves the bubble and draft in place.
- With Framelet 1.8.0, paste or attach from history and resume typing with the original selection. Images are attached once. Switching windows, moving focus or editing the draft prevents unwanted refocusing. Animations follow the host preference.
- **Upgrade**　Use Everywhere `1.0.0-canary.20261231.46` or a newer 1.x build with the bundled `everywhere.api` 1.2 or later in the 1.x series enabled. Keep v1.3.0 on Canary 44 or 45. Framelet and Context Insight are optional.

## [1.3.0] - 2026-12-28

### 在浮语气泡中使用模组附件

- 气泡和完整聊天共用宿主附件。草稿中可以预览和移除，历史中只读。提供附件的模组停用后会显示备用标签，重新启用后恢复卡片。
- 启用帧贴 1.6，可从 `+` 菜单附加剪贴板历史和收藏。启用上下文洞察 1.5，可从气泡的用量环附加统计快照。两项联动均可选，操作后保留原有草稿并等待你发送。
- 修复有文字选区时增删附件可能导致光标跳转或编辑器异常的问题。兼容宿主减少动态效果偏好。使用 `everywhere.api` 1.1 时，固定高度的空白气泡显示适用的开场操作。开始输入后自动收起，自动高度下保留单行输入。
- **升级要求**　请先更新至 Everywhere `1.0.0-canary.20261223.44` 或更新的 1.x 版本并启用内置 `everywhere.api`。Canary 42、43 请保留 v1.2.0。

### Use mod attachments in the bubble

- The bubble and full chat share host-owned attachments. Review or remove a draft chip and read it in history. When its provider is disabled, a fallback label takes its place. Enabling the provider restores its custom view.
- With Framelet 1.6, open `+` to attach recent clips or favorites. With Context Insight 1.5, open the meter to attach a usage snapshot. Both integrations are optional. Your draft stays in place until you send it.
- Adding or removing attachments preserves selections without reloading the editor. The bubble follows the host’s reduced motion setting. With `everywhere.api` 1.1, blank fixed-height bubbles show compatible starter actions until you type. Automatic height retains the single-line launcher.
- **Upgrade**　Use Everywhere `1.0.0-canary.20261223.44` or later in the 1.x series with the bundled `everywhere.api` enabled. Stay on v1.2.0 for Canary 42 or 43.

## [1.2.0] - 2026-12-20

### 把聊天扩展带进气泡

- 「切换至浮语气泡」接入 Everywhere 的标题栏和扩展菜单，可自行固定。气泡能显示支持浮窗的输入工具和提示，按原顺序排列，内容多时独立滚动。可在「在气泡中显示聊天扩展」中关闭，用量环单独控制。
- `Ctrl/⌘+H` 打开完整聊天左侧的会话历史。搭配上下文洞察 1.4，点用量环可原位看详情，点向外双箭头可将洞察打开在右侧，已关闭的标签也可恢复。窄窗浮层打开时，按 `Ctrl+Shift+B`（Mac 用 `⌘⇧B`）可直接回到气泡。
- 搭配帧贴 1.5，可从 `+` 菜单把标注图或滚动长图附加到原草稿。选择剪贴板历史时，正在输入的气泡保持展开，粘贴会替换原选区。保留截图提问、回答贴图、用量快照、场景规则与原有快捷键。
- **升级要求**　先更新至 Everywhere `1.0.0-canary.20261219.42` 或更新的 1.x 版本，启用内置 `everywhere.api` 后导入 ZIP。Canary 40 或 41 请保留 1.1.2。帧贴与上下文洞察均为可选。

### Bring compatible chat extensions into the bubble

- Pin **Switch to Chatlet** in the Everywhere title bar or open it from Extensions. Compatible tools and notices appear in a scrollable area above the editor. **Show chat extensions in the bubble** and the usage meter have separate switches.
- `Ctrl/⌘+H` opens History on the left in full chat. With Context Insight 1.4, open the meter in place and use the outward arrows to show the inspector on the right, even if its tab was closed. Use `Ctrl+Shift+B` or `⌘⇧B` on Mac to return while a compact overlay is open.
- With Framelet 1.5, use `+` to annotate or stitch and attach an image to the current unsent draft. The active bubble stays open when you choose a history item, and paste replaces the original selection. Screenshot questions, answer pins, usage snapshots, scene rules and shortcuts remain available.
- **Upgrade**　Use Everywhere `1.0.0-canary.20261219.42` or a later 1.x build with the bundled `everywhere.api` enabled. Keep 1.1.2 on Canary 40 or 41. Framelet and Context Insight remain optional.

## [1.1.2] - 2026-12-17

### 胶囊回到原位，窗口平滑切换

- 从胶囊展开后，收起时回到原位。气泡可独立移动，再展开时记住上次的气泡位置。若先打开气泡，首次收起落在气泡的左上角。
- 取消外部点击后的固定等待及对应设置。中途反向切换会从当前画面接续，关闭时正文保持原有排版。输入法选词、菜单和文件选择仍受保护。
- macOS 浮窗同步更新位置、尺寸和绘图层，修复屏幕底部开合时的短暂跳动和缩小。切到完整聊天时，目标画面就绪后再移除气泡，避免空白和历史抽屉的残余遮罩。修复圆球预览后图标错位。
- 在顶部直接隐藏或切换临时与持久会话，也可按 `Ctrl/⌘+G` 切换。已有记录的持久会话会保留原记录和草稿，另开临时对话。图片可点开查看，文件、选中文字和屏幕元素使用紧凑卡片。
- **升级提示**　默认跟随 Everywhere 的明暗和强调色。原有自动明暗搭配薄荷色的配置会迁移一次，仍可手动选回。配合帧贴新版可截入气泡或胶囊，也可在帧贴设置中隐藏。

### Return to the original capsule

- Fold back to the original capsule even after moving the bubble. Reopen at the bubble’s own location. A bubble opened first folds to its top-left corner.
- Removed the fixed pre-fold delay and its setting. Rapid reversals continue from the visible frame. Text keeps its layout during dismissal. Menus, file pickers and IME input still suspend folding.
- On macOS the floating window updates its position, size and drawing layer together. This fixes a jump or a shrunken capsule at the bottom edge. Full chat paints before the outgoing surface retires, avoiding gaps and a transient history overlay. The orb stays centered after hover preview.
- Hide Chatlet or switch between temporary and saved chats in the header. `Ctrl/⌘+G` also switches chat mode. A saved chat with history keeps its messages and draft when you open a temporary chat. Preview images and review compact file, selection and element cards.
- **Upgrading**　Chatlet follows Everywhere’s theme and accent by default. The old automatic theme with Mint migrates once. You can select Mint again. Framelet now includes the bubble or capsule in screenshots unless you opt out in Framelet settings.

## [1.1.1] - 2026-12-16

### 从胶囊原地展开

- 修复屏幕底部展开时先闪到左上角、气泡首帧闪现和附件改变窗口高度时的位置跳动。输入、截图和连续选取元素时保持气泡，完整聊天由你主动展开。
- 顶部可直接隐藏或切换临时与持久会话。`Ctrl/⌘+G` 也能切换。已有记录的持久会话会保留原记录和草稿，另开临时对话。保存临时会话会保留已发送的消息。
- 图片可点开查看，文件、选中文字和屏幕元素使用紧凑卡片。多行附件可滚动，已发送的附件可以展开。更多菜单使用圆角键盘焦点，保留方向键导航。
- 明暗和强调色默认跟随 Everywhere。旧版自动明暗搭配薄荷色的配置会切换一次，仍可手动选回。与帧贴 1.4.1 联用时，截图会保留当前气泡或胶囊，帧贴设置可关闭此行为。

### Expand in place

- Keep the first frame anchored near screen edges. Typing, screenshots and successive element picks stay in the bubble until you choose full chat.
- Hide or switch between temporary and saved chats in the top bar. `Ctrl/⌘+G` also switches. Starting a temporary chat from saved history preserves the original draft and messages. Saving a temporary chat keeps its messages.
- Preview images and browse compact attachment cards. A scrollable strip keeps Send within reach. Keyboard navigation in More uses a rounded focus cue.
- Follow Everywhere’s appearance and accent live by default. The old automatic theme with Mint migrates once. You can choose Mint again. Framelet 1.4.1 can capture the visible bubble or capsule and offers an exclusion switch.

## [1.1.0] - 2026-12-16

### 同一段对话，三种大小

- **点回原文就收起。** 气泡缩成可拖动的胶囊，回答继续生成。点胶囊展开，点气泡右上角的双箭头放大，点完整聊天标题栏的向内箭头缩回。保留会话、草稿、附件和未改动的光标位置。固定展开可暂时停用点外收起。
- **在原处看进度。** 展开宿主提供的思考内容、工具调用与返回结果，在气泡里回答问题、处理授权、查看任务和管理排队消息。收起不会自动批准任何操作。
- **点闪电提问。** 帮我解决这个问题、总结、这是什么、翻译等指令跟随当前选区。只有附件时，点名称编辑或点右侧箭头直接发送。图片和文件可多选、拖入或粘贴，也可连续选取控件。按模型实际能力切换思考选项。
- **更紧凑的菜单。** 当前模型、思考等级和用量一目了然。固定展开、置顶、锁定位置独立控制。提供 11 类场景和 85 项设置，支持六种配色与减少动效。
- **可选联动。** [上下文洞察 1.3.0](https://github.com/Posyra/context-insight/releases/tag/v1.3.0) 在输入框右下角提供实时占用环和原位详情。[帧贴 1.4.0](https://github.com/Posyra/framelet/releases/tag/v1.4.0) 可让截图提问或草稿直达气泡，也能固定回答或用量快照。

支持 Everywhere `>=1.0.0-canary.20261214.40` 且 `<2.0.0`。导入新 ZIP 即可升级并保留原有设置。首次使用的普通胶囊默认可见标题，临时聊天始终隐藏标题和预览。可在设置中改为仅显示状态。

[中文演示](https://github.com/Posyra/chatlet/blob/v1.1.0/docs/examples/walkthrough.zh-Hans.mp4) · [操作示例与权限说明](https://github.com/Posyra/chatlet/blob/v1.1.0/README.zh-Hans.md)

### One conversation, three sizes

- Click outside to fold into a movable capsule while the answer streams. Click to return, or zoom both ways from the title bars. Keep your draft, attachments and cursor when the draft is unchanged.
- Expand provider-visible reasoning and tool activity, answer questions, review consent requests, follow tasks and manage the queue in place. Folding never grants permission.
- Use the lightning menu for context-aware actions. With attachments alone, click a name to edit or its arrow to send. Add images, documents and multiple elements. Switch assistants and choose only reasoning options the current model supports.
- A compact More menu puts model, usage and placement together. Configure 11 scenes, six accents, motion and 85 settings.
- Optional [Context Insight 1.3.0](https://github.com/Posyra/context-insight/releases/tag/v1.3.0) adds a live meter and an inline inspector. [Framelet 1.4.0](https://github.com/Posyra/framelet/releases/tag/v1.4.0) routes image questions and drafts directly to the bubble, and can pin an answer or usage snapshot.

Import the ZIP over your current installation to retain preferences. On a fresh install the capsule can show a saved chat’s title. Temporary chats hide titles and previews. Select status only before screen sharing.

[Watch the walkthrough](https://github.com/Posyra/chatlet/blob/v1.1.0/docs/examples/walkthrough.mp4) · [Controls and permissions](https://github.com/Posyra/chatlet/blob/v1.1.0/README.md)

## [1.0.0] - 2026-12-15

### 浮语首次发布

把回答放到正在看的内容旁边。空白对话从一行输入开始，发送后随回答长高。拖动标题栏可以停靠，收成胶囊后仍能等到回复。点斜向双箭头，带着原来的草稿、选区、附件和生成中的回答回到完整聊天。

- **按场景打开**　划词、截图、控件拾取、帧贴提问与草稿等 11 种入口可分别设置。侧栏工作台支持暂停自动切换和撤销预设。
- **原地追问**　使用 Everywhere 的助手、流式 Markdown 和发送命令。可以引用、插入快捷追问、重新生成最近的文字回答并比较版本。确认和授权仍由完整聊天处理。
- **按习惯调整**　默认紧凑布局，支持 6 种配色、两档间距、尺寸与透明度、吸附、失焦和空闲行为、可中途反向的动效及减少动态效果。
- **可选联动**　从帧贴接收图片与问题，点击气泡图标回到当前对话的上下文洞察。两款模组均可选。

安装后打开侧栏 **浮语 → 打开气泡**。在聊天窗口中按 `Ctrl+Shift+B` 切换视图，`Ctrl+Shift+M` 收起或展开，macOS 使用 `⌘⇧B` 和 `⌘⇧M`。全局唤起、仅划词预览和胶囊悬停预览默认关闭。

[观看 26 秒中文演示](https://github.com/Posyra/chatlet/blob/v1.0.0/docs/examples/walkthrough.zh-Hans.mp4)

### Chatlet’s first release

Start in one line. Read a streaming answer in a movable bubble, fold it into a capsule while you work, then return to the same full conversation with your draft, text selection and attachments intact.

- Choose the view for 11 entry points, including selections, screenshots, element picks and Framelet questions or drafts.
- Switch assistants, quote replies, prepare saved follow-ups and compare alternative text answers. Full chat handles permission prompts.
- Customize placement, snapping, focus, idle behavior, six accents, spacing, opacity, shortcuts and motion. The compact layout is the default.
- Connect Framelet and Context Insight independently. Both are optional.

Open **Chatlet → Open bubble** in the sidebar. In a chat window, `Ctrl+Shift+B` switches views and `Ctrl+Shift+M` folds or expands. On Mac use `⌘⇧B` and `⌘⇧M`. The global shortcut and passive previews are opt-in. Wayland may limit absolute placement and global shortcuts.

[Watch the 26-second walkthrough](https://github.com/Posyra/chatlet/blob/v1.0.0/docs/examples/walkthrough.mp4)
