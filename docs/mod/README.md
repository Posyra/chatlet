# Chatlet

**Ask without losing your place.** An independent community mod by [Posyra](https://github.com/Posyra). Select a sentence and ask from Everywhere’s selection toolbar. Click back in the document and the bubble folds into a capsule while the answer continues.

Use Everywhere Canary 46 (`1.0.0-canary.20261231.46`) or a later 1.x build. Enable the bundled `everywhere.api` 1.2 or newer within 1.x. Keep 1.2.0 on Canary 42 or 43. On Canary 44 or 45, keep 1.3.0.

Each mod works on its own. For all three integrations on Canary 46, use Context Insight 1.6.0, Framelet 1.8.0 and Chatlet 1.4.0 together.

## One conversation, three sizes

- **Bubble**　Choose **Open bubble** in the sidebar or click the inward arrows in full chat. A new conversation starts on one line. Drag the kitten or header to move, or the bottom corner to resize. The window snaps to edges by default.
- **Retention**　Use **Temp / Saved** or `Ctrl/⌘+G`. Fresh drafts stay in place. Save temporary chats with their messages, or start a clean temporary chat while retaining a saved conversation and its draft. Click × to hide Chatlet.
- **Capsule**　Click outside or press `Esc` to fold. The capsule returns to its own spot, or the bubble’s top-left corner on the first fold. Click or right-click the capsule to continue in the bubble. Drag it to move. Pin the bubble open or turn off outside-click folding in Settings.
- **Full chat**　Click the outward arrows at top right for search, history and edits to earlier messages. Click the inward arrows to return with your draft, strategy and attachments intact.

## Select, then ask

- Use `+` for images, documents, a screenshot or clipboard content. Drop files directly or click the target to pick one or more windows or controls.
- Click an image or a screen element with a preview to zoom in. Click × or middle-click a draft attachment to remove it. Sent messages show up to three cards at first. Click `+N` for the rest.
- Open the lightning menu to get help, summarize or identify a selection. With attachments alone, click a name to edit or its arrow to send immediately. Both behaviors are configurable. Custom follow-ups always go into the draft.
- Choose an assistant and model in the composer. Everywhere remembers your choice for each existing conversation and restores it with the draft. Choosing an assistant in a blank chat sets the default for future chats. If you delete an assistant, Chatlet falls back to the current default. Reasoning options follow the model and are also available under **More**. Expand activity to see provider-visible reasoning, tool calls and progress. Answer questions and approve or decline requests yourself.
- While a reply streams, expand the queue and click **Steer now** to add a correction. The message moves below the current reply. While it says **Waiting to steer**, choose **Queue** to defer it, click the pencil to return the text and attachments to your draft, or click × to remove it. If the queue is paused, choose **Resume**. Check the task list when one is available. Scroll up to pause following and use **Latest** to return.

## Title bar, extensions and sidebars

In full chat, click `+` in the right sidebar and choose **Chatlet**. Adjust how selections, screenshots and Framelet open, or pause **Automatic**. Choose **Open bubble** or **Capsule** to switch views with your current draft.

Expand activity and click a subagent’s name to read its conversation in the right sidebar of full chat. Repeated calls to the same subagent appear together. You can also choose **Open agent chat** under **Agents** in the inline Context Insight view. Your original branch and draft stay in place.

**Switch to Chatlet** starts pinned in the chat title bar. If you unpin it, the action stays available in Everywhere’s extensions menu. Compatible tools and notices appear above the bubble editor. Scroll the area when it fills up or disable **Show chat extensions in the bubble**. The usage meter has its own switch.

Use `Ctrl/⌘+H` to open History on the left in full chat. From the inspector, click the outward arrows to open Context Insight on the right while keeping History as you left it. This also restores a closed inspector tab. When the compact overlay covers the title bar, use `Ctrl+Shift+B` or `⌘⇧B` on Mac to return to the bubble, or collapse the right sidebar first and select the inward arrows.

## Use mod attachments in the bubble

Open `+` and select **Attach from history** with Framelet 1.6 to add text, a color or an image. Or open the meter and select **Attach usage to draft** in Context Insight 1.5. Both actions keep your existing text and wait for you to send.

The bubble and full chat share the same attachments. Click `×` to remove one from a draft. Sent attachments are read-only. Disabling a provider shows a fallback label. Enabling it restores the custom chip. Everywhere retains the attached content with the draft or conversation.

A blank fixed-height bubble can show compatible starter actions. Start typing to hide them, or clear the draft to bring them back. Automatic height keeps the single-line launcher.

## Optional companions

With Framelet 1.5 or later, open `F2` questions and drafts in the bubble or pin a final answer on your desktop. Use `+` to annotate or stitch an image for the current draft. Open history with `Ctrl+Shift+V` or `⌘⇧V` on Mac. The active bubble stays open while you choose a result for the original field. With Context Insight 1.4 or later, click the meter at the lower right of the composer to inspect usage, tools and the timeline. Return to your draft in place. With both mods you can also pin a usage snapshot.

Choosing text replaces your selection. Hover over a picture for a larger preview. Selecting it adds an attachment and leaves the text and selection intact. After attaching an item from the `+` menu, keep typing in the same field. Chatlet leaves focus alone if you switched fields, changed chats or edited the draft.

## Customize and navigate

With **Follow Everywhere**, changes to the host’s motion settings take effect immediately. Select **Gentle fades** or **Off** for a separate Chatlet preference.

Light, dark and accent changes follow Everywhere by default. Select the first color dot to restore this. The sidebar has independent choices for selections, screenshots, elements and Framelet. Open all settings to change size, docking, accent, type, timing and motion. Manual resizing fixes the height. Enable **Shorten for small conversations** to let it grow with the answer again.

Use `Ctrl+Shift+B` to switch views and `Ctrl+Shift+M` to fold or expand. On Mac use `⌘⇧B` and `⌘⇧M`. In the editor, `Ctrl/⌘+K` opens quick actions. `Shift+F10` opens More. The global shortcut starts unbound.

## Permissions and privacy

Chatlet reads the active conversation, draft and attachments. You initiate file selection, clipboard operations, screenshots and element picks. Everywhere handles model and tool requests under its usual permissions. Chatlet has no telemetry, separate network client or conversation database.

Placement and outside-click folding use pointer coordinates, mouse-button state and the host’s overlay notifications. Chatlet keeps no keystroke or pointer log. Zooming may render a brief in-memory view of the chat window, released at the end of the transition. Position memory stores coordinates. Ordinary capsules can show a title by default. Temporary chats hide titles and previews. Switch to status only or hide Chatlet before screen sharing.
