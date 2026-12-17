using System;
using System.Threading;
using System.Threading.Tasks;
using NHSE.Core;
using SysBot.Base;
using SysBot.ACNHOrders.Twitch;
using SysBot.ACNHOrders.Signalr;

namespace SysBot.ACNHOrders
{
    public static class BotRunner
    {
        public static async Task RunFrom(CrossBotConfig config, CancellationToken cancel, TwitchConfig? tConfig = null)
        {
            static void Logger(string msg, string identity) => Console.WriteLine($"> [{DateTime.Now:hh:mm:ss tt}] - {identity}: {msg}");
            LogUtil.Forwarders.Add(Logger);

            // NHSE's string loader isn't thread safe, so load every language before commands can load two at once
            for (int i = 0; i < GameLanguage.LanguageCount; i++)
                GameInfo.GetStrings(i);

            var bot = new CrossBot(config);
            Globals.Bot = bot;
            Globals.Hub = QueueHub.CurrentInstance;
            GlobalBan.UpdateConfiguration(config);
            // The disconnect isn't gated on Connected since USB never sets it
            var control = new ConsoleBotController(!config.SkipConsoleBotCreation, RunBotLoop,
                () => bot.Connection.Disconnect(), () => config.AcceptingCommands = false,
                () => OrderStatusStore.Shared.HasActiveOrder,
                ex => bot.Log($"Console loop failed: {ex.Message}. Check the connection and use Start bot in the control panel."));
            Globals.ConsoleControl = control;
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancel);

            var sys = new SysCord(bot);
            Globals.Self = sys;
            var consoleTask = control.RunAsync(lifetime.Token);
            try
            {
                if (tConfig != null && !string.IsNullOrWhiteSpace(tConfig.Token))
                    _ = new TwitchCrossBot(tConfig, bot);
                if (!string.IsNullOrWhiteSpace(config.SignalrConfig.URIEndpoint))
                    _ = new SignalrCrossBot(config.SignalrConfig, bot);
                while (!lifetime.IsCancellationRequested)
                {
                    try
                    {
                        bot.Log("Starting Discord.");
                        await sys.MainAsync(config.Token, lifetime.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { break; }
                    catch (InvalidOperationException ex)
                    {
                        bot.Log($"Discord configuration is invalid: {ex.Message}. Automatic restart is disabled.");
                        break;
                    }
                    catch (Exception ex) { bot.Log($"Discord failed: {ex.Message}. Attempting to reconnect in 10 seconds."); }
                    await sys.Disconnect().ConfigureAwait(false);
                    await Task.Delay(10_000, lifetime.Token).ConfigureAwait(false);
                    sys = new SysCord(bot);
                    Globals.Self = sys;
                }
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            finally
            {
                lifetime.Cancel();
                await consoleTask.ConfigureAwait(false);
                await sys.Disconnect().ConfigureAwait(false);
                LogUtil.Forwarders.Remove(Logger);
            }

            async Task RunBotLoop(CancellationToken token)
            {
                while (!token.IsCancellationRequested)
                {
                    bot.Log("Starting bot loop.");

                    try
                    {
                        await bot.RunAsync(token).ConfigureAwait(false);
                        bot.Log("Bot has terminated.");
                    }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        // Retry here, since a faulted console loop waits for someone to press Start bot in the control panel
                        bot.Log("Bot has terminated due to an error:");
                        bot.Log(ex.Message);
                        if (ex.StackTrace != null)
                            bot.Log(ex.StackTrace);
                        try { bot.Connection.Disconnect(); } catch { } // RunAsync skips this on error; not gated on Connected since USB never sets it
                    }

                    bot.Log("Please wait... Attempting to reconnect in 10 seconds.");
                    await Task.Delay(10_000, token).ConfigureAwait(false);
                    bot.Log("Bot is attempting a restart...");
                    var notifiers = bot.DodoNotifiers;
                    bot = new CrossBot(config);
                    foreach (var n in notifiers)
                        bot.DodoNotifiers.Add(n);
                    Globals.Bot = bot;
                    TwitchCrossBot.Bot = bot;
                    // Reuse the existing Discord session; re-logging in on every bot restart burns Discord's 1000 identify/day limit.
                    Globals.Self.Bot = bot;
                }
            }
        }
    }
}
