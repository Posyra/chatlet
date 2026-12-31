using Everywhere.AI;

namespace Posyra.Chatlet.Services;

/// <summary>Use the same catalog and protocol capabilities as the active chat, including toggle-only models.</summary>
internal static class EffortChoices
{
    public static bool TryApply(ReasoningModelSchemaOptions options, AssistantConfiguration configuration,
        string? level, ReasoningToggleState state)
    {
        var live = options.ResolveReasoning(configuration);
        if (level is null ? !live.CanToggle : !live.EffortValues.Contains(level, StringComparer.Ordinal)) return false;
        if (options is ToggleableReasoningModelSchemaOptions toggle &&
            (live.CanToggle || level is not null && toggle.ReasoningToggle == ReasoningToggleState.Off))
            toggle.ReasoningToggle = state;
        else if (level is null) return false;
        if (level is not null) options.SelectedReasoningEffort = level;
        return true;
    }
}
