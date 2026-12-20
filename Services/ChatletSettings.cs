using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using Everywhere.Configuration;
using Everywhere.I18N;
using LocaleKey = Posyra.Chatlet.I18N.LocaleKey;

namespace Posyra.Chatlet.Services;

public enum ViewChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_ViewChoice_Full)] Full,
    [DynamicLocaleKey(LocaleKey.Chatlet_ViewChoice_Bubble)] Bubble,
    [DynamicLocaleKey(LocaleKey.Chatlet_ViewChoice_Capsule)] Capsule,
    [DynamicLocaleKey(LocaleKey.Chatlet_ViewChoice_Remember)] Remember,
}

public enum AnchorChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_Pointer)] Pointer,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_Last)] Last,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_Chat)] Chat,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_TopLeft)] TopLeft,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_TopRight)] TopRight,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_BottomLeft)] BottomLeft,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_BottomRight)] BottomRight,
    [DynamicLocaleKey(LocaleKey.Chatlet_AnchorChoice_Center)] Center,
}

public enum BlurChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_BlurChoice_Keep)] Keep,
    [DynamicLocaleKey(LocaleKey.Chatlet_BlurChoice_Fold)] Fold,
    [DynamicLocaleKey(LocaleKey.Chatlet_BlurChoice_Hide)] Hide,
}

public enum EdgeChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_EdgeChoice_Snap)] Snap,
    [DynamicLocaleKey(LocaleKey.Chatlet_EdgeChoice_Free)] Free,
    [DynamicLocaleKey(LocaleKey.Chatlet_EdgeChoice_Fold)] Fold,
}

public enum EscapeChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_EscapeChoice_Fold)] Fold,
    [DynamicLocaleKey(LocaleKey.Chatlet_EscapeChoice_Hide)] Hide,
    [DynamicLocaleKey(LocaleKey.Chatlet_EscapeChoice_Full)] Full,
}

public enum MotionChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_MotionChoice_System)] System,
    [DynamicLocaleKey(LocaleKey.Chatlet_MotionChoice_Full)] Full,
    [DynamicLocaleKey(LocaleKey.Chatlet_MotionChoice_Reduced)] Reduced,
    [DynamicLocaleKey(LocaleKey.Chatlet_MotionChoice_Off)] Off,
}

public enum ThemeChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_ThemeChoice_System)] System,
    [DynamicLocaleKey(LocaleKey.Chatlet_ThemeChoice_Light)] Light,
    [DynamicLocaleKey(LocaleKey.Chatlet_ThemeChoice_Dark)] Dark,
}

public enum PaletteChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Mint)] Mint,
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Sky)] Sky,
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Iris)] Iris,
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Peach)] Peach,
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Amber)] Amber,
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Slate)] Slate,
    [DynamicLocaleKey(LocaleKey.Chatlet_PaletteChoice_Everywhere)] Everywhere,
}

public enum DensityChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_DensityChoice_Compact)] Compact,
    [DynamicLocaleKey(LocaleKey.Chatlet_DensityChoice_Comfort)] Comfort,
}

public enum CapsuleChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_CapsuleChoice_Status)] Status,
    [DynamicLocaleKey(LocaleKey.Chatlet_CapsuleChoice_Topic)] Topic,
    [DynamicLocaleKey(LocaleKey.Chatlet_CapsuleChoice_Orb)] Orb,
}

public enum EnterChoice
{
    [DynamicLocaleKey(LocaleKey.Chatlet_EnterChoice_System)] System,
    [DynamicLocaleKey(LocaleKey.Chatlet_EnterChoice_Enter)] Enter,
    [DynamicLocaleKey(LocaleKey.Chatlet_EnterChoice_Modified)] Modified,
}

public enum DoubleAction
{
    [DynamicLocaleKey(LocaleKey.Chatlet_DoubleAction_Fold)] Fold,
    [DynamicLocaleKey(LocaleKey.Chatlet_DoubleAction_Full)] Full,
    [DynamicLocaleKey(LocaleKey.Chatlet_DoubleAction_Pin)] Pin,
    [DynamicLocaleKey(LocaleKey.Chatlet_DoubleAction_None)] None,
}

