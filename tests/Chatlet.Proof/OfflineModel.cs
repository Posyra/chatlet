// Adapted from Posyra/framelet under Apache-2.0.
using System.Runtime.CompilerServices;
using Everywhere.AI;
using Everywhere.Chat;
using Everywhere.Configuration;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Storage;
using Microsoft.Extensions.DependencyInjection;
using AI = Microsoft.Extensions.AI;

namespace Posyra.Chatlet.Proof;

/// <summary>Keep the real conversation, blob, image, prompt and streaming pipelines. Replace only the final model transport.</summary>
internal sealed class OfflineModel : IModelSessionFactory
{
    public int Requests { get; private set; }
    public string? ModelId { get; private set; }
    public bool Hold { get => Volatile.Read(ref _hold); set => Volatile.Write(ref _hold, value); }
    private bool _hold;
    public bool Fail { get; set; }
    public AI.ChatMessage? Received { get; private set; }
    public string Response { get; set; } = Answer;
    public string? Reasoning { get; set; }
    public int StreamDelay { get; set; }
    public const string Answer = "The lighthouse is at the eastern end of the bay.";
    public ModelSession Create(Assistant assistant) => new Session(assistant.Configuration, new LocalClient(this, assistant.Configuration.ModelId));

    private sealed class Session(AssistantConfiguration config, AI.IChatClient client) : ModelSession(config,
        new ModelConnection(config.Schema, "https://chatlet.invalid/", null, new HttpClient(new NoNetwork()), null, 0))
    {
        public override string Dialect => "chatlet-fixture";
        public override AI.IChatClient ChatClient => client;
    }
    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            throw new InvalidOperationException("The offline vision test cannot access a provider.");
    }
    private sealed class LocalClient(OfflineModel owner, string? modelId) : AI.IChatClient
    {
        public object? GetService(Type serviceType, object? serviceKey = null) => serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
        public void Dispose() { }
        public Task<AI.ChatResponse> GetResponseAsync(IEnumerable<AI.ChatMessage> messages, AI.ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException("Expected streaming.");
        public async IAsyncEnumerable<AI.ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<AI.ChatMessage> messages,
            AI.ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            owner.ModelId = modelId;
            owner.Requests++;
            owner.Received = messages.Last(m => m.Role == AI.ChatRole.User);
            while (owner.Hold) await Task.Delay(10, cancellationToken);
            if (owner.Fail) throw new InvalidOperationException("Intentionally rejected by the fixture.");
            if (owner.Reasoning is { } analysis)
                yield return new AI.ChatResponseUpdate { Role = AI.ChatRole.Assistant, Contents = [new AI.TextReasoningContent(analysis)] };
            var text = owner.Response;
            if (owner.StreamDelay > 0)
            {
                for (var offset=0; offset<text.Length;)
                {
                    var next = Math.Min(text.Length, offset + 4);
                    if (char.IsHighSurrogate(text[next-1]) && next < text.Length) next++;
                    await Task.Delay(owner.StreamDelay, cancellationToken);
                    yield return new AI.ChatResponseUpdate(AI.ChatRole.Assistant, text[offset..next])
                    { FinishReason = next == text.Length ? AI.ChatFinishReason.Stop : null };
                    offset = next;
                }
                yield break;
            }
            var midpoint = text.Length / 2;
            yield return new AI.ChatResponseUpdate(AI.ChatRole.Assistant, text[..midpoint]);
            await Task.Delay(5, cancellationToken);
            yield return new AI.ChatResponseUpdate(AI.ChatRole.Assistant, text[midpoint..]) { FinishReason = AI.ChatFinishReason.Stop };
        }
    }
}
