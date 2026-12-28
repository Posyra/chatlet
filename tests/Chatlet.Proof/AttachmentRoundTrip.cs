using Everywhere.AI;
using Everywhere.Chat;
using Everywhere.Configuration;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Storage;
using Everywhere.StrategyEngine;
using Microsoft.Extensions.DependencyInjection;
using AI = Microsoft.Extensions.AI;

namespace Posyra.Chatlet.Proof;

/// <summary>Carry the actual chips selected through both packaged mods across a database round trip and hot uninstall.</summary>
internal sealed record AttachmentRoundTrip(Guid ChatId, Guid TurnId, string[] Texts)
{
    public static async Task<AttachmentRoundTrip> SaveAsync(IModTestContext host, List<ModAttachment> attachments, Action<bool, string> check)
    {
        var manager = host.Services.GetRequiredService<IChatContextManager>();
        var assistant = host.Services.GetRequiredService<Settings>().Model.SelectedCustomAssistant!;
        var model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var initial = model.Requests;
        var chat = manager.CreateChat(true);
        var message = new UserChatMessage("Review the numbers and swatch", [.. attachments]);
        var sent = await host.Services.GetRequiredService<IChatService>().SendMessageAsync(chat, message, assistant);
        await Tools.Wait(host, () => !chat.IsBusy, "the offline attachment message", 12000);
        var texts = model.Received!.Contents.OfType<AI.TextContent>().Select(t => t.Text).ToArray();
        check(sent && model.Requests == initial + 1 && attachments.Count == 2 && texts.Length == 3 &&
            texts[2] == message.Content && attachments.Select((m, i) => texts[i].Contains(m.TypeId) &&
                texts[i].Contains(m.FallbackPrompt!) && !texts[i].Contains(m.PayloadJson)).All(x => x),
            "the offline model sees one block per chosen attachment and the question, without hidden JSON");
        await manager.PersistChatAsync(chat.Data.Metadata);
        await manager.FlushPendingSavesAsync();
        return new(chat.Data.Metadata.Id, chat.Data.SelectedTurns.Single().Id, texts);
    }

    public async Task VerifyAfterUnloadAsync(IModTestContext host, Action<bool, string> check)
    {
        var registry = host.Services.GetRequiredService<IModAttachmentRegistry>();
        var messages = await host.Services.GetRequiredService<IChatContextStorage>().LoadMessagesAsync(ChatId, TurnId, default);
        var user = messages.Values.OfType<UserChatMessage>().Single();
        check(user.Attachments is [ModAttachment { TypeId: "posyra.framelet:clipboard" } color,
            ModAttachment { TypeId: "posyra.context-insight:usage" } usage] &&
            !registry.TryGetHandler(color.TypeId, out _) && !registry.TryGetHandler(usage.TypeId, out _) &&
            !string.IsNullOrWhiteSpace(color.ToString()) && !string.IsNullOrWhiteSpace(usage.ToString()),
            "the actual chat database restores both labeled attachments after their owners have been uninstalled");
        var input = await ChatHistoryBuilder.CaptureModelInputAsync(new Renderer(), "system", [user], Modalities.Text, null,
            modAttachmentRegistry: registry);
        var replay = input.History.Single(m => m.Role == AI.ChatRole.User).Contents.OfType<AI.TextContent>().Select(t => t.Text);
        check(replay.SequenceEqual(Texts), "handler-free history replay matches the original offline request byte for byte");
        foreach (var message in messages.Values.OfType<IDisposable>()) message.Dispose();
    }

    private sealed class Renderer : IPromptRenderer
    {
        public string RenderSystemPrompt(string prompt) => prompt;
        public string RenderStrategyUserPrompt(string strategyBody, string? userInput, PreprocessorResult? preprocessorResult) => strategyBody;
    }
}
