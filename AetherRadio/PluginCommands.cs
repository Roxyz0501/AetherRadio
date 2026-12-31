using Dalamud.Game.Command;
using Dalamud.Plugin.Services;
using AetherRadio.Core;
using Roxyz0501.Dalamud.CommonUi;

namespace AetherRadio;

public sealed class PluginCommands : IDisposable
{
    public const string Main = "/bgmplayer";
    public const string Legacy = "/aetherradio";
    private const string Stop = "stop";
    private readonly ICommandManager commands;
    private readonly Action open;
    private readonly Action stop;
    private readonly bool legacyRegistered;
    private readonly Localization text;
    private readonly CommandInfo mainInfo;

    public PluginCommands(ICommandManager commands, Action open, Action stop, Localization? text = null)
    {
        this.commands = commands; this.open = open; this.stop = stop;
        this.text = text ?? new Localization(() => "en");
        mainInfo = new CommandInfo(Handle) { HelpMessage = this.text["CommandHelp"] };
        if (!commands.AddHandler(Main, mainInfo))
            throw new InvalidOperationException(this.text["CommandConflict"]);
        // Preserve old macros without taking ownership of another plugin's command.
        try { legacyRegistered = commands.AddHandler(Legacy, new CommandInfo(Handle) { ShowInHelp = false }); }
        catch { commands.RemoveHandler(Main); throw; }
    }

    public void RefreshLanguage() => mainInfo.HelpMessage = text["CommandHelp"];

    internal StandardPluginCommands CreateReference()
    {
        static InfoText Description(string key) => new(
            Localization.Get("en", key), Localization.Get("ja", key), Localization.Get("de", key),
            Localization.Get("fr", key), Localization.Get("ko", key), Localization.Get("zh-Hans", key),
            Localization.Get("zh-Hant", key));

        var openPlayer = new PluginCommand(Main, Description("CommandOpen"));
        var stopPlayback = new PluginCommand(Main, Description("CommandStop"), [Stop]);
        // A conflicting alias belongs to another plugin and must never be offered for copying.
        return legacyRegistered
            ? new StandardPluginCommands(openPlayer, stopPlayback,
                new PluginCommand(Legacy, Description("LegacyCommandOpen")),
                new PluginCommand(Legacy, Description("LegacyCommandStop"), [Stop]))
            : new StandardPluginCommands(openPlayer, stopPlayback);
    }

    private void Handle(string command, string args)
    {
        if (args.Trim().Equals(Stop, StringComparison.OrdinalIgnoreCase)) stop();
        else open();
    }

    public void Dispose()
    {
        commands.RemoveHandler(Main);
        if (legacyRegistered) commands.RemoveHandler(Legacy);
    }
}
