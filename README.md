<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/intro-dark.png">
  <img src="docs/images/intro.png" width="100%" alt="Chatlet for Everywhere. A kitten in a mint scarf taps a floating speech balloon above the sea.">
</picture>

# Chatlet

By [Posyra](https://github.com/Posyra)　·　English　·　[简体中文](README.zh-Hans.md)　·　For macOS, Windows and Linux

**Ask a question without losing your place.** Select a sentence and ask from Everywhere’s selection toolbar. The answer opens beside the passage. Fold the bubble into a capsule while you read. When the reply is ready, click to continue or use the diagonal arrows to take the whole conversation, including your unfinished draft, into full chat. Your caret and selection stay in place when the draft is unchanged.

<a href="https://everywhere.sylinko.com/mods/install/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json">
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

[Open in the app](https://everywhere.sylinko.com/mods/open/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json)　·　[Signed index](https://raw.githubusercontent.com/Posyra/chatlet/mod-source/index.json)　·　[Install from the official registry](https://everywhere.sylinko.com/mods/install/posyra.chatlet) (once listed)

The badges use Everywhere’s launch pages. Install and subscribe use Posyra’s independent signed source `posyra.mods`. Review the source before confirming. Older clients can import the ZIP below.

[**Download**](https://github.com/Posyra/chatlet/releases/latest)　·　[Changelog](CHANGELOG.md)　·　[Builds](https://github.com/Posyra/chatlet/actions/workflows/release.yml)　·　[Verify a download](docs/releasing.md#verify-a-download)　·　[Artwork](docs/artwork.md)

[Watch the 26-second walkthrough](docs/examples/walkthrough.mp4)　·　Ask about a sentence, follow up, drag the capsule and take a draft into full chat.

[![Read a phrase in context and prepare a follow-up in a floating bubble](docs/images/selection.png)](docs/images/selection.png)

## Start with one line

Open **Chatlet → Open bubble** from the Everywhere sidebar. A new chat starts as a single line. Drag its icon to move it. Use `+` to add a screenshot or file. Once you send, the bubble grows with the reply and starts scrolling at your chosen height.

[![Single-line editor with attachment and expand controls](docs/examples/quick.png)](docs/examples/quick.png)

| To… | Use… |
| --- | --- |
| Switch between chat and bubble | Click the colorful balloon in the full chat title bar or the diagonal arrows in the bubble. Press `Ctrl+Shift+B` or `⌘⇧B` on Mac. |
| Make room to read | Click minus, double-click the header or press `Esc`. Click the capsule to expand or right-click for full chat. `Ctrl+Shift+M` or `⌘⇧M` also folds and expands. |
| Park a reply nearby | Drag the header. Release near an edge to snap, or set **At edge → Fold** to tuck it away. Drag the bottom-right corner to resize. |
| Read a long answer | Scroll up to pause following. Click **Latest** to catch up. Regenerate the latest text reply and compare versions using the arrows. |
| Follow up | Click the quote mark to append the answer or the bolt to insert a saved prompt. Review before sending. The `+` menu also opens Everywhere’s screenshot and element pickers. |
| Hide and recover | Press `Esc` again in the capsule or use `Ctrl+W` / `⌘W` in either floating view. **Recenter** in the sidebar brings it back to the middle of the screen. |

## Install

1. Use [Everywhere desktop](https://github.com/Sylinko/Everywhere) `>=1.0.0-canary.20261214.40` and `<2.0.0`. Set up an assistant in Everywhere.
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

**Style and motion**　Compact by default, 386 logical pixels wide and up to 432 high. Choose from six accents, light or dark themes, two spacing options, type size, corner radius, opacity, shadows and message effects. Resizing by hand sets a fixed size. Re-enable **Shorten for small conversations** to fit the content. Follow reduced motion on Mac and Windows, choose gentle fades or turn animation off.

**Pinning and placement**　Pin keeps the bubble open when it loses focus or goes idle. **Always on top** controls its window level separately. **Lock position** blocks dragging and resizing. Automatic and manual opens can start in different places.

**Keyboard**　The editor follows Everywhere’s send-key preference by default. During text composition, the input method gets Enter and Escape first. In the bubble, `Ctrl/⌘+N` starts a chat, `Ctrl/⌘+H` opens history, `Ctrl/⌘+D` toggles the pin, `Ctrl/⌘+Alt+Arrow` nudges the window and `Shift+F10` opens more actions. The optional global shortcut starts unbound. Check its status in the workbench after assigning one.

## With other mods

- [**Framelet**](https://github.com/Posyra/framelet) `>=1.0.0` and `<2.0.0`. Select and annotate an image. Choose whether to send it or add it to a draft in Framelet. Chatlet shows the delivered turn without submitting it again. Open the Framelet workspace from the bubble’s `+` menu.
- [**Context Insight**](https://github.com/Posyra/context-insight) `>=1.1.2` and `<2.0.0`. Click the bubble’s header icon or press `Ctrl/⌘+Shift+I` for insights. With its local commands enabled, Context Insight handles `/context timeline` and related shortcuts on-device. If the mod is connected but its handler is unavailable, matching drafts open in full chat for review.

Both companions are optional. If either appears inactive, check its version and enable it, then disable and re-enable Chatlet so Everywhere can resolve the optional dependencies again.

## Privacy and limits

Chatlet reads the current conversation, draft and attached material. It uses Everywhere’s sending, stopping, queue and approval flows. It has no separate model service or conversation database. Copying takes an explicit click. Everywhere or the originating mod handles screen captures, selected text and model calls under its own permission, retention and sending settings.

The capsule defaults to status only. Hover previews are opt-in. Temporary chats never show their titles or message previews in the capsule. Position memory saves screen coordinates and relative placement. Saved prompts live in local settings. Keep secrets out of them and hide floating windows before sharing your screen.

Full chat handles edits to earlier messages, searches, read-only conversations, dialogs and tool approvals. The bubble shows the last four turns by default, adjustable from 1 to 15. Wayland compositors may restrict global pointer position, exact placement, window levels and global shortcuts. You can still open Chatlet from the sidebar and drag the header.

## Develop and verify

Use .NET 11, Python 3.10+ and `Everywhere.Modding.Sdk 1.0.0-beta.4`. Copy `Everywhere.local.props.example` to `Everywhere.local.props`. Point it to the `.app` on macOS or the folder containing `mod-host.json` on Windows and Linux. Git Bash can run the shell scripts on Windows.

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
