using System.Runtime.CompilerServices;
using NHSE.Core;

namespace SysBot.ACNHOrders.Tests
{
    internal static class LanguageStrings
    {
        // NHSE's string loader isn't thread safe and test classes run in parallel, so load every language first like BotRunner does
        [ModuleInitializer]
        internal static void LoadAll()
        {
            for (int i = 0; i < GameLanguage.LanguageCount; i++)
                GameInfo.GetStrings(i);
        }
    }
}
