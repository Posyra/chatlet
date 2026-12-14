// Adapted for Chatlet from Posyra/framelet under Apache-2.0.
using Everywhere.I18N;

namespace Posyra.Chatlet.Core;

internal static class Tr
{
    public static bool IsChinese => LocaleManager.CurrentLocale is LocaleName.ZhHans or LocaleName.ZhHant or LocaleName.ZhHantHk;
    public static string Of(string chinese, string english) => IsChinese ? chinese : english;
    public static string Title => Of("浮语", "Chatlet");
}
