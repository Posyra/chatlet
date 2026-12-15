# Posyra Mods · 作者签名源

[订阅到 Everywhere / Subscribe](https://everywhere.sylinko.com/mods/add-source?url=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json&id=posyra.mods) · [索引 / Index](https://raw.githubusercontent.com/Posyra/chatlet/mod-source/index.json) · [公钥 / Public key](signing.pub) · [发行包记录 / Release pins](releases.json)

这是 Posyra 维护的独立社区模组源，标识为 `posyra.mods`。使用 Everywhere 打开安装页后，请核对模组、作者与来源，再决定是否信任和安装。三个模组都能单独使用。官方源的审核与发布由 Everywhere 维护者独立处理。

This independent source uses the Everywhere SDK’s signed format-2 index. It is maintained by Posyra. Check the source, publisher and permissions in the client before installing. The three mods work independently. Listing in the official registry is a separate review process.

| 模组 / Mod | 安装 / Install | 代码、功能和权限 / Source and permissions |
| --- | --- | --- |
| 浮语 · Chatlet | [打开安装页 / Install](https://everywhere.sylinko.com/mods/install/posyra.chatlet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json) | [Posyra/chatlet](https://github.com/Posyra/chatlet) |
| 上下文洞察 · Context Insight | [打开安装页 / Install](https://everywhere.sylinko.com/mods/install/posyra.context-insight?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json) | [Posyra/context-insight](https://github.com/Posyra/context-insight) |
| 帧贴 · Framelet | [打开安装页 / Install](https://everywhere.sylinko.com/mods/install/posyra.framelet?sourceUrl=https%3A%2F%2Fraw.githubusercontent.com%2FPosyra%2Fchatlet%2Fmod-source%2Findex.json) | [Posyra/framelet](https://github.com/Posyra/framelet) |

## How updates work

The `main` branches build universal ZIPs and publish GitHub attestations. This branch contains a signed index, release pins and extracted public resources. Installation fetches the original versioned release from the corresponding project. GitHub validates the workflow identity and source revision. The Everywhere signature binds the index, package ID, version, digest and size to this source’s key.

For maintainers, work in a separate clone of `mod-source`. Use Python 3.10+, .NET 11, GitHub CLI with read access to public attestations, curl and `Everywhere.Modding.Sdk` 1.0.0-beta.4. Run the following check to compare public releases, signed metadata and extracted files without publishing anything.

```sh
python3 refresh.py
```

To promote all current stable versions after reviewing the changes, point the tool to the installed SDK and the original signing key kept outside the checkout. It checks the public downloads, release checksums, source commits and GitHub-hosted workflow attestations before asking the SDK to sign. It refuses to replace the key, downgrade a version or reuse a version with different bytes.

```sh
python3 refresh.py --update --sdk "$EVERYWHERE_MODDING_SDK_DLL" --key "$SIGNING_KEY_FILE"
python3 refresh.py
git diff --check
git status --short
```

Inspect the index, pins, public key, icons and localized guides before committing those files to `mod-source`. Only the latest stable version of each project is promoted here. Previous versions remain in the projects’ release histories. Keep the signing key offline between updates. Never commit or upload private keys to this branch.