/// <summary>Settings are owned by the host engine. Setters also normalize values read from older files.</summary>
[GeneratedSettingsItems(IncludeInheritedMembers = false)]
public sealed partial class ChatletSettings : ObservableObject
{
    [DynamicLocaleKey(LocaleKey.Chatlet_IsAutomatic, LocaleKey.Chatlet_IsAutomatic_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public bool IsAutomatic { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_SelectionView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice SelectionView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Bubble); } = ViewChoice.Bubble;

    [DynamicLocaleKey(LocaleKey.Chatlet_ScreenshotView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice ScreenshotView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Bubble); } = ViewChoice.Bubble;

    [DynamicLocaleKey(LocaleKey.Chatlet_FrameletSendView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice FrameletSendView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Bubble); } = ViewChoice.Bubble;

    [DynamicLocaleKey(LocaleKey.Chatlet_FrameletDraftView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice FrameletDraftView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Bubble); } = ViewChoice.Bubble;

    [DynamicLocaleKey(LocaleKey.Chatlet_ElementView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice ElementView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Bubble); } = ViewChoice.Bubble;

    [DynamicLocaleKey(LocaleKey.Chatlet_ImageView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice ImageView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Full); } = ViewChoice.Full;

    [DynamicLocaleKey(LocaleKey.Chatlet_FileView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice FileView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Full); } = ViewChoice.Full;

    [DynamicLocaleKey(LocaleKey.Chatlet_ActivationView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice ActivationView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Full); } = ViewChoice.Full;

    [DynamicLocaleKey(LocaleKey.Chatlet_TemporaryView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice TemporaryView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Full); } = ViewChoice.Full;

    [DynamicLocaleKey(LocaleKey.Chatlet_ResumeView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice ResumeView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Remember); } = ViewChoice.Remember;

    [DynamicLocaleKey(LocaleKey.Chatlet_FreshView)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public ViewChoice FreshView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Full); } = ViewChoice.Full;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShouldPreviewSelection, LocaleKey.Chatlet_ShouldPreviewSelection_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public bool ShouldPreviewSelection { get; set => SetProperty(ref field, value); } = false;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShouldRouteImports, LocaleKey.Chatlet_ShouldRouteImports_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Routing)]
    public bool ShouldRouteImports { get; set => SetProperty(ref field, value); } = false;

    [DynamicLocaleKey(LocaleKey.Chatlet_Anchor)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Position)]
    public AnchorChoice Anchor { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : AnchorChoice.Pointer); } = AnchorChoice.Pointer;

    [DynamicLocaleKey(LocaleKey.Chatlet_ManualAnchor)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Position)]
    public AnchorChoice ManualAnchor { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : AnchorChoice.Last); } = AnchorChoice.Last;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShouldRememberPosition, LocaleKey.Chatlet_ShouldRememberPosition_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Position)]
    public bool ShouldRememberPosition { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_Edge)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Position)]
    public EdgeChoice Edge { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : EdgeChoice.Snap); } = EdgeChoice.Snap;

    [DynamicLocaleKey(LocaleKey.Chatlet_SnapDistance)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Position, Min = 4, Max = 80)]
    public int SnapDistance { get; set => SetProperty(ref field, Math.Clamp(value, 4, 80)); } = 22;

    [DynamicLocaleKey(LocaleKey.Chatlet_EdgeMargin)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Position, Min = 0, Max = 64)]
    public int EdgeMargin { get; set => SetProperty(ref field, Math.Clamp(value, 0, 64)); } = 14;

    [DynamicLocaleKey(LocaleKey.Chatlet_PointerGap)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Position, Min = 4, Max = 88)]
    public int PointerGap { get; set => SetProperty(ref field, Math.Clamp(value, 4, 88)); } = 18;

    [DynamicLocaleKey(LocaleKey.Chatlet_IsLocked)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Position)]
    public bool IsLocked { get; set => SetProperty(ref field, value); } = false;

    [SettingsItemIgnore]
    public string SavedPosition { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [SettingsItemIgnore]
    public ViewChoice ManualView { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ViewChoice.Full); } = ViewChoice.Full;

    [DynamicLocaleKey(LocaleKey.Chatlet_IsAlwaysOnTop)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public bool IsAlwaysOnTop { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_IsPinned, LocaleKey.Chatlet_IsPinned_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public bool IsPinned { get; set => SetProperty(ref field, value); } = false;

    [DynamicLocaleKey(LocaleKey.Chatlet_FoldOnOutsideClick, LocaleKey.Chatlet_FoldOnOutsideClick_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public bool FoldOnOutsideClick { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_OnBlur)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public BlurChoice OnBlur { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : BlurChoice.Keep); } = BlurChoice.Keep;

    [DynamicLocaleKey(LocaleKey.Chatlet_IdleSeconds, LocaleKey.Chatlet_IdleSeconds_Help)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Window, Min = 0, Max = 900)]
    public int IdleSeconds { get; set => SetProperty(ref field, Math.Clamp(value, 0, 900)); } = 0;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShouldFocusInput)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public bool ShouldFocusInput { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_OnEscape)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public EscapeChoice OnEscape { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : EscapeChoice.Fold); } = EscapeChoice.Fold;

    [DynamicLocaleKey(LocaleKey.Chatlet_OnDoubleTap)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public DoubleAction OnDoubleTap { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : DoubleAction.Fold); } = DoubleAction.Fold;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasTitleButton)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public bool HasTitleButton { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_UseInlineRequests, LocaleKey.Chatlet_UseInlineRequests_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Window)]
    public bool UseInlineRequests { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_CapsuleStyle, LocaleKey.Chatlet_CapsuleStyle_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Capsule)]
    public CapsuleChoice CapsuleStyle { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : CapsuleChoice.Topic); } = CapsuleChoice.Topic;

    [DynamicLocaleKey(LocaleKey.Chatlet_CapsuleWidth)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Capsule, Min = 138, Max = 360)]
    public int CapsuleWidth { get; set => SetProperty(ref field, Math.Clamp(value, 138, 360)); } = 194;

    [DynamicLocaleKey(LocaleKey.Chatlet_CapsuleOpacity)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Capsule, Min = 35, Max = 100)]
    public int CapsuleOpacity { get; set => SetProperty(ref field, Math.Clamp(value, 35, 100)); } = 96;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasHoverPeek, LocaleKey.Chatlet_HasHoverPeek_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Capsule)]
    public bool HasHoverPeek { get; set => SetProperty(ref field, value); } = false;

    [DynamicLocaleKey(LocaleKey.Chatlet_HoverDelay)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Capsule, Min = 120, Max = 1800)]
    public int HoverDelay { get; set => SetProperty(ref field, Math.Clamp(value, 120, 1800)); } = 440;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasCompletionCue)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Capsule)]
    public bool HasCompletionCue { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_Theme)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public ThemeChoice Theme { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : ThemeChoice.System); } = ThemeChoice.System;

    [DynamicLocaleKey(LocaleKey.Chatlet_Palette)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public PaletteChoice Palette { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : PaletteChoice.Everywhere); } = PaletteChoice.Everywhere;

    [DynamicLocaleKey(LocaleKey.Chatlet_Density)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public DensityChoice Density { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : DensityChoice.Compact); } = DensityChoice.Compact;

    [DynamicLocaleKey(LocaleKey.Chatlet_BubbleWidth)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Appearance, Min = 320, Max = 880)]
    public int BubbleWidth { get; set => SetProperty(ref field, Math.Clamp(value, 320, 880)); } = 428;

    [DynamicLocaleKey(LocaleKey.Chatlet_BubbleHeight)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Appearance, Min = 278, Max = 1050)]
    public int BubbleHeight { get; set => SetProperty(ref field, Math.Clamp(value, 278, 1050)); } = 496;

    [DynamicLocaleKey(LocaleKey.Chatlet_IsAutoHeight, LocaleKey.Chatlet_IsAutoHeight_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public bool IsAutoHeight { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_CornerRadius)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Appearance, Min = 6, Max = 36)]
    public int CornerRadius { get; set => SetProperty(ref field, Math.Clamp(value, 6, 36)); } = 19;

    [DynamicLocaleKey(LocaleKey.Chatlet_BubbleOpacity)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Appearance, Min = 65, Max = 100)]
    public int BubbleOpacity { get; set => SetProperty(ref field, Math.Clamp(value, 65, 100)); } = 100;

    [DynamicLocaleKey(LocaleKey.Chatlet_TextSize)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Appearance, Min = 12, Max = 22)]
    public int TextSize { get; set => SetProperty(ref field, Math.Clamp(value, 12, 22)); } = 14;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasShadow)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public bool HasShadow { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_Motion)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public MotionChoice Motion { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : MotionChoice.System); } = MotionChoice.System;

    [DynamicLocaleKey(LocaleKey.Chatlet_Duration)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Appearance, Min = 100, Max = 550)]
    public int Duration { get; set => SetProperty(ref field, Math.Clamp(value, 100, 550)); } = 275;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasMessageMotion)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public bool HasMessageMotion { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasActivityMotion)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Appearance)]
    public bool HasActivityMotion { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_TurnCount, LocaleKey.Chatlet_TurnCount_Help)]
    [SettingsIntegerItem(Group = LocaleKey.Chatlet_Group_Chat, Min = 1, Max = 15)]
    public int TurnCount { get; set => SetProperty(ref field, Math.Clamp(value, 1, 15)); } = 4;

    [DynamicLocaleKey(LocaleKey.Chatlet_IsFollowEnabled)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool IsFollowEnabled { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShowActivities, LocaleKey.Chatlet_ShowActivities_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool ShowActivities { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShowTaskList)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool ShowTaskList { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShowUserText)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool ShowUserText { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShowTopic)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool ShowTopic { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_ShowProjectedTools, LocaleKey.Chatlet_ShowProjectedTools_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool ShowProjectedTools { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasContextMeter)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasContextMeter { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasInlineInsights)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasInlineInsights { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasFrameletTools)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasFrameletTools { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_ContinuePicking)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool ContinuePicking { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasScreenPicker)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasScreenPicker { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasReasoningPicker)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasReasoningPicker { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasStrategies)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasStrategies { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasStrategySendButton, LocaleKey.Chatlet_HasStrategySendButton_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasStrategySendButton { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_SendSelectedStrategy)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool SendSelectedStrategy { get; set => SetProperty(ref field, value); }

    [DynamicLocaleKey(LocaleKey.Chatlet_HasAssistantPicker)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasAssistantPicker { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_AllowDrop)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool AllowDrop { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasAttachmentMenu)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasAttachmentMenu { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasTurnActions)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasTurnActions { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasRetry)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasRetry { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasVersions)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasVersions { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_EnterMode)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public EnterChoice EnterMode { get; set => SetProperty(ref field, Enum.IsDefined(value) ? value : EnterChoice.System); } = EnterChoice.System;

    [DynamicLocaleKey(LocaleKey.Chatlet_HasQuickPrompts, LocaleKey.Chatlet_HasQuickPrompts_Help)]
    [SettingsItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public bool HasQuickPrompts { get; set => SetProperty(ref field, value); } = true;

    [DynamicLocaleKey(LocaleKey.Chatlet_Prompt1Name)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public string Prompt1Name { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [DynamicLocaleKey(LocaleKey.Chatlet_Prompt1Text)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public string Prompt1Text { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [DynamicLocaleKey(LocaleKey.Chatlet_Prompt2Name)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public string Prompt2Name { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [DynamicLocaleKey(LocaleKey.Chatlet_Prompt2Text)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public string Prompt2Text { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [DynamicLocaleKey(LocaleKey.Chatlet_Prompt3Name)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public string Prompt3Name { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [DynamicLocaleKey(LocaleKey.Chatlet_Prompt3Text)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Chat)]
    public string Prompt3Text { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;

    [DynamicLocaleKey(LocaleKey.Chatlet_ToggleKey, LocaleKey.Chatlet_ToggleKey_Help)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Keys)]
    public string ToggleKey { get; set => SetProperty(ref field, value ?? string.Empty); } = OperatingSystem.IsMacOS() ? "Meta+Shift+B" : "Ctrl+Shift+B";

    [DynamicLocaleKey(LocaleKey.Chatlet_FoldKey)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Keys)]
    public string FoldKey { get; set => SetProperty(ref field, value ?? string.Empty); } = OperatingSystem.IsMacOS() ? "Meta+Shift+M" : "Ctrl+Shift+M";

    [DynamicLocaleKey(LocaleKey.Chatlet_GlobalKey, LocaleKey.Chatlet_GlobalKey_Help)]
    [SettingsStringItem(Group = LocaleKey.Chatlet_Group_Keys)]
    public string GlobalKey { get; set => SetProperty(ref field, value ?? string.Empty); } = string.Empty;
}

[JsonSerializable(typeof(ChatletSettings))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(ViewChoice))]
[JsonSerializable(typeof(AnchorChoice))]
[JsonSerializable(typeof(BlurChoice))]
[JsonSerializable(typeof(EdgeChoice))]
[JsonSerializable(typeof(EscapeChoice))]
[JsonSerializable(typeof(MotionChoice))]
[JsonSerializable(typeof(ThemeChoice))]
[JsonSerializable(typeof(PaletteChoice))]
[JsonSerializable(typeof(DensityChoice))]
[JsonSerializable(typeof(CapsuleChoice))]
[JsonSerializable(typeof(EnterChoice))]
[JsonSerializable(typeof(DoubleAction))]
public sealed partial class ChatletSettingsJsonSerializerContext : JsonSerializerContext;

[GeneratedSettingsDescriptor(typeof(ChatletSettings))]
internal sealed partial class ChatletSettingsDescriptors;
