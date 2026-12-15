using System.Reflection;
using Everywhere.AI;

namespace Posyra.Chatlet.Services;

internal enum EffortMode { Default, Enabled, Disabled }
internal enum EffortToggle { Default, On, Off }

/// <summary>
/// The .40 host exposes effort strings. From .41 the public resolver additionally
/// accounts for the provider's toggle support. Keep newer types out of our assembly
/// signatures so the very same package can open on both host versions.
/// </summary>
internal readonly record struct EffortChoices(
    IReadOnlyList<string> EffortValues, string? EffectiveEffort, EffortMode Mode, bool CanToggle)
{
    private static readonly MethodInfo? Resolve = typeof(ReasoningModelSchemaOptions)
        .GetMethod("ResolveReasoning", [typeof(AssistantConfiguration)]);
    private static readonly PropertyInfo? ToggleSupported = Resolve?.ReturnType.GetProperty("CanToggle");
    private static readonly PropertyInfo? Values = Resolve?.ReturnType.GetProperty("EffortValues");
    private static readonly PropertyInfo? Active = Resolve?.ReturnType.GetProperty("EffectiveEffort");
    private static readonly PropertyInfo? State = Resolve?.ReturnType.GetProperty("Mode");
    private static readonly PropertyInfo? Toggle = typeof(ReasoningModelSchemaOptions).Assembly
        .GetType("Everywhere.AI.ToggleableReasoningModelSchemaOptions")?.GetProperty("ReasoningToggle");

    public static EffortChoices Read(ReasoningModelSchemaOptions options, AssistantConfiguration configuration)
    {
        if (Resolve is null)
        {
            var custom = options.ReasoningEffort?.Split(['|', '｜'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var effective = options.ResolveReasoningEffort(configuration);
            return new(custom is { Length: > 0 } ? custom : configuration.DefaultReasoningEffortValues ?? [], effective,
                effective is null ? EffortMode.Default : EffortMode.Enabled, false);
        }

        try
        {
            var result = Resolve.Invoke(options, [configuration]);
            if (result is not null && Values?.GetValue(result) is IReadOnlyList<string> levels &&
                Enum.TryParse<EffortMode>(State?.GetValue(result)?.ToString(), out var mode))
                return new(levels, Active?.GetValue(result) as string, mode, ToggleSupported?.GetValue(result) is true &&
                    Toggle?.SetMethod is { IsPublic: true } && Toggle.DeclaringType!.IsInstanceOfType(options));
        }
        catch (TargetInvocationException) { /* A provider can be removed while updating a draft. */ }
        return new([], null, EffortMode.Default, false);
    }

    public static bool TryApply(ReasoningModelSchemaOptions options, AssistantConfiguration configuration, string? level, EffortToggle state)
    {
        var live = Read(options, configuration);
        if (level is null ? !live.CanToggle : !live.EffortValues.Contains(level, StringComparer.Ordinal)) return false;
        try
        {
            if (Toggle?.DeclaringType?.IsInstanceOfType(options) == true &&
                (live.CanToggle || level is not null && Toggle.GetValue(options)?.ToString() == "Off"))
            {
                if (Toggle.SetMethod is not { IsPublic: true } || !Toggle.PropertyType.IsEnum ||
                    !Enum.TryParse(Toggle.PropertyType, state.ToString(), out var value)) return false;
                Toggle.SetValue(options, value);
            }
            if (level is not null) options.SelectedReasoningEffort = level;
            return true;
        }
        catch (TargetInvocationException) { return false; }
    }
}
