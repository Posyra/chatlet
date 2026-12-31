using Microsoft.Extensions.DependencyInjection;
using Everywhere.Interop;
using Everywhere.Harness;
using Avalonia;
using Avalonia.Threading;
using Everywhere.I18N;
using Everywhere.Modding.Testing;
using Posyra.Chatlet;
using Posyra.Chatlet.Proof;
using Posyra.Chatlet.Services;

var output = Path.GetFullPath(args.Length > 0 ? args[0] : "proof-out");
Directory.CreateDirectory(output);
var profile = Directory.CreateTempSubdirectory("chatlet-proof-");
Environment.SetEnvironmentVariable("EVERYWHERE_DATA_DIR", Path.Combine(profile.FullName, "data"));
Environment.SetEnvironmentVariable("EVERYWHERE_USER_DIR", Path.Combine(profile.FullName, "user"));
Environment.SetEnvironmentVariable("EVERYWHERE_CACHE_DIR", Path.Combine(profile.FullName, "cache"));
var checks = 0;
var failures = 0;
void Check(bool isOk, string name)
{
    checks++;
    Console.WriteLine((isOk ? "PASS  " : "FAIL  ") + name);
    if (isOk) return;
    failures++;
    if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        Console.WriteLine("::error title=Chatlet proof::" + name.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A"));
}

try
{
    if (args.Contains("--mac-frames"))
    {
        MacFrameChecks.Run(Check);
        return failures == 0 ? 0 : 1;
    }
    if (args.Contains("--native-window"))
    {
        NativeChecks.Run(Check);
        Console.WriteLine($"{checks} native checks, {failures} failures");
        return failures == 0 ? 0 : 1;
    }
    var version = typeof(ChatletMod).Assembly.GetName().Version!.ToString(3);
    var zip = Path.GetFullPath(Environment.GetEnvironmentVariable("CHATLET_PROOF_PACKAGE") ??
        $"bin/Release/net11.0/{PackageChecks.ModId}-{version}.zip");
    if (args.Contains("--integration") || args.Contains("--bundle")) PackageChecks.Run(zip, version, Check);
    await using var desktop = new OfflineDesktop();
    await ModTestHost.RunAsync(async host =>
    {
        Check(Dispatcher.UIThread.CheckAccess(), "isolated Everywhere UI thread");
        using var uiServices = HostViewServices.Install(host);
        // The API prewarms ChatWindow. Install the remaining question and IME resources first.
        ChatThemes.Install(Application.Current!);
        await host.ModManager.ImportDirectoryAsync(host.StagedModPaths.Single());
        Check(host.Mods.IsAvailable("everywhere.api"), "the SDK stages and activates the bundled Everywhere API");
        if (args.Contains("--sidebar"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await SidebarControlsChecks.PackageAsync(host, zip, output, Check);
            return;
        }
        if (args.Contains("--subagents"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await SubagentChecks.RunAsync(host, output, Check);
            return;
        }
        if (args.Contains("--assistants"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await ActionsChecks.RunAsync(host, output, Check);
            await ConversationAssistantChecks.RunAsync(host, Check);
            await BubbleChecks.RunAsync(host, output, Check);
            return;
        }
        if (args.Contains("--queue"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await QueueChecks.RunAsync(host, output, Check);
            return;
        }
        if (args.Contains("--scenes"))
        {
            await SceneChecks.RunAsync(host, Check);
            return;
        }
        if (args.Contains("--handoff"))
        {
            await HandoffChecks.RunAsync(host, output, Check);
            return;
        }
        if (args.Contains("--motion"))
        {
            CoreChecks.Run(Check);
            await StageChecks.RunAsync(host, output, Check);
            await OutsideChecks.RunAsync(host, Check);
            return;
        }
        if (args.Contains("--walkthrough"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await Walkthrough.RecordAsync(host, zip, output, Check);
            return;
        }
        if (args.Contains("--examples"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await Gallery.RunAsync(host, zip, output, Check);
            return;
        }
        if (args.Contains("--companions"))
        {
            LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
            await CompanionChecks.RunAsync(host, desktop, zip, output, Check);
            return;
        }
        if (args.Contains("--attachments"))
        {
            await AttachmentChecks.RunAsync(host, output, Check);
            return;
        }
        await ThemeChecks.RunAsync(host, Check);
        if (args.Contains("--theme")) return;
        CoreChecks.Run(Check);
        await TranscriptChecks.RunAsync(host, output, Check);
        await ActivityChecks.RunAsync(host, output, Check);
        await SubagentChecks.RunAsync(host, output, Check);
        await AttachmentChecks.RunAsync(host, output, Check);
        await ActionsChecks.RunAsync(host, output, Check);
        await ConversationAssistantChecks.RunAsync(host, Check);
        await QueueChecks.RunAsync(host, output, Check);
        await BubbleChecks.RunAsync(host, output, Check);
        await StageChecks.RunAsync(host, output, Check);
        await OutsideChecks.RunAsync(host, Check);
        await HubChecks.RunAsync(host, output, Check);
        await SceneChecks.RunAsync(host, Check);
        await SessionChecks.RunAsync(host, output, Check);
        await HandoffChecks.RunAsync(host, output, Check);
        LocaleManager.CurrentLocale = args.Contains("--english") ? LocaleName.En : LocaleName.ZhHans;
        var prefs = new ChatletSettings { BubbleWidth = 0, BubbleHeight = int.MaxValue, Motion = (MotionChoice)20, TurnCount = 0 };
        Check(prefs.BubbleWidth == 320 && prefs.BubbleHeight == 1050 && prefs.Motion == MotionChoice.System && prefs.TurnCount == 1,
            "externally edited values stay in range");
        if (args.Contains("--integration")) await HostChecks.RunAsync(host, zip, output, Check);
    }, new ModTestHostOptions
    {
        ShouldAutoLoadStagedMods = false, IsOnlyDevMods = true,
        ConfigureServices = services => services.AddSingleton<IModelSessionFactory, OfflineModel>()
            .AddSingleton<IScreenSelectionService, VirtualPicker>().AddSingleton<IWindowHelper, VirtualWindows>()
            .AddSingleton(_ => desktop.CreateVisualService())
    });
    if (args.Contains("--bundle")) await BundleChecks.RunAsync(zip, Check);
}
finally
{
    try { profile.Delete(true); } catch (IOException) { }
}
Console.WriteLine($"{checks} checks, {failures} failures");
return failures == 0 ? 0 : 1;
