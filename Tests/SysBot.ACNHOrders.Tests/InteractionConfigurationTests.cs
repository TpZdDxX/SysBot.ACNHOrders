using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace SysBot.ACNHOrders.Tests
{
    public sealed class InteractionConfigurationTests
    {
        [Fact]
        public void CommandModeSerializesAsANameAndAcceptsTheLegacyBoolean()
        {
            var config = new CrossBotConfig
            {
                CommandMode = DiscordCommandMode.InteractionCommands,
            };

            var json = JsonSerializer.Serialize(config);

            Assert.Contains("\"CommandMode\":\"InteractionCommands\"", json);
            Assert.DoesNotContain("\"UseInteractionCommands\"", json);

            var legacy = JsonSerializer.Deserialize<CrossBotConfig>("{\"UseInteractionCommands\":true}");
            Assert.NotNull(legacy);
            Assert.Equal(DiscordCommandMode.InteractionCommands, legacy!.CommandMode);

            var legacyText = JsonSerializer.Deserialize<CrossBotConfig>("{\"UseInteractionCommands\":false}");
            Assert.NotNull(legacyText);
            Assert.Equal(DiscordCommandMode.TextCommands, legacyText!.CommandMode);
        }

        [Fact]
        public async Task InteractionModulesLoadWithValidModalContracts()
        {
            using var client = new DiscordSocketClient();
            var service = new InteractionService(client);
            using var services = new ServiceCollection()
                .AddSingleton(client)
                .AddSingleton(service)
                .BuildServiceProvider();

            await service.AddModulesAsync(Assembly.GetAssembly(typeof(SysCord))!, services);

            Assert.NotEmpty(service.SlashCommands);
            Assert.True(service.SlashCommands.Count <= 100);
            Assert.NotEmpty(service.ComponentCommands);
            Assert.Contains(service.ModalCommands, command => command.Name.StartsWith("shop-search:"));
            Assert.Contains(service.ModalCommands, command => command.Name.StartsWith("shop-paste:"));
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-quick:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-quick:*:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name.StartsWith("shop-options:"));
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-quantity:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-quantity:*:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-villager:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-villager:*:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-recipe:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-recipe:*:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-nhi:*:*");
            Assert.Contains(service.ModalCommands, command => command.Name == "shop-nhi:*:*:*");
            Assert.Contains(service.SlashCommands, command => command.Name == "setup-control");
            Assert.Contains(service.ComponentCommands, command => command.Name == "control:*");
            Assert.All(service.ModalCommands, command => Assert.NotNull(command.Modal));
            foreach (var command in service.ComponentCommands.Where(command => command.Name.StartsWith("shop-select:")))
                Assert.Equal(typeof(string[]), command.Parameters.Last().ParameterType);

            var buildCommand = typeof(SysCord).GetMethod("BuildCommand", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(buildCommand);
            foreach (var command in service.SlashCommands)
                Assert.NotNull(buildCommand!.Invoke(null, new object[] { command, command.Name }));
        }

        [Fact]
        public async Task InteractionCommandNamesRemainWithinDiscordLimitsWithSuffix()
        {
            using var client = new DiscordSocketClient();
            var service = new InteractionService(client);
            using var services = new ServiceCollection()
                .AddSingleton(client)
                .AddSingleton(service)
                .BuildServiceProvider();

            await service.AddModulesAsync(Assembly.GetAssembly(typeof(SysCord))!, services);

            foreach (var command in service.SlashCommands)
            {
                var name = $"{command.Name}_my-island";
                Assert.True(name.Length <= 32);
                Assert.Matches("^[a-z0-9_-]+$", name);
            }
        }
    }
}
