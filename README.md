<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/intro-dark.png">
  <img src="docs/images/intro.png" width="100%" alt="Chatlet for Everywhere. A kitten in a mint scarf taps a floating speech balloon above the sea.">
</picture>

# Chatlet

By [Posyra](https://github.com/Posyra)　·　English　·　[简体中文](README.zh-Hans.md)　·　For macOS, Windows and Linux

**Ask without losing your place.** Select a sentence or capture a detail. The answer opens beside it. Click back in the document and the bubble shrinks to a capsule while the reply continues. Click to return, or use the arrows at the top right to open full chat with your unfinished draft.

<a href="https://everywhere.sylinko.com/mods/install/posyra.chatlet">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://everywhere.sylinko.com/badges/mod.svg?theme=dark&amp;lang=en" />
    <img alt="Install in Everywhere" src="https://everywhere.sylinko.com/badges/mod.svg?theme=light&amp;lang=en" height="42" />
  </picture>
</a>
<a href="https://everywhere.sylinko.com/mods/add-source?url=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json&amp;id=posyra.mods">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://everywhere.sylinko.com/badges/source.svg?theme=dark&amp;lang=en" />
    <img alt="Add the Posyra source to Everywhere" src="https://everywhere.sylinko.com/badges/source.svg?theme=light&amp;lang=en" height="42" />
  </picture>
</a>

[Official listing](https://everywhere.sylinko.com/mods/open/posyra.chatlet)　·　[Install from the author’s source](https://everywhere.sylinko.com/mods/install/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json)　·　[Source details](https://everywhere.sylinko.com/mods/open/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json)　·　[Signed index](https://raw.githubusercontent.com/Posyra/chatlet/mod-source/index.json)

The install badge opens the official Everywhere registry. The optional subscription badge adds the author’s signed source `posyra.mods`. Review the mod and source in the app before confirming. Older clients can import a ZIP.

[**Download**](https://github.com/Posyra/chatlet/releases/latest)　·　[Changelog](CHANGELOG.md)　·　[Builds](https://github.com/Posyra/chatlet/actions/workflows/release.yml)　·　[Verify a download](docs/releasing.md#verify-a-download)　·　[Artwork](docs/artwork.md)

[Watch the 29-second walkthrough](docs/examples/walkthrough.mp4)　·　Ask, click back in the document, drag the capsule, inspect usage and zoom both ways with a draft.

[![Read a phrase in context and prepare a follow-up beside it](docs/images/selection.png)](docs/images/selection.png)

## Start with one line

Choose **Chatlet → Open bubble** in the Everywhere sidebar. A new conversation starts on one line. Drag the kitten away from the text you’re reading. Use the target to pick a control, or `+` for images, documents and clipboard content. As an answer arrives the bubble grows to the height you set, then scrolls inside.

[![Single-line editor, attachments, element picker and zoom controls](docs/examples/quick.png)](docs/examples/quick.png)

| To… | Use… |
| --- | --- |
| Return to the document | Click outside to fold. Click or right-click the capsule to return to the bubble. Pin the bubble to keep it open. Moving the pointer away leaves it open. |
| Temporary or saved | Click **Temp / Saved** at the top or press `Ctrl/⌘+G`. Fresh drafts stay in place. Saving a temporary chat keeps its messages. Switching a saved history starts a clean temporary chat, leaving the old history and draft together. |
| Hide Chatlet | Click × at the top right or press `Ctrl/⌘+W`. A running answer continues. |
| Zoom in or out | Click the outward arrows at the top right of the bubble or the inward arrows in the full chat title bar. Press `Ctrl+Shift+B` or `⌘⇧B` on Mac. |
| Fold, expand or hide | Use `Ctrl+Shift+M` or `⌘⇧M`. Double-clicking the header or pressing `Esc` folds by default. Press `Esc` in the capsule or `Ctrl/⌘+W` to hide. |
| Place and resize | Drag the header or capsule to an edge to snap. Drag the bottom corner to resize. Edge docking can also fold the bubble. Use **Center on screen** to bring it back. |
| Read a long answer | Scroll up to pause following. Click **Latest** to catch up. Copy or quote the answer. Where supported, retry a text reply and compare versions with the arrows. |
| Keep asking | Type while a response streams. Expand the queue to move a message back to your draft, remove it or steer the assistant. Expand the task list to check progress when available. |
| Preview files | Click an image or a screen element with a preview to zoom in. Click × or middle-click a draft attachment to remove it. Sent messages show up to three cards at first. Click `+N` for the rest. |

## Select something and click the lightning bolt

Get help, summarize or identify what you picked. The other actions adapt to your selection, including translation and explanation. **Click a name to edit, or its arrow to send now.** Arrows appear only when there are attachments, no draft text and an idle chat. A change to the assistant, files or text invalidates the old send button. Hide the arrows or enable send on action click in Settings. The three custom follow-ups always go into your draft.

[![Quick actions with a separate send arrow next to each action](docs/examples/quick-actions.png)](docs/examples/quick-actions.png)

Click the assistant name to switch models. Everywhere remembers your choice for each existing conversation and restores it with the draft. Choosing an assistant in a blank chat sets the default for future chats. If you delete an assistant, Chatlet falls back to the current default.

The brain icon offers reasoning levels supported by the current model. Some models offer only an on/off choice. The control stays hidden when there are no options. **More** also contains model, reasoning, usage and placement controls. Use arrow keys to navigate and `Esc` to return.

[![Dark bubble with the grouped More menu, selected model, reasoning and usage](docs/examples/options.png)](docs/examples/options.png)

| [![Expand provider-visible reasoning and tool activity](docs/examples/activity.png)](docs/examples/activity.png) | [![An unanswered question in the bubble](docs/examples/question.png)](docs/examples/question.png) |
| --- | --- |
| **Follow the work** · Expand Everywhere’s own activity cards for the reasoning content and tool results made available by the model and host. | **Stay in control** · Answer questions and review permissions in place. The capsule shows a pending request and leaves it for you to decide. |

## Guide a reply in progress

While a reply streams, expand the queue and click **Steer now** to add a correction. The message moves below the current reply. While it says **Waiting to steer**, choose **Queue** to defer it, click the pencil to return the text and attachments to your draft, or click × to remove it. If the queue is paused, choose **Resume**.

[![Tide forecast subagent and a pending correction in the bubble](docs/examples/steering.png)](docs/examples/steering.png)

Expand activity and click a subagent’s name to read its conversation in the right sidebar of full chat. Repeated calls to the same subagent appear together. You can also choose **Open agent chat** under **Agents** in the inline Context Insight view. Your original branch and draft stay in place.

## Install

Each mod works on its own. For all three integrations on Canary 46, use Context Insight 1.6.0, Framelet 1.8.0 and Chatlet 1.4.0 together.

1. Use [Everywhere desktop](https://github.com/Sylinko/Everywhere) `>=1.0.0-canary.20261231.46` and `<2.0.0`. Enable the bundled `everywhere.api` 1.2 or newer within 1.x and set up an assistant. On Canary 40 or 41, keep [1.1.2](https://github.com/Posyra/chatlet/releases/tag/v1.1.2) until you upgrade Everywhere. On Canary 42 or 43, keep [1.2.0](https://github.com/Posyra/chatlet/releases/tag/v1.2.0). On Canary 44 or 45, keep [1.3.0](https://github.com/Posyra/chatlet/releases/tag/v1.3.0).
2. In the [latest release](https://github.com/Posyra/chatlet/releases/latest), download `posyra.chatlet-X.Y.Z.zip` under **Assets**. All three platforms use the same package. The `.sha256` file is for verification. GitHub’s *Source code* archives contain the project sources.
3. Choose **Mods → More (…) → Import package (.zip)**. Select the ZIP as downloaded and enable Chatlet. To update, check the ID `posyra.chatlet` and import a newer version.
4. Set your preferences in **Chatlet** in the sidebar or open **Mods → Chatlet → Settings** for every option. Global shortcuts are optional.

## One conversation, three sizes

Click an image for a closer look. These are real controls in the isolated Everywhere host, with a test assistant, fictional conversation, travel note and illustrated desktop. The six views are available offline in **Mods → Chatlet → Overview**.

| [![Walking directions and a draft follow-up](docs/images/bubble.png)](docs/images/bubble.png) | [![Reply-ready capsule by the bay](docs/images/capsule.png)](docs/images/capsule.png) |
| --- | --- |
| **Bubble** · Read Markdown, copy or quote the answer and switch assistants. | **Capsule** · [Animated dots during generation](docs/examples/responding.png) give way to a completion cue. |
| [![Full conversation with Context Insight open](docs/images/full.png)](docs/images/full.png) | [![Scene matrix, colors and placement settings](docs/images/home.png)](docs/images/home.png) |
| **Full chat** · Explore history, tool details and context usage. | **Workbench** · Choose a view for each entry point and adjust colors, docking and motion. |
| [![An explanation of a phrase selected in a note](docs/images/selection.png)](docs/images/selection.png) | [![An image question passed to Everywhere by Framelet](docs/images/vision.png)](docs/images/vision.png) |
| **Selection** · Compare a reply with the passage and prepare your next question. | **Image** · Check the picture and question that came from Framelet. |

## Choose what opens where

Pick **Bubble**, **Capsule**, **Full** or your last manual choice for each of **11 scenes**. Start with **Default** and change one row. Presets affect scene choices only. Use the curved arrow to undo a preset. Pause **Automatic** to keep your rules and switch by hand.

| Entry point | Default | When it applies |
| --- | --- | --- |
| Selected text | Bubble | Ask through the selection toolbar. To preview a selection without sending, enable auto-attachment of selections in Everywhere and passive selection preview in Chatlet. |
| Screenshot and element picker | Bubble for each | Once Everywhere adds a successful capture to the draft. Cancel to return to the previous view. |
| Framelet question and Framelet draft | Bubble for each | After Framelet admits a question or hands off a draft. The two choices are independent. |
| Other images and files or text | Full for each | When opening with a new attachment. To switch on imports while already in full chat, enable that option in Settings. |
| Shortcut, tray and Home | Full | One display rule. Resuming from the tray keeps the current thread. Starting a chat follows Everywhere’s new-chat preference. |
| Other temporary chats, existing chats and new chats | Full, Last, Full | Fallbacks when there is no more specific entry point. Temporary takes priority over chat history. |

**Style and behavior**　There are 85 options in seven groups. New installations start compact at 428 logical pixels wide and up to 496 high. The 194-wide capsule can show title and status, status alone or a small orb. Light, dark and accent changes follow Everywhere live by default. Override them with a fixed theme or one of six accents, then adjust spacing, type size, corners, opacity and shadow. Resizing sets a fixed height. Re-enable **Shorten for small conversations** to fit content. The old default of automatic brightness with Mint migrates once. Select Mint again to keep it.

**Motion and docking**　Zoom takes 275 ms by default, adjustable from 100 to 550 ms. With **Follow Everywhere**, changes to the host’s motion settings take effect immediately. Select **Gentle fades** or **Off** for a separate Chatlet preference. Large or cross-display transitions can use a lighter effect. Choose separate anchors for automatic and manual launch, including the pointer, last position, chat, corners or center.

**Pinning**　Outside clicks and other focus changes have separate rules. Folding starts immediately and returns to the capsule’s original spot. A bubble opened first folds to its own top-left corner. Drag the capsule to move its return point. The bubble can move independently. You can also fold after inactivity or hide on focus loss. Pin open, keep on top and lock position are independent controls. Menus, file picking, dragging and input method composition suspend folding.

**Keyboard**　The send key follows Everywhere by default. Use `Ctrl/⌘+K` in the editor for quick actions, `Ctrl/⌘+O` for documents and `Ctrl/⌘+Shift+O` for images. Use `Ctrl/⌘+N` for a new chat, `Ctrl/⌘+H` for history, `Ctrl/⌘+D` to pin and `Ctrl/⌘+Alt+Arrows` to nudge. `Shift+F10` opens More. Global launch starts unbound.

## Title bar, extensions and sidebars

In full chat, click `+` in the right sidebar and choose **Chatlet**. Adjust how selections, screenshots and Framelet open, or pause **Automatic**. Choose **Open bubble** or **Capsule** to switch views with your current draft.

[![Chatlet scene preferences alongside an existing conversation](docs/examples/sidebar.png)](docs/examples/sidebar.png)

**Switch to Chatlet** starts pinned in the chat title bar. If you unpin it, the action stays available in Everywhere’s extensions menu. Compatible tools and notices appear above the bubble editor. Scroll the area when it fills up or disable **Show chat extensions in the bubble**. The usage meter has its own switch.

Use `Ctrl/⌘+H` to open History on the left in full chat. From the inspector, click the outward arrows to open Context Insight on the right while keeping History as you left it. This also restores a closed inspector tab. When the compact overlay covers the title bar, use `Ctrl+Shift+B` or `⌘⇧B` on Mac to return to the bubble, or collapse the right sidebar first and select the inward arrows.

## Use mod attachments in the bubble

Open `+` and select **Attach from history** with Framelet 1.6 to add text, a color or an image. Or open the meter and select **Attach usage to draft** in Context Insight 1.5. Both actions keep your existing text and wait for you to send.

The bubble and full chat share the same attachments. Click `×` to remove one from a draft. Sent attachments are read-only. Disabling a provider shows a fallback label. Enabling it restores the custom chip. Everywhere retains the attached content with the draft or conversation.

A blank fixed-height bubble can show compatible starter actions. Start typing to hide them, or clear the draft to bring them back. Automatic height keeps the single-line launcher.

## With other mods

[**Framelet 1.5+**](https://github.com/Posyra/framelet)　Press `F2` to select, annotate and ask. Open the reply directly in the bubble or deliver a draft first. Framelet can follow Chatlet’s two scene rules or choose one view for both. Choose **Capture and attach** or **Stitch and attach** in the [`+` menu](docs/examples/framelet-actions.png) to add the result to the current unsent draft. Screenshot questions, standalone annotation, clipboard editing and repeat capture are still available. Pin the final answer on your desktop without touching the clipboard.

While typing in the bubble, open Framelet history with `Ctrl+Shift+V` or `⌘⇧V` on Mac. The bubble stays open. Choosing text replaces your selection. Hover over a picture for a larger preview. Selecting it adds an attachment and leaves the text and selection intact. After attaching an item from the `+` menu, keep typing in the same field. Chatlet leaves focus alone if you switched fields, changed chats or edited the draft. Moving the insertion point cancels automatic paste.

[**Context Insight 1.4+**](https://github.com/Posyra/context-insight)　Click the live meter at the lower right of the composer or press `Ctrl/⌘+Shift+I`. Check the overview, timeline, browser, activity, agents or diagnostics in place. Choose **Back to chat** to continue. With local commands enabled in Context Insight, `/context timeline` opens that view directly. Add Framelet to pin a usage snapshot.

[![Inspect context usage, sources and remaining headroom in the bubble](docs/examples/insights.png)](docs/examples/insights.png)

Both are optional. Earlier compatible versions retain basic entry points, starting with Framelet 1.0 and Context Insight 1.1.2. Use the versions above for the new integrations. Both ranges end at `<2.0.0`. If a connection is missing, check that the companion is enabled and compatible, then re-enable Chatlet.

## Privacy and limits

- **Messages and attachments**　Chatlet reads the current conversation, draft and attachments. Picking, dropping and pasting read the chosen files or clipboard contents. Everywhere or Framelet handles selections and captures. On submission, Everywhere contacts the configured models and tools with its usual permissions. Chatlet has no telemetry, separate network client or conversation database.
- **Desktop access**　Placement and outside-click folding use pointer position, mouse-button state and the host’s overlay notifications. Chatlet keeps no keystroke or pointer log. Global shortcuts are optional. Zoom can briefly render the chat controls in memory and releases them after the transition. It does not capture the desktop. Position memory stores coordinates. Keep secrets out of locally saved prompts.
- **Screen sharing**　Saved chats can show the title in the capsule by default. Hover previews are opt-in. Temporary chats hide titles and previews. Use status only or hide Chatlet before sharing.
- **Scope**　The bubble shows four loaded turns by default, adjustable from 1 to 15. Search, edits to earlier messages, archived sessions and dialogs use full chat. If a request needs that window, the bubble waits for you to open it. Screenshots and picks from the bubble stay in the original draft. Wayland may restrict placement, window levels, global input and shortcuts. If the desktop cannot report outside clicks, automatic folding depends on window deactivation.

## Develop and verify

Use .NET 11, Python 3.10+ and `Everywhere.Modding.Sdk 1.0.0-beta.5`. Copy `Everywhere.local.props.example` to `Everywhere.local.props`. Point it to the `.app` on macOS or the folder containing `mod-host.json` on Windows and Linux. Git Bash can run the shell scripts on Windows.

```sh
./build.sh Release -t:EverywherePack -warnaserror
./proof.sh --integration --bundle
./proof.sh --companions
./proof.sh --examples
python3 -m unittest discover -s tests/automation -v
python3 -m build.ci
```

The companion tests and example renderer download two pinned releases, check their hashes and activate them in a temporary profile. Model replies come from an offline fixture. Local packages land in `bin/Release/net11.0/` and proof images in `proof-out/`. The [release guide](docs/releasing.md) covers native windows, upgrades and provenance. The [artwork notes](docs/artwork.md) include the image prompts and walkthrough recorder.

An independent community mod under [Apache-2.0](LICENSE). See [NOTICE](NOTICE) for credits.
