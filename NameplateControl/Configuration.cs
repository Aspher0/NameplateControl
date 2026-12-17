using NoireLib.Configuration;
using System.Collections.Generic;

namespace NameplateControl;

[NoireConfig("Configuration")]
[AutoSave]
public class ConfigurationInstance : NoireConfigBase
{
    public override string GetConfigFileName() => "Configuration";
    public override int Version { get; set; } = 1;

    public string[] Commands { get; set; } = ["/npcnames", "/npcring", "/npcarrow"];
    public Dictionary<ulong, NamesProfile> Characters { get; set; } = [];
    public bool ArrowHidden { get; set; }
    public bool BlockGameTyping { get; set; } = true;
    public bool BlockImGuiTyping { get; set; } = true;
}
